# Buy / Sell UI Structure Review (prototype, 1st pass)

Written: 2026-09-10 · Target: `ShopCanvas` in `Assets/Scenes/SampleScene.unity`
Screenshot: `Assets/Screenshots/BuyingPanel_20260910.png`
Review criteria: **prototype usefulness only.** ① Does screen complexity hurt fun? ② Is it favorable for verifying the feature (economic loop)?
UI glitches / icon · font / naming / component setting issues are collected separately in §4. (low priority)

---

## 1. Current structure

```
ShopCanvas  (ScaleWithScreenSize, ref 800x600, match 0)
├── BuyingPanel                    800x450, background image
│   ├── Title / TitleText          "Buying" banner
│   ├── ItemScrollView             560x220, ScrollRect(h:on, v:on) + vertical scrollbar
│   │   └── Viewport(Mask) / Content   543x300, no layout component (manual coordinates)
│   │       └── ItemPanel (1)~(4)      275x110, 2 columns x 2 rows
│   │           ├── nameText / goldText / NumberText
│   │           └── QuantitySlider     min 0 / max 1 / wholeNumbers off
│   └── InfoPanel                  560x110
│       └── TotalNumberText / TotalGoldText / ExtraSpaceText
├── PanelControllerDropdown        TMP_Dropdown ["BuyingPanel", "SellingPanel"]
└── TurnEndButton                  "Decide"
```

- The `SellingPanel` GameObject **doesn't exist yet.** Only the dropdown option exists.
- `Assets/Prefabs/ItemPanel.prefab` exists, but the 4 in the scene are **not prefab instances** (plain copies).
- 0 UI scripts wired up. (Note, 2026-09-14: `MarketModel.cs` is no longer commented out — it now exists as a real Domain class at `Assets/Script/Domain/MarketModel.cs`, added in a later stage.)

---

## 2. Overall assessment

**Conclusion: complexity isn't the problem. If anything, there's too little information, so "fun verification" isn't possible yet.**

The screen has only 4 chunks: title / item list / totals / decide button. No screen where the eye gets lost,
and it doesn't conflict with the design principle "the slider is the star" (§4.1). **There's no risk right now
of complexity hurting the fun.**

The problem is the opposite side. This game's fun comes from **the rationale for deciding** "how many at what price"
(gold on hand / remaining market stock / delta / storage headroom), but the only rationale currently on screen
is **the per-unit price alone.** What this screen currently verifies is only "moving the slider changes the number";
it does not verify "does the player end up agonizing over what to buy."

What's well handled:
- **Item = repeating card unit** — the structure holds even as item count grows. The scroll-view choice itself is correct.
- **All items exposed simultaneously** — buying is a problem of "how to split budget and storage across items,"
  which requires simultaneous comparison. The current structure satisfies this. (see §3-1)
- **A single decide button ends the turn** — this can be used as-is for the Month 1 goal of "complete a 1-day cycle with just a button."

---

## 3. Things to fix now (things that directly block feature verification)

### 3-1. Do not turn the scroll view into a "list of selection buttons" ★ most important

