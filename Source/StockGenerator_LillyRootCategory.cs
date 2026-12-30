using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Lilly.TraderTradeControl
{
    /// <summary>
    /// Registers the merchandise ThingDefs accepted by the dedicated trader.
    /// Actual merchandise is prepared by LillyTraderStockCacheWorldComponent;
    /// this generator intentionally yields no stock to avoid click-time generation.
    /// </summary>
    public sealed class StockGenerator_LillyRootCategory : StockGenerator
    {
        public ThingCategoryDef categoryDef;

        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null)
        {
            yield break;
        }

        public override bool HandlesThingDef(ThingDef thingDef)
        {
            return thingDef != null
                && thingDef != ThingDefOf.Silver
                && categoryDef != null
                && categoryDef.DescendantThingDefs != null
                && categoryDef.DescendantThingDefs.Contains(thingDef)
                && thingDef.tradeability.TraderCanSell()
                && thingDef.techLevel <= maxTechLevelBuy;
        }
    }
}
