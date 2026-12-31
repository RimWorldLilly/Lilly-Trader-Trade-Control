using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Lilly.TraderTradeControl
{
    /// <summary>
    /// Registers the merchandise ThingDefs accepted by the dedicated trader.
    /// When summoned via LillyTraderCaller, actual merchandise comes from
    /// LillyTraderStockCacheWorldComponent and this generator yields nothing.
    /// When Lilly_OrbitalTrader is spawned through an external path without a
    /// transferred cache, GenerateThings produces fallback stock using the
    /// same configured filters and market-value planning rules.
    /// </summary>
    public sealed class StockGenerator_LillyRootCategory : StockGenerator
    {
        public ThingCategoryDef categoryDef;

        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null)
        {
            if (LillyTraderCaller.IsPreparedStockCallActive)
                yield break;

            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            settings?.NormalizeNumericSettings();

            TechLevel techLimit = maxTechLevelBuy > TechLevel.Undefined
                ? maxTechLevelBuy
                : TechLevel.Archotech;

            var deniedSellDefNames = new HashSet<string>(
                settings?.deniedTraderSellDefs ?? new List<string>(),
                StringComparer.Ordinal);
            var seenDefNames = new HashSet<string>(StringComparer.Ordinal);
            var candidates = new List<LillyTraderStockCacheWorldComponent.CandidateSnapshot>();

            IEnumerable<ThingDef> sourceDefs = categoryDef?.DescendantThingDefs;
            if (sourceDefs != null)
            {
                foreach (ThingDef def in sourceDefs)
                {
                    if (def == null || def == ThingDefOf.Silver || !seenDefNames.Add(def.defName))
                        continue;

                    if (!def.tradeability.TraderCanSell()
                        || def.techLevel > techLimit
                        || deniedSellDefNames.Contains(def.defName))
                        continue;

                    float baseValue = def.BaseMarketValue;
                    if (float.IsNaN(baseValue) || float.IsInfinity(baseValue))
                        baseValue = 0f;

                    candidates.Add(new LillyTraderStockCacheWorldComponent.CandidateSnapshot
                    {
                        DefName = def.defName,
                        BaseMarketValue = baseValue,
                        StackLimit = Math.Max(1, def.stackLimit)
                    });
                }
            }

            if (candidates.Count == 0)
            {
                string emptyReport = "Category=" + (categoryDef?.defName ?? "(null)")
                    + "; DeniedSellDefs=" + deniedSellDefNames.Count
                    + "; TechLimit=" + techLimit
                    + "; Reason=No eligible candidates for fallback stock.";
                TraderActionLog.WriteReport("전용 Root 재고 폴백 생성 실패", emptyReport);
                MyLog.Warning("Lilly fallback stock generator found no eligible candidates. " + emptyReport);
                yield break;
            }

            settings?.NormalizeNumericSettings();
            var settingsSnapshot = new LillyTraderStockCacheWorldComponent.SettingsSnapshot
            {
                MinimumValue = settings?.lillyTraderStockValueMin ?? 30000,
                MaximumValue = settings?.lillyTraderStockValueMax ?? 60000,
                MaxNonStackablePerDef = settings?.maxUnstackableItemsPerDef ?? 5,
                MaxValuelessDefs = settings?.maxValuelessStockDefs ?? 5,
                MaxGeneratedThingStacks = settings?.maxGeneratedStockStacks ?? TraderTradeControlSettings.DefaultMaxGeneratedStockStacks,
                MinValuedDefCount = settings?.minValuedStockDefs ?? TraderTradeControlSettings.DefaultMinValuedStockDefs,
                MaxValuedDefCount = settings?.maxValuedStockDefs ?? TraderTradeControlSettings.DefaultMaxValuedStockDefs,
                CandidateDefsPerTick = settings?.stockCandidateDefsPerTick ?? TraderTradeControlSettings.DefaultStockCandidateDefsPerTick,
                GenerationDefsPerTick = settings?.stockGenerationDefsPerTick ?? TraderTradeControlSettings.DefaultStockGenerationDefsPerTick,
                RetryDelayTicks = settings?.stockRetryDelayTicks ?? TraderTradeControlSettings.DefaultStockRetryDelayTicks,
                MarketValueOvershootPercent = settings?.stockMarketValueOvershootPercent ?? TraderTradeControlSettings.DefaultStockMarketValueOvershootPercent,
                MinValuelessStackableCountPerDef = settings?.minValuelessStackableCountPerDef ?? TraderTradeControlSettings.DefaultMinValuelessStackableCountPerDef,
                MaxValuelessStackableCountPerDef = settings?.maxValuelessStackableCountPerDef ?? TraderTradeControlSettings.DefaultMaxValuelessStackableCountPerDef,
                MaxValuelessNonStackableCountPerDef = settings?.maxValuelessNonStackableCountPerDef ?? TraderTradeControlSettings.DefaultMaxValuelessNonStackableCountPerDef,
                PriceWeightExponentPercent = settings?.stockPriceWeightExponentPercent ?? TraderTradeControlSettings.DefaultStockPriceWeightExponentPercent,
                PriceWeightMaxMarketValue = settings?.stockPriceWeightMaxMarketValue ?? TraderTradeControlSettings.DefaultStockPriceWeightMaxMarketValue,
                CountVariationPercent = settings?.stockCountVariationPercent ?? TraderTradeControlSettings.DefaultStockCountVariationPercent
            };

            LillyTraderStockCacheWorldComponent.StockPlan plan =
                LillyTraderStockCacheWorldComponent.BuildStockPlan(
                    candidates,
                    settingsSnapshot,
                    LillyTraderStockCacheWorldComponent.NextSeed());

            double targetMarketValue = plan.TargetValue;
            double generatedMarketValue = 0d;
            int generatedDefCount = 0;
            int generatedStackCount = 0;
            int skippedEntryCount = 0;
            var actualValuelessDefNames = new HashSet<string>(StringComparer.Ordinal);
            var generatedSummary = new List<string>();

            foreach (LillyTraderStockCacheWorldComponent.StockPlanEntry entry in plan.Entries)
            {
                if (generatedStackCount >= settingsSnapshot.MaxGeneratedThingStacks)
                    break;
                if (!entry.CandidateWasValueless && generatedMarketValue >= targetMarketValue)
                    continue;

                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(entry.DefName);
                if (def == null || !def.tradeability.TraderCanSell())
                {
                    skippedEntryCount++;
                    continue;
                }

                List<Thing> accepted = new List<Thing>();
                try
                {
                    int remainingStackCapacity = settingsSnapshot.MaxGeneratedThingStacks - generatedStackCount;
                    long maxUnitsForRemainingStacks = (long)Math.Max(1, def.stackLimit) * remainingStackCapacity;
                    int requestedCount = (int)Math.Min((long)entry.Count, maxUnitsForRemainingStacks);
                    foreach (Thing thing in StockGeneratorUtility.TryMakeForStock(def, requestedCount, faction))
                    {
                        if (thing == null || thing.Destroyed || thing.stackCount <= 0)
                            continue;

                        if (generatedStackCount >= settingsSnapshot.MaxGeneratedThingStacks)
                        {
                            thing.Destroy(DestroyMode.Vanish);
                            break;
                        }

                        if (!TryAcceptFallbackThing(
                            thing,
                            entry.DefName,
                            targetMarketValue,
                            settingsSnapshot.MaxValuelessDefs,
                            settingsSnapshot.MarketValueOvershootPercent / 100d,
                            actualValuelessDefNames,
                            ref generatedMarketValue))
                        {
                            thing.Destroy(DestroyMode.Vanish);
                            continue;
                        }

                        generatedStackCount++;
                        accepted.Add(thing);
                        if (generatedStackCount >= settingsSnapshot.MaxGeneratedThingStacks)
                            break;
                    }
                }
                catch (Exception exception)
                {
                    skippedEntryCount++;
                    MyLog.Warning("Could not generate fallback stock for ThingDef '" + entry.DefName
                        + "': " + exception.GetType().Name + ": " + exception.Message);
                    TraderActionLog.WriteReport("전용 Root 재고 폴백 항목 예외",
                        "ThingDef=" + entry.DefName + "; " + exception);
                }

                if (accepted.Count > 0)
                {
                    generatedDefCount++;
                    for (int i = 0; i < accepted.Count; i++)
                    {
                        Thing thing = accepted[i];
                        if (generatedSummary.Count < 40)
                            generatedSummary.Add(entry.DefName + " x" + thing.stackCount);
                        yield return thing;
                    }
                }
                else
                {
                    skippedEntryCount++;
                }
            }

            string report = "Trigger=ExternalOrNoCache"
                + "; Tile=" + forTile.tileId
                + "; Faction=" + (faction?.Name ?? "(none)")
                + "; EligibleValuedDefs=" + plan.EligibleValuedDefs
                + "; EligibleValuelessDefs=" + plan.EligibleValuelessDefs
                + "; PlannedDefs=" + plan.Entries.Count
                + "; GeneratedDefs=" + generatedDefCount
                + "; GeneratedStacks=" + generatedStackCount
                + "; SkippedEntries=" + skippedEntryCount
                + "; ValuelessDefs=" + actualValuelessDefNames.Count
                + "; TargetMarketValue=" + targetMarketValue.ToString("F0", CultureInfo.InvariantCulture)
                + "; ActualMarketValue=" + generatedMarketValue.ToString("F0", CultureInfo.InvariantCulture)
                + "; Generated=" + (generatedSummary.Count == 0 ? "(none)" : string.Join(", ", generatedSummary));
            TraderActionLog.WriteReport("전용 Root 재고 폴백 생성", report);
            if (generatedStackCount == 0)
                MyLog.Warning("Lilly fallback Root stock generator produced no sellable goods. " + report);
        }

        private static bool TryAcceptFallbackThing(
            Thing thing,
            string defName,
            double targetMarketValue,
            int maxValuelessDefs,
            double maximumOvershootRatio,
            HashSet<string> actualValuelessDefNames,
            ref double generatedMarketValue)
        {
            float unitValue;
            try
            {
                unitValue = thing.MarketValue;
            }
            catch (Exception exception)
            {
                MyLog.Warning("Could not read fallback market value for '" + defName
                    + "': " + exception.GetType().Name);
                unitValue = 0f;
            }

            bool hasValue = unitValue > 0f && !float.IsNaN(unitValue) && !float.IsInfinity(unitValue);
            if (hasValue)
            {
                double ceiling = targetMarketValue * maximumOvershootRatio;
                double remaining = Math.Max(0d, ceiling - generatedMarketValue);
                int allowedUnits = (int)Math.Min(thing.stackCount, Math.Floor(remaining / unitValue));
                if (allowedUnits <= 0)
                    return false;
                if (allowedUnits < thing.stackCount)
                    thing.stackCount = allowedUnits;

                double actualValue = unitValue * thing.stackCount;
                if (double.IsNaN(actualValue) || double.IsInfinity(actualValue) || actualValue <= 0d)
                    return false;

                generatedMarketValue += actualValue;
                return true;
            }

            if (!actualValuelessDefNames.Contains(defName))
            {
                if (actualValuelessDefNames.Count >= Math.Max(0, maxValuelessDefs))
                    return false;
                actualValuelessDefNames.Add(defName);
            }
            return true;
        }

        internal static int GenerateFallbackIntoShip(TradeShip ship, PlanetTile tile)
        {
            if (ship?.TraderKind?.stockGenerators == null)
                return 0;

            StockGenerator_LillyRootCategory generator = ship.TraderKind.stockGenerators
                .OfType<StockGenerator_LillyRootCategory>()
                .FirstOrDefault();
            if (generator == null)
                return 0;

            ThingOwner destination = ship.GetDirectlyHeldThings();
            if (destination == null)
                return 0;

            int addedStacks = 0;
            foreach (Thing thing in generator.GenerateThings(tile, ship.Faction))
            {
                if (thing == null || thing.Destroyed)
                    continue;

                thing.PostGeneratedForTrader(ship.TraderKind, tile, ship.Faction);
                if (destination.TryAdd(thing, true))
                    addedStacks++;
                else
                    thing.Destroy(DestroyMode.Vanish);
            }
            return addedStacks;
        }

        public override bool HandlesThingDef(ThingDef thingDef)
        {
            return thingDef != null
                && thingDef != ThingDefOf.Silver
                && categoryDef != null
                && categoryDef.DescendantThingDefs != null
                && categoryDef.DescendantThingDefs.Contains(thingDef)
                && thingDef.tradeability.TraderCanSell()
                && thingDef.techLevel <= maxTechLevelBuy;
        }
    }

    /// <summary>
    /// When Lilly_OrbitalTrader is spawned outside LillyTraderCaller while the
    /// prepared stock cache is already ready, suppress fallback generation during
    /// GenerateThings and transfer the prebuilt cache once without re-running
    /// PostGeneratedForTrader.
    /// </summary>
    [HarmonyPatch]
    internal static class TradeShip_GenerateThings_LillyFallback
    {
        private sealed class FallbackTransferState
        {
            public bool EnteredPreparedScope;
            public PlanetTile Tile;
        }

        private static bool Prepare()
        {
            if (TargetMethod() != null)
                return true;

            MyLog.Warning("Skipping TradeShip.GenerateThings Lilly fallback patch because the target method is unavailable.");
            return false;
        }

        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(TradeShip), nameof(TradeShip.GenerateThings), Type.EmptyTypes);
        }

        [HarmonyPrefix]
        private static void Prefix(TradeShip __instance, out FallbackTransferState __state)
        {
            __state = null;
            if (__instance == null
                || LillyTraderCaller.IsPreparedStockCallActive
                || __instance.TraderKind?.defName != LillyTraderCaller.TraderKindDefName)
                return;

            Map map = __instance.Map;
            if (map == null)
                return;

            LillyTraderStockCacheWorldComponent stockCache =
                Find.World?.GetComponent<LillyTraderStockCacheWorldComponent>();
            if (stockCache == null || !stockCache.IsReadyFor(map.Tile))
                return;

            __state = new FallbackTransferState
            {
                EnteredPreparedScope = true,
                Tile = map.Tile
            };
            LillyTraderCaller.EnterPreparedStockCall();
        }

        [HarmonyPostfix]
        private static void Postfix(TradeShip __instance, FallbackTransferState __state)
        {
            if (__state == null || !__state.EnteredPreparedScope)
                return;

            __state.EnteredPreparedScope = false;
            LillyTraderCaller.ExitPreparedStockCall();

            LillyTraderStockCacheWorldComponent stockCache =
                Find.World?.GetComponent<LillyTraderStockCacheWorldComponent>();
            if (stockCache != null
                && stockCache.TryTransferPreparedStock(__instance, __state.Tile, out string report))
            {
                TraderActionLog.WriteReport("외부 호출 전용 상인 재고 인계",
                    "Trader='" + (__instance.TraderName ?? "(null)") + "'"
                    + "; Faction=" + (__instance.Faction?.Name ?? "(none)")
                    + "; Tile=" + __state.Tile.tileId
                    + "; " + report);
                return;
            }

            int fallbackStacks = StockGenerator_LillyRootCategory.GenerateFallbackIntoShip(
                __instance, __state.Tile);
            TraderActionLog.WriteReport("외부 호출 전용 상인 재고 인계 실패 후 폴백",
                "Trader='" + (__instance.TraderName ?? "(null)") + "'"
                + "; Faction=" + (__instance.Faction?.Name ?? "(none)")
                + "; Tile=" + __state.Tile.tileId
                + "; FallbackStacks=" + fallbackStacks);
        }

        [HarmonyFinalizer]
        private static Exception Finalizer(FallbackTransferState __state, Exception __exception)
        {
            if (__state != null && __state.EnteredPreparedScope)
            {
                __state.EnteredPreparedScope = false;
                LillyTraderCaller.ExitPreparedStockCall();
            }
            return __exception;
        }
    }
}