The planned structure (list item buttons in a scroll view → picking one shows only that item's panel with a slider below)
is a **master-detail view showing only one item at a time.** This is a significant loss for this game.

- Gold on hand and storage slots are **shared resources split across all items.** Spending on iron ore means you can't spend on leather.
- Making the player open items one at a time removes that trade-off from the screen, and the player has to
  substitute memory for round-trip clicking.
- The design doc's screen 04 requirement is also "item row × N", **all in one screen.**

The current scene's structure — **each item card carries its own slider and the cards are laid out in a list** — is correct.
Keep it as is. (Once item count exceeds 10, category tabs can be considered then. Not a concern at 3 items.)

### 3-2. 4 essential numbers missing from the screen

| Missing | What can't be verified without it | Where |
|---|---|---|
| **Gold on hand** | Budget constraint. If money is infinite, the slider is just number-twiddling, and "not buying is also a strategy" (§4.2) doesn't hold | Header (next to Title) |
| **Remaining market stock** | Basis for the slider's upper bound. Today's market stock limit is half of the buying constraint | Item card |
| **Delta ▲▼** | The entire core fun of the game (information gap · cross-checking, §4.3). With only the absolute price value, nobody reasons about it | Item card, next to the price |
| **Day counter** | The sense of a 1-turn lead time. Without knowing which day it is, "betting on tomorrow's quote" doesn't register | Header |

All 4 can be a single line of text each. The current screen has plenty of empty room to place them.

### 3-3. The slider still can't count in whole units

It's currently `min 0 / max 1 / wholeNumbers off`. `wholeNumbers = true` and `max = remaining market stock` need to be
set at runtime for this game's only manipulation, "how many," to actually work. Right now it can hold a value like 0.645.

### 3-4. No storage-overflow warning

`ExtraSpaceText` shows the remaining slots, but **there's no reaction when it's exceeded.**
For "storage is tight" (§4.2), one of the 3 core tensions, to hold, exceeding it needs to be visibly noticeable the moment it happens.
At prototype level, *ExtraSpaceText turning red + Decide button disabled* is enough.

### 3-5. Splitting buy / sell via a dropdown is reconsideration-worthy

Buying and displaying are **decisions within the same ③ trading phase**, and both consume storage headroom together.
Splitting them across screens makes it impossible to see at a glance "should I buy more iron ore, or increase the iron sword display slots."
Also, a dropdown for a binary choice takes 2 clicks.

- Minimum improvement: **2 tab buttons** (1 click)
- Better: during the prototype period, **show both via a top/bottom split.** The screen currently has more than half empty room, so it fits.

### 3-6. A vertical single-column row layout beats a 2-column grid

With 3 items, a 2-column layout makes the eye move left and right, which actually makes comparison harder.
The design doc's screen 04 layout — `item name | posted price ▲▼ | remaining market stock | slider | 0 Max | cost`
in **a single horizontal row** — aligns matching fields vertically across items, which is far faster to compare.
Recommend widening the card to 560 wide and stacking them vertically.

### 3-7. `0` / `Max` buttons (design doc requirement, missing)

Hitting exactly 0 or the maximum via a slider is fiddly. Balancing tests repeatedly poke "buy everything / buy nothing,"
so this **directly affects verification speed.** Two small buttons per card.

### 3-8. Clean up the repeated-instance structure now

- `ItemPanel.prefab` exists, but the 4 in the scene are **disconnected copies.** Editing the prefab doesn't propagate.
- `Content` has no layout component, so coordinates are placed by hand. This breaks the moment item count starts coming from data.

→ Delete the 4 in the scene, attach `VerticalLayoutGroup` + `ContentSizeFitter(vertical: PreferredSize)` to `Content`,
then **Instantiate the prefab at runtime for however many items there are.** Changing 3 items to 6 becomes a one-line code change.

### 3-9. Script layering

No UI scripts exist yet. When attaching them, follow the `Docs/스크립트_구조.md` layer-① rule (UI calls the system,
and results are consumed by subscribing to events). Just don't let `BuyPanel` hold a direct reference to `EconomySimulation`.
Keeping this rule is what allows the high-speed balancing loop to run without UI.

---

## 4. Low priority — list to clean up later

### 4-1. UI glitches / layout

- [ ] `ItemScrollView`'s ScrollRect `horizontal = true` — there's no horizontal scrollbar and the content width fits exactly. **Set to false.** Currently there's a sideways-draggable wobble.
- [ ] `Content` height is fixed at 300 but actual content is 220 — the bottom 80px of empty space is scrollable. Fixed by ContentSizeFitter.
- [ ] `ItemPanel (1)`, `(2)` stick out about 6px left/right past the Viewport and **get clipped by the mask.**
- [ ] The vertical scrollbar overlaps the Viewport and encroaches on the right-column cards. Shrink the Viewport by the scrollbar width.
- [ ] Most children have stretch anchors (0,0)-(1,1) but fixed sizeDelta sizes. Changing resolution stretches them unintentionally. Fixed-size elements should anchor to the corresponding corner/center.
- [ ] `CanvasScaler` reference resolution is 800x600 (4:3) but the actual is 16:9. Recommend `1920x1080`, `match 0.5`.
- [ ] `TurnEndButton`'s text is `"Decide\n"` — the line break throws off vertical centering.
- [ ] Right-aligned text reads better for numeric values. Currently all left-aligned.

### 4-2. Icons / fonts

- [ ] `ItemPanel` has **no icon slot (Image).** It's in the plan, so reserve a spot for it in the prefab.
- [ ] Only the TMP default font exists, **no Korean font asset.** Putting Korean text in now would render as all □. Since playtest copy is in Korean, making a Korean SDF asset early pays off.

### 4-3. Naming

- [ ] Mixed casing: `nameText`, `goldText` (lowercase start) vs `NumberText`, `TotalNumberText` (uppercase start).
- [ ] `ItemPanel (1)` ~ `(4)` — auto-generated names with parentheses and spaces. Looking them up by name in code breaks. (Naturally resolved by switching to runtime creation)
- [ ] **Ambiguously named**
  - `TotalNumberText` / `TotalGoldText` → doesn't reveal whether it's buy or sell. Use something like `BuyQuantityText` / `BuyCostText`.
  - `ExtraSpaceText` → should have "storage" in the name, like `StorageFreeText`.
  - `goldText` → it's the per-unit price, so `UnitPriceText`.
  - `NumberText` → `QuantityText`.
- [ ] Dropdown option text is `BuyingPanel` / `SellingPanel` — **the object name is shown to the player verbatim.** Use "Buy Materials" / "Sell Goods" instead.
- [ ] `PanelControllerDropdown` — a name that disappears once switched to tabs.

### 4-4. Component settings

- [ ] `QuantitySlider`: `wholeNumbers` off, `min 0 / max 1` still at defaults (→ §3-3, this one is actually high priority).
- [ ] `raycastTarget` is on for all background images and text. Turn it off for anything that doesn't need to receive clicks.
- [ ] `Button` / `Slider` have zero `onValueChanged`, `onClick` listeners (expected, since scripts aren't implemented yet).
- [x] `MarketModel.cs` is entirely commented out — the first Domain-layer class, a candidate to start alongside 3-9. → resolved (2026-09-14): `MarketModel` is implemented at `Assets/Script/Domain/MarketModel.cs` (posted-price determination), no longer commented out.

---

## 5. Recommended order

1. Make the slider integral + max = remaining market stock (§3-3)
2. Gold on hand · Day in the header, remaining market stock · delta on the card (§3-2)
3. Switch to `Content` layout + runtime prefab instantiation (§3-8)
4. Storage-overflow warning (§3-4), `0` / `Max` buttons (§3-7)
5. Rearrange into a vertical single-column row layout (§3-6)
6. Split buy/sell into tabs or a top/bottom split (§3-5) → write the new `SellingPanel` at this point
7. `BuyPanel` script + minimal `MarketModel` implementation to wire up a 1-day cycle (§3-9)

The §4 list can be cleaned up all at once after step 7 without being too late.
