# Session API (UI contract)

`Assets/Script/Session` (assembly `InfiniteSupplyDungeon.Session`, pure C#, no UnityEngine) is the **only** thing a UI may depend on.
The UI reads immutable snapshots, calls commands, and re-renders on one `Changed` event. It never touches `Domain`
objects, and Session never references Presentation. Layout is free to change; this contract is not.

## Phases

```
ShopOps --OpenBusiness--> Business -> Settlement -> Night -> ShopOps (next day)
                          Continue    Continue*     Continue
```
Day 1 starts at **ShopOps** (no night yet). There are no separate Morning or Quote phases: the morning report, the rumour board and
the quote are read **during ShopOps** (the mobile UI shows them as tabs of the Info menu). `*` Settlement -> Night runs the night
(`EndDay`) and is rejected with `OverflowNotCleared` while the warehouse overflows. `OpenBusiness` is rejected the same way.
These two are the only places a day advances, so a day can never advance twice. `Day` during Night is the day that just ended.

Any command called in the wrong phase returns `WrongStage`, changes nothing and raises no `Changed`.

**Game over.** `session.IsGameOver` / `session.Defeat` (`DefeatReason`: `None`, `RepairUnpaid`, `TownDestroyed`) mirror the Domain. The game ends on the night the town is destroyed (the 7-day deadline ran out with HP left) or the repair bill could not be paid
(`RepairDefeatEndsGame`). From then on every command that reaches the Domain returns `GameOver` (`OpenBusiness`, buy/craft/discard/repair/research, ...; phase rules still win where a command never reaches the Domain, e.g. `Continue` out of Night).
The finished night is still played out and its morning report is still built, so the UI can show the game-over popup from `Morning.Defeat`. `IsDefeated` (the older repair-unpaid flag) is kept and can be true while the game goes on if `RepairDefeatEndsGame` is off.

## Commands (all return `CommandResult { Ok, Error }`; player mistakes never throw)

| Command | Legal in | Notes |
|---|---|---|
| `Continue()` | Business, Settlement, Night | ShopOps leaves via `OpenBusiness`. `CanContinue()` previews. |
| `OpenBusiness()` | ShopOps | Unconfirmed buy, craft **and display** drafts are discarded (display works like buy/craft: only a confirmed `ConfirmDisplay` changes the counter; an invalid unconfirmed display draft does not block opening). Crafting happens here, from what is already in the workshop. `CanOpenBusiness()` previews. |
| `SetBuy(material, qty)` / `SetBuyMax(material)` / `ClearBuy()` | ShopOps | Draft only. qty < 0 -> `InvalidQuantity`, non-material -> `NotAMaterial`; clamped to `MaxQuantity`. |
| `ConfirmBuy()` | ShopOps | Validates the whole draft, applies all-or-nothing (Materials order), clears draft. Empty draft -> `InvalidQuantity`. All units go to the warehouse and the total may not exceed free warehouse space (`WouldOverflow`), nor gold (`NotEnoughGold`) or quota (`QuotaExceeded`). |
| `SetCraft(material, qty)` / `SetCraftMax(material)` / `ClearCraft()` | ShopOps | Draft only. Quantities are in **material units**, rounded down to a multiple of the recipe's input count and clamped to `MaxQuantity` (= min(warehouse stock, free workshop space minus other lines), rounded down). qty < 0 -> `InvalidQuantity`, non-material -> `NotAMaterial`. |
| `ConfirmCraft()` | ShopOps | Moves the whole draft from warehouse to workshop, all-or-nothing (Materials order), clears the draft. **Irreversible.** Empty -> `InvalidQuantity`, short stock -> `NotEnoughStock`, no room -> `WorkshopFull`. Domain's `LoadWorkshop` is not exposed directly. |
| `SetDisplay(product, target)` / `SetDisplayMax(product)` / `ClearDisplay()` | ShopOps, Settlement | Draft only. Clamped to `MaxTarget`. `ClearDisplay` resets targets to the current counter. |
| `ConfirmDisplay()` | ShopOps, Settlement | Decreases first, then increases (a swap at a full counter works). All-or-nothing. No change -> `InvalidQuantity`. Returning goods needs warehouse room (`WouldOverflow`). |
| `Discard(item, qty)` | ShopOps, Settlement | Warehouse only. |
| `RepairWarehouse()` | ShopOps, Settlement | v1.1: takes effect immediately (pay the repair cost and the damage is gone; spec §5.9-2). Nothing to repair -> `NothingToRepair`, not enough gold -> `NotEnoughGold`. The cost lands in `OtherCost`. |
| `CanResearch(id)` / `Research(id)` | ShopOps | R&D (R&D 기획서 v1.0): spends mana stones from the **warehouse** and applies the effect immediately (capacity research raises the gauge at once). `id` is a Domain `ResearchId` (8 researches). Errors, in check order: `WrongStage`, `ResearchLocked` (prerequisite not done; leverage needs 선물 거래 해금), `ResearchCompleted` (one-shot already done), `ResearchMaxLevel`, `NotEnoughManaStone`. No gold moves and no RNG is used. |

Crafted products go to the warehouse only (never straight to the counter). Settlement clearance is therefore: move goods to the
counter with the display commands first, then `Discard` what is left.

Drafts start each ShopOps at buy = 0, craft = 0 and display = current counter. After anything that changes gold/stock/capacity
(discard, repair, confirm buy/craft/display) drafts are re-clamped to what is still allowed.

## Snapshots (fresh immutable objects on every read; lists are read-only)

| Property | Valid | Contents |
|---|---|---|
| `Morning` | from ShopOps of day 2 until the next night ends (null on day 1) | `Grade` (the only combat info), `Raid` (exact per-item losses, newly damaged), `Rumours` (this morning's, all `IsNew`), `PreviousRumours` (the previous revealed day's, `IsNew = false`; on day 2 that is the day-1 welcome rumour), `YesterdayRevenue`, `DungeonCleared` (last night cleared the dungeon), `DungeonNumber` (current), `DaysLeft` (current), `Defeat` (`DefeatReason`) |
| `Dungeon` | always (during Night: the state from before the night) | `DungeonView`: `HpRatio` (0..1, **no HP number**), `DaysLeft` (0 = today is the deadline, "D-Day"), `DungeonNumber`. Danger and HP values stay out (hidden info; HP is shown as a ratio bar + D-day only) |
| `Quote` | always | Per item: price, delta, `AvailableToBuy` (materials: remaining quota) |
| `QuoteHistory` | always | `Days`: index 0 = today, 1 = yesterday, 2 = day before; max 3 days (day 1 has one) |
| `RumourBoard` | always | `Days`: every revealed day (`RumourDay { Day, Rumours, RaidOccurred }`), oldest -> newest; only the latest day is `IsNew`. Day 1 already holds the welcome rumour `RUM-000` (`IsNew`). A quiet day (0 events) still adds a day with no rumours. Nothing from the coming morning is on the board during Night. See *Rumours* below |
| `Shop` | always | Gold, warehouse gauge (+ overflow, repair), counter, workshop, per-item stock and `AverageCost` (rounded weighted average; a Session-side ledger that does not affect the economy; UI shows "-" at 0 stock) |
| `BuyDraft` | ShopOps only (else null) | Lines with Max (capped by gold, quota and free warehouse space), totals, `WarehouseUsedAfter` / `WarehouseCapacity`, `CanConfirm` (drives the button state) |
| `CraftDraft` | ShopOps only (else null) | `CraftPreview`: per recipe `InWarehouse`, `InWorkshop`, `Quantity`, `MaxQuantity`, `ExpectedProducts`; `WorkshopUsedAfter` / `WorkshopCapacity`, `CanConfirm` |
| `DisplayDraft` | ShopOps and Settlement (else null) | Lines with Max, totals, `CanConfirm` |
| `Business` | after OpenBusiness until the next ShopOps (else null) | Player sales per product + total, `CustomerCount` (animation only, see below) |
| `Settlement` | Settlement only | Revenue, PurchaseCost, Upkeep, `OtherCost` (repair today), NetProfit (= Revenue - PurchaseCost - UpkeepPaid - OtherCost), GoldNow, `Sales` and `Purchases` (per-item quantity / cost), `Crafted` (`CraftedRow` = {Product, Quantity}), `Overflow` |
| `Night` | Night only | `Grade`, `StartBlue` / `StartRed` (gauge starts: stamina ratio and the dungeon's HP ratio before the night) and `Turns` (`CombatTurnView`: `Blue`, `Advance` = x/target used for the drop effect, `PotionUsed`, and a stored `Red` = (HpBefore - HpDamage x depth_t / depth_last) / MaxHp, i.e. StartRed -> HpAfter/MaxHp and 0 on a great success; with no depth progress it stays at StartRed). The raid, the clear and the game over are **not** revealed here; the next day's `Morning` report does |
| `Upgrades` | always | Repair only: `Damaged`, `Cost`, `CanAfford` |
| `ResearchBoard` | always | `ManaStone` (warehouse count), `IsFuturesUnlocked`, `FuturesMaxLeverage` (0 until unlocked), `Rows` (8 `ResearchRow`s in RND-001..008 order; `RowOf(id)`): `Id`, `Code`, `Tab` (Expansion / Quality / Contract), `Level` (completed), `IsRepeatable`, `IsCompleted`, `Cost` (next step, 0 when done), `Current` / `Next` (value in that research's own unit), `IsLocked`, `CanResearch`, `Reason` (a `DomainError`). Player-visible values only. |
| `Debug` | always | **Dev/balancing only** (see below) |

During Night, `Shop`, `Quote`, `QuoteHistory` and `Upgrades` show the state from before the night, so the raid cannot leak early.

**Mana stone (v1.1).** `Quote` and `QuoteHistory` list all 5 raw materials, mana stone included (the price board is the one place the player sees it). `BuyDraft` and the settlement purchase table list `ShopCatalog.TradeMaterials` (5, **mana stone last** - it is the R&D currency, so the trade tab offers it), and `CraftDraft` lists only recipes (mana stone has none; `ShopCatalog.CraftMaterials` is the 4-item subset).

## Rumours

Rumours are the only trace of the hidden events the player ever sees, and they come from the adventurer guild (the information source).
A `RumourView` has exactly three members: `Id` (e.g. `RUM-007`), `Text` (placeholders already resolved) and `IsNew`. It carries no source,
kind, event id or linked id, and Session never exposes `TodayEventIds`; `InformationRuleTests` proves this by reflection.

- **Day 1**: the board already shows the welcome rumour `RUM-000` (fixed event `EVT-000`), `IsNew`. `Morning` is still null.
- **Day 2 onwards**: each morning the events chosen by the simulation announce one linked rumour each, forming that day's `RumourDay`
  (0 to 3 rumours; a quiet day is an empty `RumourDay`). The day is added to the board only when the night ends, never during Night.
- **Placeholders**: `{마을 이름}` and `{가게 이름}` in the source text are replaced by `RumourTextFormatter.Format(template, villageName, shopName)`
  (pure function; every occurrence is replaced, other braces are left alone). The names are optional `GameSession.Create(..., villageName, shopName)`
  / `new GameSession(sim, seed, villageName, shopName)` parameters; the defaults are `"이름 없는 마을"` and `"우리 상점"` until a naming screen exists.
- `RumourDay.RaidOccurred` says only whether last night's raid happened; the numbers stay in the morning popup.

## Information rule (core design pillar)

Snapshots contain only what the player may see. Danger, adventurer population/cash/CP, guild stock and quota, total supply,
combat probabilities, fired event ids and rumour-to-event links never appear in a regular snapshot; they exist only in `DebugSnapshot`.
`InformationRuleTests` uses reflection to fail if any public Session type other than `DebugSnapshot` exposes such a name
or hands out a mutable Domain object. Never read `Debug` from shipped UI.

**One deliberate, user-approved exception (2026-10-09): `BusinessReport.CustomerCount`.** It is the customer count for the business
animation: `1 + N / 100` with `N` drawn uniformly from `[pop/2, pop]`. This exposes a coarse population band only; the population
itself and `N` never leave Session. `N` comes from a Session-only `presentationRng` (`GameSession(sim, presentationSeed)`;
`GameSession.Create` passes the seed), never the simulation RNG, so sim results per seed are unaffected by it.

## Changed / refresh pattern

`session.Changed` fires **once after every successful command or transition** (also draft edits such as `SetBuy`),
never after a rejected one. Handlers should re-read what they display; snapshots are cheap and never mutate
under you. Do not cache a snapshot across `Changed`.

## Attaching a view

A Unity bootstrap owns the `GameSession` (`GameSession.Create(params, seed, recipes, effects, events, villageName, shopName)` or `new GameSession(sim, presentationSeed, villageName, shopName)`)
and attaches each UI implementation through `ISessionView`. The real one is `Assets/Script/App/GameBootstrap.cs`: in `Start`
it converts the Data ScriptableObjects into Domain values, builds the `EconomySimulation` (seeded) and the `GameSession`,
then finds every `ISessionView` in the scene and calls `Bind` (and `Unbind` in `OnDestroy`). A view therefore never creates
or looks up the session itself — it only implements the interface and sits in the scene.

```csharp
public interface ISessionView { void Bind(GameSession session); void Unbind(); }
```

```csharp
public sealed class BuyPanel : MonoBehaviour, ISessionView
{
    GameSession session;

    public void Bind(GameSession s) { session = s; session.Changed += Refresh; Refresh(); }
    public void Unbind() { if (session != null) session.Changed -= Refresh; session = null; }

    void Refresh()
    {
        gameObject.SetActive(session.Phase == GamePhase.ShopOps);
        var draft = session.BuyDraft;
        if (draft == null) return;
        foreach (var line in draft.Lines) { /* slider.max = line.MaxQuantity; slider.value = line.Quantity; ... */ }
        confirmButton.interactable = draft.CanConfirm.Ok;
    }

    public void OnSlider(ItemId material, int value) => session.SetBuy(material, value);   // Changed -> Refresh
    public void OnConfirm() { var r = session.ConfirmBuy(); if (!r.Ok) ShowError(r.Error); }
}
```

Rumour text is in the snapshot (`RumourView.Text`), so a view needs no table for it. Item names still come from
`ItemTable.DisplayNameOf(ItemId)` (in `Assets/Script/Data`; a view may read that table for display text, nothing else in Data).

**Tip for immediate-mode UIs (IMGUI).** Do not call a command from inside `OnGUI`. A command raises `Changed`, and the handler
re-reads the snapshots, so the data (and the number of controls drawn) can change between IMGUI's Layout and Repaint passes, which throws.
Queue the click and run it in `Update` instead, and draw from cached snapshots. `Presentation/DebugSessionView.cs` does exactly this.

## Play log (`ActionApplied`, `PlayLogRecorder`)

`session.ActionApplied` (`event Action<PlayAction>`) fires once per **successful confirmed command**, just before `Changed`:
`ConfirmBuy`, `ConfirmCraft`, `ConfirmDisplay`, `SetCounterNow`, `Discard`, `RepairWarehouse`, `Research`, `OpenBusiness`, `Continue`.
Draft edits (`SetBuy`, `SetCraft`, `SetDisplay`, ...) and rejected commands never fire it. `PlayAction` is immutable:
`Kind`, `Day` and `Phase` (both **before** the command), `Items` (Buy = bought materials, Craft = material units loaded, Display = final counter amount of all 4 products,
CounterNow = that product's final counter amount, Discard = item and quantity), `Research` (`ResearchId?`), `Cost` (Buy = total spent, Repair = repair cost).

`Session/PlayLog/PlayLogRecorder(session, header, IPlayLogSink sink, Func<long> clockMs)` listens to `ActionApplied` and `Changed` (phase transitions) and
writes one JSON object per line (`PlayLogJson`, no System.Text.Json in Unity). Only snapshot-visible values are logged, never hidden ones (danger, population, guild, ...). Line types (`PlayLogKeys.FormatVersion` = 1):

| `t` | When | Fields |
|---|---|---|
| `header` | construction | `v, installId, sessionId, build, platform, seed, paramsHash, startedUtc` |
| `morning` | entering ShopOps (also at construction) | `day, gold, wh{used,cap,base,damaged,repairCost}, counter{used,cap}, workshop{used,cap}, items{Item:[warehouse,counter,workshop]}, quote{Item:[price,availableToBuy]}, mana` |
| `act` | each `ActionApplied` | `day, phase, k (PlayActionKind), items{Item:qty}, cost, research (only Research), ms` (ms = since entering the current phase) |
| `result` | entering Settlement | `day, revenue, purchaseCost, upkeepPaid, upkeepUnpaid, otherCost, gold, sold{}, crafted{}` |
| `night` | entering Night (then `sink.Flush()`) | `day, grade, cleared, defeat` (`cleared` = the dungeon was cleared tonight, `defeat` = `DefeatReason` name; both are what the next morning shows) |
| `end` | `WriteEnd(reason)` | `day, phase, reason` (then flush) |

`PlayLogHeader.ComputeParamsHash(SimulationParameters)` fingerprints all public parameters (FNV-1a 64-bit hex) so logs from different balance builds can be told apart.
`Sim.Runner --record-log file.jsonl` attaches a recorder to any bot run; `--analyze` / `--bot profile` consume these files (see `Tools/PlayLog/README.md`).

## Save (`SaveRecorder`, `SaveReplayer`)

Iron-man, single slot. A save (`SaveGame`) is the seed, the params hash and **every confirmed `PlayAction` so far** (the same stream as `ActionApplied`); no state is serialized, because the simulation is deterministic.

- **Saving:** `new SaveRecorder(session, seed, paramsHash, prior = null)` collects the actions and raises `Committed(SaveGame)` on each Settlement→Night `Continue` — the moment `EndDay` fixes the night and the next morning (events included) with the seeded RNG, so quitting during the night cannot undo it. **It does not raise `Committed` when that night ended the game** (`session.IsGameOver`): a finished game must not be resumable. App's `GameBootstrap` also deletes the save file on game over.
  `SaveGame.CurrentVersion` is **2** (dungeon norma rules): a version-1 save would replay into a different world, so `SaveStore` refuses it and the game starts new. The Session does no IO; App's `SaveStore` writes the file (`SaveSlot.FileName` = `save.json`).
- **Loading:** build a new session with the saved seed and call `SaveReplayer.Replay(session, save)`. It re-applies the actions in order (same mapping as `ReplayBot`), stops at the first rejected command and returns that `CommandResult` (no exceptions: tampered or unknown actions just fail), then does one `Continue` so the session lands on the next morning's `ShopOps`.
- **Order:** `Replay` requires a fresh day-1 `ShopOps` session (otherwise `WrongStage`) and must run **before** views, `SaveRecorder` and `PlayLogRecorder` attach, so replayed commands are neither re-recorded nor play-logged. Pass the replayed actions as `prior` to the new `SaveRecorder` so later commits keep stacking on them.
- **Mid-day loss:** progress after the last commit is not saved; quitting mid-day replays that day from its morning.
- `SaveSlot.ContinueRequested` (static, default false) carries Title's "continue" choice to the game scene; `ConsumeContinueRequest()` reads and clears it.

## Headless use

`Tools/Sim/Sim.Runner` drives the game purely through `GameSession` (bots use the same drafts and confirms a UI would).
