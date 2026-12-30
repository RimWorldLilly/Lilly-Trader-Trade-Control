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
            if (trader is Pawn)
                return TraderGroup.Visitor;

            // Preserve name-based Own classification before normal runtime grouping.
            // IsOwnTrader guards NullReferenceException from incomplete trader data.
            if (settings != null && settings.IsOwnTrader(trader))
                return TraderGroup.Own;

            // Settlement.TraderKind delegates to Settlement_TraderTracker. During
            // save loading that tracker can exist before its TraderKind is initialized.
            // Classify settlements before accessing TraderKind to avoid that getter.
            if (trader is Settlement)
                return TraderGroup.Settlement;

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