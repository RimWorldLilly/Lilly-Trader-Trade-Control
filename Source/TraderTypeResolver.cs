using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Lilly.TraderTradeControl
{
    public enum TraderGroup
    {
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
            if (trader is TradeShip) return TraderGroup.Orbital;
            if (trader is Caravan) return TraderGroup.Caravan;
            if (trader is Settlement) return TraderGroup.Settlement;
            if (trader is Pawn) return TraderGroup.Visitor;
            return TraderGroup.Other;
        }
    }
}
