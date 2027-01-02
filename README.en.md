# Lilly Trader Trade Control

A RimWorld 1.7 mod for controlling trader trade eligibility and generated stock.

## Features

- Independently enable or disable rule application for your own trader, visitors, caravans, orbital traders, settlements, and other traders.
- The default own-trader name is **Lilly**. It matches `ITrader.TraderName` exactly, ignoring letter case.
- Adds this mod's dedicated orbital trader, `Lilly_OrbitalTrader`. Silver quantity and the total market value target of merchandise are configured independently.
- Merchandise candidates reuse the existing **Trader Sells** allow/deny selection. Items disabled in Manage Trade Items are excluded before generation.
- Items with zero or negative market value can still be included under a separate distinct-Def limit, but do not contribute to the merchandise value target.
- Candidate scanning and Thing creation are spread over multiple game ticks. Only the copied primitive-data stock plan is calculated on a worker thread; Thing creation and trader post-processing remain on the main thread.
- Edit **Trader Sells** and **Trader Buys** in separate columns of one item-management window.
- Browse items using the **source-mod list and hierarchical category tree** on the left, provided by Lilly Framework. Selecting a parent category includes items in its descendants.
- **Trader can buy all items** overrides trader-group toggles, per-item buy selections, ThingDef tradeability, and market-value restrictions. Stale goods and apparel worn by corpses remain excluded.
- Configure a numeric per-ThingDef generation limit for non-stackable items. The default is 5.
- Avoid price-based count calculations when market value is zero or negative.
- Calculate trader-side aggregates using long; negative or out-of-int-range results are treated as int.MaxValue.

## Mod Settings layout

The Mod Settings main window separates trader groups and trade/stock options into two columns, with diagnostics in a dedicated section below. Open **Advanced Numeric Settings** in the trade/stock panel to adjust the valued item-Def range, global stock-stack cap, candidate scan and generation throughput per tick, preparation retry delay, market-value overshoot allowance, valueless-item counts, price weighting, quantity variation, and other-trader cleanup interval.

## How to use

1. Open Options > Mod Settings > Lilly Trader Trade Control.
2. Select the trader groups to which the settings should apply.
3. The default own-trader identifier is `Lilly`. A trader whose `ITrader.TraderName` matches this exact name (case-insensitive) is classified as **Own**.
4. Enable Remove Other Traders to remove unclassified traders other than the named own trader.
5. Enter the maximum number of generated non-stackable items. A value of 0 disables non-stackable stock generation.
6. Use **Call Own Trader** to summon only this mod's dedicated Lilly orbital trader. The same action is available under the developer menu at `Lilly Trader > Call mod-created Lilly trader`.
7. The target player-home map must have a powered comms console and an active orbital trade beacon. The same dedicated trader kind may be summoned multiple times; each call creates a separate TradeShip. Enable Automatic Trader Visits in Advanced Numeric Settings to configure periodic summons and stay length.
8. Open **Manage Trade Items** and narrow the item set using the source-mod list and category tree on the left.
9. Use search and the radio-button view filter to show all items, trader-sell selected/unselected, or trader-buy selected/unselected. Large lists virtualize visible rows, separate the search and radio-filter rows, and a checkbox change in the All Items view does not rebuild the entire tree.
10. Apply bulk allow/deny operations to the currently visible search, mod, and category results.

Settings are written to ModSettings immediately after a change and are written once more when the item-management window closes. Save exceptions are reported to Player.log. Searching, changing the selected mod or category, and changing the view filter do not reset item selections. Category foldouts are transient navigation state for the current window.

## Trade directions

| Column | Meaning |
|---|---|
| Trader Sells | The player may buy this item from a trader |
| Trader Buys | The player may sell this item to a trader |

Trader Sells adds a restriction to the existing TraderKindDef/StockGenerator stock. Enabling an item does not inject it into a trader whose original stock generators do not generate or handle it.

