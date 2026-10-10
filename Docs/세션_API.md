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
| `Expand(zone)` | ShopOps | One step (`ZoneUpgrade.Step`) at `NextCost` (emergency multiplier while the warehouse overflows). Not legal at Settlement (emergency expansion was dropped there). |
| `Research(product)` | ShopOps | One level. |
| `RepairWarehouse()` | ShopOps, Settlement | Recovers next morning. |

Crafted products go to the warehouse only (never straight to the counter). Settlement clearance is therefore: move goods to the
counter with the display commands first, then `Discard` what is left.

Drafts start each ShopOps at buy = 0, craft = 0 and display = current counter. After anything that changes gold/stock/capacity
(discard, expand, research, repair, confirm buy/craft/display) drafts are re-clamped to what is still allowed.

## Snapshots (fresh immutable objects on every read; lists are read-only)

| Property | Valid | Contents |
|---|---|---|
| `Morning` | from ShopOps of day 2 until the next night ends (null on day 1) | `Grade` (the only combat info), `Raid` (exact per-item losses, newly damaged), `Rumours` (new), `PreviousRumours`, `YesterdayRevenue` |
| `Quote` | always | Per item: price, delta, `AvailableToBuy` (materials: remaining quota) |
| `QuoteHistory` | always | `Days`: index 0 = today, 1 = yesterday, 2 = day before; max 3 days (day 1 has one) |
| `RumourBoard` | always | `Days`: every revealed day's rumours, oldest -> newest; only the latest day is `IsNew`. Empty on day 1 |
| `Shop` | always | Gold, warehouse gauge (+ overflow, repair), counter, workshop, per-item stock and `AverageCost` (rounded weighted average; a Session-side ledger that does not affect the economy; UI shows "-" at 0 stock) |
| `BuyDraft` | ShopOps only (else null) | Lines with Max (capped by gold, quota and free warehouse space), totals, `WarehouseUsedAfter` / `WarehouseCapacity`, `CanConfirm` (drives the button state) |
| `CraftDraft` | ShopOps only (else null) | `CraftPreview`: per recipe `InWarehouse`, `InWorkshop`, `Quantity`, `MaxQuantity`, `ExpectedProducts`; `WorkshopUsedAfter` / `WorkshopCapacity`, `CanConfirm` |
| `DisplayDraft` | ShopOps and Settlement (else null) | Lines with Max, totals, `CanConfirm` |
| `Business` | after OpenBusiness until the next ShopOps (else null) | Player sales per product + total, `CustomerCount` (animation only, see below). No competitor data |
| `Settlement` | Settlement only | Revenue, PurchaseCost, Upkeep, `OtherCost` (research + expansion + repair today), NetProfit (= Revenue - PurchaseCost - UpkeepPaid - OtherCost), GoldNow, `Sales` and `Purchases` (per-item quantity / cost), `Crafted` (`CraftedRow` = {Product, Quantity}), `Overflow` |
| `Night` | Night only | Grade + combat rounds. The raid is **not** revealed here; the next day's `Morning` report does |
| `Upgrades` | always | Zone expansion, research, repair: cost and `CanAfford` |
| `Debug` | always | **Dev/balancing only** (see below) |

During Night, `Shop`, `Quote`, `QuoteHistory` and `Upgrades` show the state from before the night, so the raid cannot leak early.

## Information rule (core design pillar)

Snapshots contain only what the player may see. Danger, adventurer population/cash/CP, competitor state, total supply,
combat probabilities and fired event ids never appear in a regular snapshot; they exist only in `DebugSnapshot`.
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

A Unity bootstrap owns the `GameSession` (`GameSession.Create(params, seed, phrases, events)` or `new GameSession(sim, presentationSeed)`)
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

Display text is not in snapshots: rumours carry only a `PhraseId`, resolved with `EventTable.PhraseTextOf(PhraseId)`, and item names
come from `ItemTable.DisplayNameOf(ItemId)` (both in `Assets/Script/Data`; a view may read these two tables, nothing else in Data).

**Tip for immediate-mode UIs (IMGUI).** Do not call a command from inside `OnGUI`. A command raises `Changed`, and the handler
re-reads the snapshots, so the data (and the number of controls drawn) can change between IMGUI's Layout and Repaint passes, which throws.
Queue the click and run it in `Update` instead, and draw from cached snapshots. `Presentation/DebugSessionView.cs` does exactly this.

## Headless use

`Tools/Sim/Sim.Runner` drives the game purely through `GameSession` (bots use the same drafts and confirms a UI would).
