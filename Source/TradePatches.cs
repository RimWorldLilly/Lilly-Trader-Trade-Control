using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Lilly.TraderTradeControl
{
    [HarmonyPatch]
    internal static class TraderKindDef_WillTrade_TradeControlPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(TraderKindDef), nameof(TraderKindDef.WillTrade), new[] { typeof(ThingDef) });
        }

        [HarmonyPostfix]
        private static void Postfix(TraderKindDef __instance, ThingDef td, ref bool __result)
        {
            ITrader trader = TradeSession.trader;
            if (trader == null || trader.TraderKind != __instance)
                return;
            if (!TradeFilterManager.CanTraderSell(trader, td))
                __result = false;
        }
    }

    [HarmonyPatch]
    internal static class TradeDeal_AddToTradeables_TradeControlPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(TradeDeal), "AddToTradeables",
                new[] { typeof(Thing), typeof(Transactor) });
        }

        [HarmonyPrefix]
        private static bool Prefix(Thing t, Transactor trans)
        {
            ITrader trader = TradeSession.trader;
            if (trader == null) return true;
            if (trans == Transactor.Trader)
            {
                if (t != null && t.def == ThingDefOf.Silver)
                    return true;
                return TradeFilterManager.CanTraderSell(trader, t?.def);
            }
            return true;
        }
    }

    // TraderWillTrade is the row-level gate controlling whether a trader accepts
    // the ThingDef from the colony. It is distinct from PlayerSellableNow.
    [HarmonyPatch]
    internal static class Tradeable_TraderWillTrade_AllItemsPurchasablePatch
    {
        private static bool Prepare()
        {
            if (TargetMethod() != null)
                return true;

            MyLog.Warning("Skipping TraderWillTrade patch because the property getter is unavailable in this RimWorld version.");
            return false;
        }

        private static MethodBase TargetMethod()
        {
            return AccessTools.PropertyGetter(typeof(Tradeable), "TraderWillTrade");
        }

        [HarmonyPostfix]
        private static void Postfix(ref bool __result)
        {
            if (TradeFilterManager.ShouldForceAllItemsPurchasable(TradeSession.trader))
                __result = true;
        }
    }

    [HarmonyPatch]
    internal static class TradeUtility_PlayerSellableNow_AllItemsPurchasablePatch
    {
        private static bool Prepare()
        {
            if (TargetMethod() != null)
                return true;

            MyLog.Warning("Skipping PlayerSellableNow patch because the expected Thing overload is unavailable in this RimWorld version.");
            return false;
        }

        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(TradeUtility), "PlayerSellableNow", new[] { typeof(Thing) });
        }

        [HarmonyPostfix]
        private static void Postfix(Thing __0, ref bool __result)
        {
            ITrader trader = TradeSession.trader;
            if (!TradeFilterManager.ShouldForceAllItemsPurchasable(trader) || __0 == null)
                return;

            Thing thing = __0 is MinifiedThing minified && minified.InnerThing != null
                ? minified.InnerThing
                : __0;

            // Preserve vanilla freshness and corpse-worn apparel restrictions.
            if (thing.IsNotFresh() || (thing is Apparel apparel && apparel.WornByCorpse))
            {
                __result = false;
                return;
            }

            __result = TradeFilterManager.IsAllItemsCategory(thing.def);
        }
    }

    [HarmonyPatch(typeof(TradeUtility), nameof(TradeUtility.EverPlayerSellable), new[] { typeof(ThingDef) })]
    internal static class TradeUtility_EverPlayerSellable_TradeControlPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ThingDef def, ref bool __result)
        {
            ITrader trader = TradeSession.trader;
            if (trader == null) return;

            if (TradeFilterManager.ShouldOverrideTraderBuy(trader))
                __result = TradeFilterManager.CanTraderBuy(trader, def);
        }
    }
}