Trader Buys preserves vanilla market-value, category, freshness, biocoding, faction, and other validity checks. The all-items option can bypass the per-item selection and vanilla Tradeability flag, but does not bypass the remaining trade safety checks.

## Non-stackable and valueless items

- The non-stackable cap applies per ThingDef in generated trader stock.
- The default is 5 and the value is editable through an integer field.
- When there is no explicit count range and market value is not positive, the mod does not derive a quantity from price.
- The stock-generation utility and final TraderStock ThingSetMaker output are guarded. The mod does not remove stock again after TradeShip.GenerateThings completes, and opening a trade window does not mutate existing stock. Minified items are counted by their inner ThingDef.

## Overflow handling

Trader-side aggregate counts are saturated at the maximum integer value when the long sum exceeds the int range or wraps to a negative result. The trader-specific guard does not alter colony-side inventory counts.

## Mod-owned Lilly trader

- This mod defines the dedicated `Lilly_OrbitalTrader` TraderKindDef. The summon action never randomly chooses a vanilla or third-party trader kind. Its XML merchandise StockGenerator is eligibility-only: it yields no stock and keeps Root merchandise recognized by `TraderKindDef.WillTrade`. Actual merchandise is supplied exclusively by the prepared cache.
- Silver is generated by the dedicated `StockGenerator_LillySilver`, which creates the configured minimum/maximum unit count directly without mutating a shared vanilla generator. The selected quantity and actual generated stacks/units are logged. Silver is excluded from the merchandise value target.
- The merchandise market-value target defaults to 30,000–60,000. A target is chosen from this range before preparation, then the actual `Thing.MarketValue × stackCount` values are summed. Generated merchandise is capped at 110% of the target. If the candidate pool or item generation cannot reach the target, the actual value and shortfall are logged.
- Candidates are collected from the full `Root` ThingCategory hierarchy and must pass `TraderCanSell`, the Archotech tech-level limit, and the existing **Trader Sells** allow state in Manage Trade Items. The stock cache does not create a duplicate item-selection list.
- Items with zero or negative market value are excluded from the value sum and may be generated under a separate distinct-ThingDef limit (default 5). A Thing whose actual generated market value is unexpectedly zero or negative is counted against the same limit.
- The plan selects up to 25–40 market-valued item Defs by default, but only when each item can fit within the remaining estimated value budget. It reduces the selected count when the target is too small instead of selecting expensive Defs that are all discarded. Up to the configured number of valueless Defs may also be added. Value-priced stackable items have no fixed per-Def quantity or stack cap; their counts are determined by the remaining total-value budget. A global limit of 500 generated stacks and the 110% value ceiling remain. The configured per-Def non-stackable limit remains active, and valueless stackable items use a separate 5–30 unit range.
- Candidate scanning is split across game ticks. Pure stock-plan calculation runs on a worker thread using copied names and numeric values only. `StockGeneratorUtility`, `PostGeneratedForTrader`, and ThingOwner operations run in bounded batches on the main thread. Completed merchandise is stored in a saveable ThingOwner owned by a WorldComponent.
- Summoning only generates the small Silver stock and transfers the already-prepared merchandise cache into the TradeShip. A summon request made during preparation is queued and returns immediately; the trader is spawned automatically on the tick the cache becomes ready. The summon path never scans candidates or generates merchandise.
- Use **Regenerate Stock** in Mod Settings to discard and rebuild the merchandise cache for the current player-home map.
- The visible trader name comes from the own-trader-name setting (default `Lilly`). Multiple dedicated ships can be summoned independently.
- Stock-preparation failure reports include the plan size, skipped entries, generated counts, target/actual value, and the cheapest eligible candidates to distinguish an insufficient target from Thing-generation failures.
- The target map must be a player-home map with a powered comms console and an active orbital trade beacon.
- Automatic visits are opt-in in Advanced Numeric Settings (default OFF). Enabling them triggers the first visit attempt immediately; subsequent attempts use the configured interval (15 in-game days by default). A new Lilly ship stays for 2 in-game days by default. If the comms console or powered orbital trade beacon is unavailable, the visit remains due and retries when the requirements are met. The next visit tick is saved with the world, manual summoning remains available, and an existing Lilly ship prevents duplicate visits. The separate **Log automatic visit diagnostics** option records scheduling, attempt results, and changed blocking reasons in ButtonActions.log; repeated identical blocking reasons are not spammed, and the option can be turned off.

