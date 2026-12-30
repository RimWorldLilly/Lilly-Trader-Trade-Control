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

            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            // Pawn.TraderName can dereference incomplete faction/trader data in some
            // third-party or stale pawn traders. Pawn traders are visitors, not our
            // mod-owned orbital trader, so classify them without reading TraderName.
            if (trader is Pawn) return TraderGroup.Visitor;

            if (trader.TraderKind?.defName == LillyTraderCaller.TraderKindDefName ||
                (settings != null && settings.IsOwnTrader(trader)))
                return TraderGroup.Own;

            if (trader is TradeShip) return TraderGroup.Orbital;
            if (trader is Caravan) return TraderGroup.Caravan;
            if (trader is Settlement) return TraderGroup.Settlement;
            return TraderGroup.Other;
        }
    }
}