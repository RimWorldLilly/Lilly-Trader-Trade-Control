using RimWorld;
using Verse;

namespace Lilly.TraderTradeControl
{
    public static class TradeFilterManager
    {
        // Entity cleanup controls whether an Other trader is physically removed.
        // It must not suppress a trade window for unsupported third-party wrappers.
        public static bool IsOtherTraderRemoved(ITrader trader)
        {
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            return trader != null && settings != null && settings.removeOtherTraders &&
                   TraderTypeResolver.Resolve(trader) == TraderGroup.Other;
        }

        public static bool ShouldManage(ITrader trader)
        {
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            return trader != null && settings != null &&
                   settings.IsTraderGroupEnabled(TraderTypeResolver.Resolve(trader));
        }

        public static bool CanTraderSell(ITrader trader, ThingDef def)
        {
            if (trader == null || !ShouldManage(trader)) return true;
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            return settings == null || settings.IsTraderSellAllowed(def);
        }

        public static bool ShouldOverrideTraderBuy(ITrader trader)
        {
            if (trader == null || !ShouldManage(trader)) return false;
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            return settings != null &&
                   (settings.allowAllItemsPurchasable || settings.HasTraderBuyOverrides);
        }

        public static bool CanTraderBuy(ITrader trader, ThingDef def)
        {
            if (trader == null || def == null) return false;
            if (!ShouldManage(trader)) return true;

            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            if (settings == null) return true;
            if (!settings.allowAllItemsPurchasable && !settings.HasTraderBuyOverrides)
                return true;

            return IsPlayerSellableCategory(def) && settings.IsTraderBuyAllowed(def);
        }

        public static bool IsPlayerSellableCategory(ThingDef def)
        {
            if (def == null || def.GetStatValueAbstract(StatDefOf.MarketValue, null) <= 0f)
                return false;
            if (def.category != ThingCategory.Item &&
                def.category != ThingCategory.Pawn &&
                def.category != ThingCategory.Building)
                return false;
            return def.category != ThingCategory.Building || def.Minifiable;
        }
    }
}