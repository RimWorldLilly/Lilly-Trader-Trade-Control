using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Lilly.TraderTradeControl
{
    internal static class TraderTradeControlSettingsLimit
    {
        internal static int Current
        {
            get
            {
                TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
                return settings == null ? 5 : System.Math.Max(0, settings.maxUnstackableItemsPerDef);
            }
        }
    }

    internal static class NonStackableStockLimitUtility
    {
        internal static ThingDef GetCountedDef(Thing thing)
        {
            if (thing == null)
                return null;

            MinifiedThing minified = thing as MinifiedThing;
            return (minified?.InnerThing ?? thing)?.def;
        }

        internal static bool IsLimitedThing(Thing thing, out ThingDef countedDef)
        {
            countedDef = GetCountedDef(thing);
            return countedDef != null && countedDef.stackLimit <= 1;
        }

        internal static List<Thing> SnapshotOwner(ThingOwner owner)
        {
            var result = new List<Thing>();
            IEnumerable enumerable = owner as IEnumerable;
            if (enumerable == null)
                return result;

            foreach (object entry in enumerable)
            {
                if (entry is Thing thing)
                    result.Add(thing);
            }
            return result;
        }

        internal static int ClampList(List<Thing> things, int limit)
        {
            if (things == null || things.Count == 0)
                return 0;

            limit = System.Math.Max(0, limit);
            var counts = new Dictionary<ThingDef, int>();
            var removedByDef = new Dictionary<ThingDef, int>();
            int removed = 0;

            for (int i = 0; i < things.Count;)
            {
                Thing thing = things[i];
                if (!IsLimitedThing(thing, out ThingDef def))
                {
                    i++;
                    continue;
                }

                counts.TryGetValue(def, out int count);
                if (count < limit)
                {
                    counts[def] = count + 1;
                    i++;
                    continue;
                }

                things.RemoveAt(i);
                if (!thing.Destroyed)
                    thing.Destroy(DestroyMode.Vanish);

                removed++;
                removedByDef.TryGetValue(def, out int removedCount);
                removedByDef[def] = removedCount + 1;
            }

            LogRemoved(removedByDef, removed, "generated stock list");
            return removed;
        }

        internal static int ClampOwner(
            ThingOwner owner,
            int limit,
            IEnumerable<Thing> candidates = null)
        {
            if (owner == null)
                return 0;

            List<Thing> snapshot = candidates == null
                ? SnapshotOwner(owner)
                : candidates.Where(thing => thing != null).Distinct().ToList();

            limit = System.Math.Max(0, limit);
            var counts = new Dictionary<ThingDef, int>();
            var removedByDef = new Dictionary<ThingDef, int>();
            int removed = 0;

            foreach (Thing thing in snapshot)
            {
                if (!IsLimitedThing(thing, out ThingDef def))
                    continue;

                counts.TryGetValue(def, out int count);
                if (count < limit)
                {
                    counts[def] = count + 1;
                    continue;
                }

                if (!owner.Remove(thing))
                    continue;

                if (!thing.Destroyed)
                    thing.Destroy(DestroyMode.Vanish);

                removed++;
                removedByDef.TryGetValue(def, out int removedCount);
                removedByDef[def] = removedCount + 1;
            }

            LogRemoved(removedByDef, removed, "trader inventory");
            return removed;
        }

        internal static ThingOwner GetSettlementStockOwner(object settlement)
        {
            if (settlement == null)
                return null;

            System.Reflection.FieldInfo trackerField =
                AccessTools.Field(settlement.GetType(), "trader");
            IThingHolder tracker = trackerField?.GetValue(settlement) as IThingHolder;
            return tracker?.GetDirectlyHeldThings();
        }

        internal static Dictionary<ThingDef, int> CountLimitedThings(IEnumerable<Thing> things)
        {
            var counts = new Dictionary<ThingDef, int>();
            if (things == null)
                return counts;

            foreach (Thing thing in things)
            {
                if (!IsLimitedThing(thing, out ThingDef def))
                    continue;

                counts.TryGetValue(def, out int count);
                if (count < int.MaxValue)
                    counts[def] = count + 1;
            }
            return counts;
        }

        private static void LogRemoved(
            Dictionary<ThingDef, int> removedByDef,
            int totalRemoved,
            string source)
        {
            if (totalRemoved <= 0)
                return;

            string details = string.Join(", ", removedByDef.Select(pair =>
                pair.Key.defName + " x" + pair.Value));
            MyLog.Debug("Applied non-stackable stock cap to " + source
                + "; removed " + totalRemoved + " entries. " + details);
        }
    }

    [HarmonyPatch]
    internal static class StockGenerator_RandomCountOf_ValueGuard
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(StockGenerator), "RandomCountOf", new[] { typeof(ThingDef) });
        }

        [HarmonyPrefix]
        private static bool Prefix(StockGenerator __instance, ThingDef def, ref int __result)
        {
            if (def == null || def.BaseMarketValue > 0f || __instance.totalPriceRange.max <= 0f)
                return true;

            IntRange effectiveRange = __instance.countRange;
            if (__instance.customCountRanges != null)
            {
                for (int i = 0; i < __instance.customCountRanges.Count; i++)
                {
                    ThingDefCountRangeClass custom = __instance.customCountRanges[i];
                    if (custom != null && custom.thingDef == def)
                    {
                        effectiveRange = custom.countRange;
                        break;
                    }
                }
            }

            if (effectiveRange.max > 0)
                return true;

            __result = 0;
            return false;
        }
    }

    [HarmonyPatch(typeof(StockGeneratorUtility), nameof(StockGeneratorUtility.TryMakeForStock),
        new[] { typeof(ThingDef), typeof(int), typeof(Faction) })]
    internal static class StockGeneratorUtility_TryMakeForStock_NonStackableLimit
    {
        [HarmonyPrefix]
        private static void Prefix(ThingDef thingDef, ref int count)
        {
            if (thingDef == null || thingDef.stackLimit > 1)
                return;

            count = System.Math.Min(System.Math.Max(0, count), TraderTradeControlSettingsLimit.Current);
        }
    }

    [HarmonyPatch]
    [HarmonyPriority(Priority.Last)]
    internal static class ThingSetMaker_TraderStock_NonStackableLimit
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(ThingSetMaker_TraderStock), "Generate",
                new[] { typeof(ThingSetMakerParams), typeof(List<Thing>) });
        }

        [HarmonyPostfix]
        private static void Postfix(List<Thing> outThings)
        {
            NonStackableStockLimitUtility.ClampList(
                outThings, TraderTradeControlSettingsLimit.Current);
        }
    }

    [HarmonyPatch(typeof(TradeShip), nameof(TradeShip.GenerateThings))]
    [HarmonyPriority(Priority.Last)]
    internal static class TradeShip_GenerateThings_NonStackableLimit
    {
        [HarmonyPostfix]
        private static void Postfix(TradeShip __instance)
        {
            NonStackableStockLimitUtility.ClampOwner(
                __instance?.GetDirectlyHeldThings(),
                TraderTradeControlSettingsLimit.Current,
                __instance?.Goods);
        }
    }

    [HarmonyPatch]
    [HarmonyPriority(Priority.Last)]
    internal static class SettlementBase_TraderTracker_RegenerateStock_NonStackableLimit
    {
        private static System.Type TrackerType =>
            AccessTools.TypeByName("RimWorld.Planet.SettlementBase_TraderTracker");

        private static bool Prepare()
        {
            return TrackerType != null &&
                   AccessTools.Method(TrackerType, "RegenerateStock") != null;
        }

        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(TrackerType, "RegenerateStock");
        }

        [HarmonyPostfix]
        private static void Postfix(object __instance)
        {
            if (__instance is IThingHolder holder)
            {
                NonStackableStockLimitUtility.ClampOwner(
                    holder.GetDirectlyHeldThings(),
                    TraderTradeControlSettingsLimit.Current);
            }
        }
    }

    [HarmonyPatch]
    [HarmonyPriority(Priority.Last)]
    internal static class TradeDeal_AddAllTradeables_NonStackableLimit
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(TradeDeal), "AddAllTradeables", System.Type.EmptyTypes);
        }

        [HarmonyPrefix]
        private static void Prefix()
        {
            ITrader trader = TradeSession.trader;
            if (trader is TradeShip ship)
            {
                NonStackableStockLimitUtility.ClampOwner(
                    ship.GetDirectlyHeldThings(),
                    TraderTradeControlSettingsLimit.Current,
                    ship.Goods);
            }
            else if (trader is Settlement settlement)
            {
                NonStackableStockLimitUtility.ClampOwner(
                    NonStackableStockLimitUtility.GetSettlementStockOwner(settlement),
                    TraderTradeControlSettingsLimit.Current);
            }
        }
    }
}
