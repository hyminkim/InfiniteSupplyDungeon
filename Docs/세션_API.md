# Session API (UI contract)

`Assets/Script/Session` (assembly `InfiniteSupplyDungeon.Session`, pure C#, no UnityEngine) is the **only** thing a UI may depend on.
The UI reads immutable snapshots, calls commands, and re-renders on one `Changed` event. It never touches `Domain`
objects, and Session never references Presentation. Layout is free to change; this contract is not.

## Phases

```
Morning -> Quote -> ShopOps --OpenBusiness--> Business -> Settlement -> Night -> Morning (next day)
   ^ Continue      Continue                    Continue    Continue*     Continue
```
Day 1 starts at **Quote** (no night yet). `*` Settlement -> Night runs the night (`EndDay`) and is rejected with
`OverflowNotCleared` while the warehouse overflows. `OpenBusiness` is rejected the same way. These two are the only
places a day advances, so a day can never advance twice. `Day` during Night is the day that just ended.

Any command called in the wrong phase returns `WrongStage`, changes nothing and raises no `Changed`.

## Commands (all return `CommandResult { Ok, Error }`; player mistakes never throw)

| Command | Legal in | Notes |
|---|---|---|
| `Continue()` | Morning, Quote, Business, Settlement | ShopOps leaves via `OpenBusiness`. `CanContinue()` previews. |
| `OpenBusiness()` | ShopOps | Unconfirmed drafts are discarded. `CanOpenBusiness()` previews. |
| `SetBuy(material, qty)` / `SetBuyMax(material)` / `ClearBuy()` | ShopOps | Draft only. qty < 0 -> `InvalidQuantity`, non-material -> `NotAMaterial`; clamped to `MaxQuantity`. |
| `ConfirmBuy()` | ShopOps | Validates the whole draft, applies all-or-nothing (Materials order), clears draft. Empty draft -> `InvalidQuantity`. Overflow from buying is allowed. |
| `SetDisplay(product, target)` / `SetDisplayMax(product)` / `ClearDisplay()` | ShopOps | Draft only. Clamped to `MaxTarget`. `ClearDisplay` resets targets to the current counter. |
| `ConfirmDisplay()` | ShopOps | Decreases first, then increases (a swap at a full counter works). All-or-nothing. No change -> `InvalidQuantity`. Returning goods needs warehouse room (`WouldOverflow`). |
| `Discard(item, qty)` | ShopOps, Settlement | Warehouse only. |
| `Expand(zone)` | ShopOps, Settlement | One step (`ZoneUpgrade.Step`) at `NextCost` (emergency multiplier while the warehouse overflows). |
| `Research(product)` | ShopOps | One level. |
| `RepairWarehouse()` | ShopOps, Settlement | Recovers next morning. |

Drafts start each ShopOps at buy = 0 and display = current counter. After anything that changes gold/stock/capacity
(discard, expand, research, repair, confirm) drafts are re-clamped to what is still allowed.

## Snapshots (fresh immutable objects on every read; lists are read-only)

| Property | Valid | Contents |
|---|---|---|
| `Morning` | from Morning of day 2 until the next Morning (null on day 1) | `Grade` (the only combat info), `Raid` (exact per-item losses, newly damaged), `Rumours` (new), `PreviousRumours` |
| `Quote` | always | Per item: price, delta, `AvailableToBuy` (materials: remaining quota) |
| `Shop` | always | Gold, warehouse gauge (+ overflow, repair), counter, workshop, per-item stock |
| `BuyDraft`, `DisplayDraft` | ShopOps only (else null) | Lines with Max, totals, `CanConfirm` (drives the button state) |
| `Business` | after OpenBusiness until the next ShopOps (else null) | Player sales per product + total. No competitor data |
| `Settlement` | Settlement only | Revenue, PurchaseCost, Upkeep, NetProfit (= Revenue - PurchaseCost - UpkeepPaid), GoldNow, Crafted, `Overflow` |
| `Night` | Night only | Grade + combat rounds. The raid is **not** revealed here; the next Morning does |
| `Upgrades` | always | Zone expansion, research, repair: cost and `CanAfford` |
| `Debug` | always | **Dev/balancing only** (see below) |

During Night, `Shop`, `Quote` and `Upgrades` show the state from before the night, so the raid cannot leak early.

## Information rule (core design pillar)

Snapshots contain only what the player may see. Danger, adventurer population/cash/CP, competitor state, total supply,
combat probabilities and fired event ids never appear in a regular snapshot; they exist only in `DebugSnapshot`.
`InformationRuleTests` uses reflection to fail if any public Session type other than `DebugSnapshot` exposes such a name
or hands out a mutable Domain object. Never read `Debug` from shipped UI.

## Changed / refresh pattern

`session.Changed` fires **once after every successful command or transition** (also draft edits such as `SetBuy`),
never after a rejected one. Handlers should re-read what they display; snapshots are cheap and never mutate
under you. Do not cache a snapshot across `Changed`.

## Attaching a view

A Unity bootstrap owns the `GameSession` (`GameSession.Create(params, seed, phrases, events)` or `new GameSession(sim)`)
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
