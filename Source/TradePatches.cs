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
            if (TradeFilterManager.IsOtherTraderRemoved(trader)) return false;

            if (trans == Transactor.Trader)
            {
                if (t != null && t.def == ThingDefOf.Silver)
                    return true;
                return TradeFilterManager.CanTraderSell(trader, t?.def);
            }
            return true;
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

            if (TradeFilterManager.IsOtherTraderRemoved(trader))
            {
                __result = false;
                return;
            }

            if (TradeFilterManager.ShouldOverrideTraderBuy(trader))
                __result = TradeFilterManager.CanTraderBuy(trader, def);
        }
    }
}
