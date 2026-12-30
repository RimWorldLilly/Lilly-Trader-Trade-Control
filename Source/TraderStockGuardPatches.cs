using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Lilly.TraderTradeControl
{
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

            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            int limit = settings == null ? 5 : System.Math.Max(0, settings.maxUnstackableItemsPerDef);
            count = System.Math.Min(System.Math.Max(0, count), limit);
        }
    }

    [HarmonyPatch]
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
            if (outThings == null || outThings.Count == 0)
                return;

            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            int limit = settings == null ? 5 : System.Math.Max(0, settings.maxUnstackableItemsPerDef);
            var countsByDef = new Dictionary<ThingDef, int>();
            int removed = 0;

            for (int i = outThings.Count - 1; i >= 0; i--)
            {
                Thing thing = outThings[i];
                if (thing == null || thing.def == null || thing.def.stackLimit > 1)
                    continue;

                int count = countsByDef.TryGetValue(thing.def, out int previous) ? previous + 1 : 1;
                countsByDef[thing.def] = count;
                if (count <= limit)
                    continue;

                outThings.RemoveAt(i);
                thing.Destroy(DestroyMode.Vanish);
                removed++;
            }

            if (removed > 0)
                MyLog.Debug("Removed " + removed + " excess non-stackable trader stock entries.");
        }
    }
}
