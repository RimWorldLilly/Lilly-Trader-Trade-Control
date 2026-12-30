using System.Collections;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Lilly.TraderTradeControl
{
    internal static class TraderAssetOverflow
    {
        internal static int Saturate(long value)
        {
            if (value < 0L || value > int.MaxValue)
                return int.MaxValue;
            return (int)value;
        }

        internal static long SumStacks(System.Collections.Generic.IList<Thing> things)
        {
            if (things == null) return 0L;
            long total = 0L;
            for (int i = 0; i < things.Count; i++)
            {
                Thing thing = things[i];
                if (thing != null)
                    total += thing.stackCount;
            }
            return total;
        }

        internal static long SumThingOwner(ThingOwner owner, ThingDef def = null, ThingDef stuff = null)
        {
            if (owner == null) return 0L;
            long total = 0L;
            IEnumerable enumerable = owner as IEnumerable;
            if (enumerable == null) return 0L;

            foreach (object entry in enumerable)
            {
                Thing thing = entry as Thing;
                if (thing == null) continue;
                if (def != null && thing.def != def) continue;
                if (def != null && thing.Stuff != stuff) continue;
                total += thing.stackCount;
            }
            return total;
        }
    }

    [HarmonyPatch(typeof(Tradeable), nameof(Tradeable.CountHeldBy), new[] { typeof(Transactor) })]
    internal static class Tradeable_CountHeldBy_TraderOverflow
    {
        [HarmonyPrefix]
        private static bool Prefix(Tradeable __instance, Transactor trans, ref int __result)
        {
            if (trans != Transactor.Trader) return true;
            __result = TraderAssetOverflow.Saturate(TraderAssetOverflow.SumStacks(__instance.thingsTrader));
            return false;
        }
    }

    [HarmonyPatch(typeof(Tradeable), nameof(Tradeable.CountPostDealFor), new[] { typeof(Transactor) })]
    internal static class Tradeable_CountPostDealFor_TraderOverflow
    {
        [HarmonyPrefix]
        private static bool Prefix(Tradeable __instance, Transactor trans, ref int __result)
        {
            if (trans != Transactor.Trader) return true;
            long postDeal = TraderAssetOverflow.SumStacks(__instance.thingsTrader) +
                            __instance.CountToTransferToDestination;
            __result = TraderAssetOverflow.Saturate(postDeal);
            return false;
        }
    }

    [HarmonyPatch(typeof(TradeShip), nameof(TradeShip.CountHeldOf), new[] { typeof(ThingDef), typeof(ThingDef) })]
    internal static class TradeShip_CountHeldOf_TraderOverflow
    {
        [HarmonyPrefix]
        private static bool Prefix(TradeShip __instance, ThingDef thingDef, ThingDef stuffDef, ref int __result)
        {
            __result = TraderAssetOverflow.Saturate(
                TraderAssetOverflow.SumThingOwner(__instance.GetDirectlyHeldThings(), thingDef, stuffDef));
            return false;
        }
    }

    [HarmonyPatch(typeof(TradeShip), nameof(TradeShip.ChangeCountHeldOf),
        new[] { typeof(ThingDef), typeof(ThingDef), typeof(int) })]
    internal static class TradeShip_ChangeCountHeldOf_TraderOverflow
    {
        [HarmonyPostfix]
        private static void Postfix(TradeShip __instance, ThingDef __0, ThingDef __1)
        {
            ThingOwner owner = __instance?.GetDirectlyHeldThings();
            if (owner == null) return;

            IEnumerable enumerable = owner as IEnumerable;
            if (enumerable == null) return;

            foreach (object entry in enumerable)
            {
                Thing thing = entry as Thing;
                if (thing != null && thing.def == __0 && thing.Stuff == __1 && thing.stackCount < 0)
                {
                    thing.stackCount = int.MaxValue;
                    return;
                }
            }
        }
    }

    [HarmonyPatch(typeof(ThingOwner), "get_TotalStackCount")]
    internal static class ThingOwner_TotalStackCount_TradeShipOverflow
    {
        [HarmonyPrefix]
        private static bool Prefix(ThingOwner __instance, ref int __result)
        {
            if (!(__instance?.Owner is TradeShip)) return true;
            __result = TraderAssetOverflow.Saturate(TraderAssetOverflow.SumThingOwner(__instance));
            return false;
        }
    }

    [HarmonyPatch(typeof(ThingOwner), nameof(ThingOwner.TotalStackCountOfDef), new[] { typeof(ThingDef) })]
    internal static class ThingOwner_TotalStackCountOfDef_TradeShipOverflow
    {
        [HarmonyPrefix]
        private static bool Prefix(ThingOwner __instance, ThingDef def, ref int __result)
        {
            if (!(__instance?.Owner is TradeShip)) return true;
            __result = TraderAssetOverflow.Saturate(TraderAssetOverflow.SumThingOwner(__instance, def));
            return false;
        }
    }
}
