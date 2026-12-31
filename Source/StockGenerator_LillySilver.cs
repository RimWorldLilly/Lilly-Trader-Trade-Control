using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Lilly.TraderTradeControl
{
    /// <summary>
    /// Generates configured Silver directly without mutating a shared vanilla
    /// StockGenerator_SingleDef count range.
    /// </summary>
    public sealed class StockGenerator_LillySilver : StockGenerator
    {
        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null)
        {
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            settings?.NormalizeNumericSettings();

            int minimum = settings?.lillyTraderSilverMin ?? 2000;
            int maximum = settings?.lillyTraderSilverMax ?? 4000;
            if (maximum < minimum)
                maximum = minimum;

            int selectedUnits = new IntRange(minimum, maximum).RandomInRange;
            int remainingUnits = selectedUnits;
            int maxStackSize = System.Math.Max(1, ThingDefOf.Silver.stackLimit);
            int generatedStacks = 0;
            long generatedUnits = 0L;

            while (remainingUnits > 0)
            {
                Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
                int stackCount = System.Math.Min(remainingUnits, maxStackSize);
                silver.stackCount = stackCount;
                remainingUnits -= stackCount;
                generatedStacks++;
                generatedUnits += stackCount;
                yield return silver;
            }

            TraderActionLog.WriteReport(
                "Lilly 은화 재고 생성",
                "ConfiguredRange=" + minimum + "~" + maximum
                    + "; SelectedUnits=" + selectedUnits
                    + "; GeneratedStacks=" + generatedStacks
                    + "; GeneratedUnits=" + generatedUnits);
        }

        public override bool HandlesThingDef(ThingDef thingDef)
        {
            return thingDef == ThingDefOf.Silver;
        }
    }
}
