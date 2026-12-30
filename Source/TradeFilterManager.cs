using RimWorld;
using Verse;

namespace Lilly.TraderTradeControl
{
    public static class TradeFilterManager
    {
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
            if (trader == null) return false;
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            if (settings == null) return false;

            if (settings.allowAllItemsPurchasable)
                return true;

            return ShouldManage(trader) && settings.HasTraderBuyOverrides;
        }

        public static bool ShouldForceAllItemsPurchasable(ITrader trader)
        {
            return trader != null &&
                   TraderTradeControlMod.CurrentSettings?.allowAllItemsPurchasable == true;
        }

        public static bool CanTraderBuy(ITrader trader, ThingDef def)
        {
            if (trader == null || def == null) return false;

            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            if (settings == null) return true;

            if (settings.allowAllItemsPurchasable)
                return IsAllItemsCategory(def);

            if (!ShouldManage(trader))
                return true;

            if (!settings.HasTraderBuyOverrides)
                return true;

            return IsPlayerSellableCategory(def) && settings.IsTraderBuyAllowed(def);
        }

        public static bool IsAllItemsCategory(ThingDef def)
        {
            if (def == null)
                return false;

            if (def.category == ThingCategory.Item || def.category == ThingCategory.Pawn)
                return true;

            return def.category == ThingCategory.Building && def.Minifiable;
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