using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Lilly.TraderTradeControl
{
    public enum TraderGroup
    {
        Own,
        Visitor,
        Caravan,
        Orbital,
        Settlement,
        Other
    }

    public static class TraderTypeResolver
    {
        public static TraderGroup Resolve(ITrader trader)
        {
            if (trader == null)
                return TraderGroup.Other;

            // Pawn and Settlement are protected runtime types. Resolve them before
            // touching TraderName or TraderKind, which may access trackers that have
            // not finished initializing during save loading.
            if (trader is Pawn)
                return TraderGroup.Visitor;

            if (trader is Settlement)
                return TraderGroup.Settlement;

            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;

            // Preserve name-based Own classification for the remaining trader types.
            // IsOwnTrader guards NullReferenceException from incomplete trader data.
            if (settings != null && settings.IsOwnTrader(trader))
                return TraderGroup.Own;

            if (trader is Caravan)
                return TraderGroup.Caravan;

            // The dedicated Lilly TraderKindDef belongs to this mod's TradeShip.
            // Read TraderKind only for this known runtime type.
            if (trader is TradeShip)
            {
                if (trader.TraderKind?.defName == LillyTraderCaller.TraderKindDefName)
                    return TraderGroup.Own;

                return TraderGroup.Orbital;
            }

            return TraderGroup.Other;
        }
    }
}