## Trader classification and Remove Other Traders

- **Own** is not a special vanilla trader class. It is any `ITrader` whose `TraderName` exactly matches the configured own-trader name. The default is `Lilly`, compared without regard to letter case. Pawn traders expose the Pawn's short name; caravans expose their trader-tracker name.
- Pawn visitors, Caravans, TradeShips, and Settlements continue to use their dedicated groups. They are not removed by Remove Other Traders.
- **Remove Other Traders** removes unclassified `ITrader` entities that do not match the own-trader name. It uses the entity lifecycle: `WorldObject.Destroy()` (including map cleanup for map parents), `PassingShip.Depart()`, or `Thing.Destroy(Vanish)`. New unclassified traders are checked when added/spawned, and existing entities are scanned on world initialization and periodically.
- A third-party mod may implement `ITrader` through a wrapper with no common entity-removal lifecycle. Such an object cannot be physically removed automatically, so it remains in place with its trade UI usable; an unsupported-type warning is logged once per owner type.

## Diagnostics and manual checks

Use the diagnostic buttons at the bottom of Mod Settings or the `Lilly Trader` developer actions.

- **Inspect trader entities** logs each detected ITrader's name, runtime type, TraderKindDef, source mod, resolved group, and the reason it is preserved or considered removable.
- **Run other trader cleanup now** immediately scans supported world entities when Remove Other Traders is enabled and reports the number removed.
- **Inspect non-stackable trader stock** logs each over-limit ThingDef, its current count, and its source mod.
- **Enforce non-stackable stock limits now** reapplies the configured per-ThingDef limit to currently mutable trader inventories. Visitor Pawn and Caravan personal inventories are excluded.

Diagnostic button clicks and detailed reports are stored separately in `Config/LillyTraderTradeControl/ButtonActions.log`. Use **Open Log Folder** at the bottom of Mod Settings to open this directory. Player.log is stored separately in RimWorld's log location and contains Harmony initialization and general runtime errors. Under the current classification rules, every `TradeShip` is classified as `Orbital` regardless of source mod, so it is preserved by Remove Other Traders. Settlements, caravans, and visitor Pawns are also preserved as their respective groups.

## Compatibility and limitations

- Target: RimWorld 1.7
- Required dependencies: Harmony 3.0 and Lilly Framework
- Harmony patches are applied independently by class. A patch targeting an API unavailable in the current game version is skipped with a warning instead of aborting mod initialization and hiding the settings entry.
- GTG Trader Core is an architectural reference only. It is not a required dependency and no GTG DLL/source is bundled.
- Third-party ITrader implementations may be classified as Other.
- The Windows/.NET SDK 10 GitHub Actions Release build succeeded, including compilation and automatic DLL commit. In-game verification of trader arrival, removal, and stock-cap enforcement remains pending.

## Development

- [AI work guide](AI_WORK_GUIDE.md)
- [Development plan and test tracking](plan.md)
- [RimWorldModBase shared rules](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)

## License

GNU General Public License v3.0 only (GPL-3.0-only). Copyright (C) 2026 Lilly. See the repository LICENSE file.

## Settings display and diagnostics

- Numeric input buffers are initialized from the loaded settings when the options window is first opened, so the displayed values match persisted values.
- Check Player.log for `Mod Settings loaded` and `Mod Settings saved` entries to inspect the settings file path and key values.
