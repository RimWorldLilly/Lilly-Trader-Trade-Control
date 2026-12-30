using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Lilly.TraderTradeControl
{
    /// <summary>
    /// Generates broad Root-category stock without depending on the vanilla
    /// StockGenerator_Category implementation, which can be altered by other mods.
    /// The vanilla TraderStock ThingSetMaker still performs PostGeneratedForTrader.
    /// </summary>
    public sealed class StockGenerator_LillyRootCategory : StockGenerator
    {
        public ThingCategoryDef categoryDef;
        public IntRange thingDefCountRange = new IntRange(15, 24);

        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null)
        {
            List<ThingDef> allCategoryDefs = categoryDef?.DescendantThingDefs?
                .Where(def => def != null)
                .Distinct()
                .ToList() ?? new List<ThingDef>();

            List<ThingDef> candidates = allCategoryDefs
                .Where(def => def != ThingDefOf.Silver
                    && def.tradeability.TraderCanSell()
                    && def.techLevel <= maxTechLevelGenerate)
                .ToList();

            int eligibleDefCount = candidates.Count;
            int requestedDefCount = Math.Max(0, thingDefCountRange.RandomInRange);
            int targetDefCount = Math.Min(requestedDefCount, eligibleDefCount);
            int selectedDefCount = 0;
            int generatedDefCount = 0;
            int generatedThingCount = 0;
            int generatedUnitCount = 0;
            var generatedNames = new List<string>();
            var skippedReasons = new List<string>();

            while (generatedDefCount < targetDefCount && candidates.Count > 0)
            {
                int index = Rand.Range(0, candidates.Count);
                ThingDef chosenDef = candidates[index];
                candidates.RemoveAt(index);
                selectedDefCount++;

                int requestedCount = RandomCountOf(chosenDef);
                if (requestedCount <= 0)
                {
                    AddLimited(skippedReasons, chosenDef.defName + ": requested count was " + requestedCount);
                    continue;
                }

                int generatedForDef = 0;
                foreach (Thing thing in StockGeneratorUtility.TryMakeForStock(chosenDef, requestedCount, faction))
                {
                    if (thing == null)
                        continue;

                    generatedForDef++;
                    generatedThingCount++;
                    generatedUnitCount += Math.Max(0, thing.stackCount);
                    AddLimited(generatedNames, chosenDef.defName + " x" + thing.stackCount);
                    yield return thing;
                }

                if (generatedForDef > 0)
                    generatedDefCount++;
                else
                    AddLimited(skippedReasons, chosenDef.defName + ": TryMakeForStock returned no Thing");
            }

            var report = new StringBuilder();
            report.AppendLine("Generator=StockGenerator_LillyRootCategory");
            report.AppendLine("Category=" + (categoryDef?.defName ?? "(null)"));
            report.AppendLine("AllCategoryDefs=" + allCategoryDefs.Count);
            report.AppendLine("TraderCanSellAndTechEligibleDefs=" + eligibleDefCount);
            report.AppendLine("RequestedDefCount=" + requestedDefCount);
            report.AppendLine("SelectedDefCount=" + selectedDefCount);
            report.AppendLine("GeneratedDefCount=" + generatedDefCount);
            report.AppendLine("GeneratedThingStacks=" + generatedThingCount);
            report.AppendLine("GeneratedUnits=" + generatedUnitCount);
            report.AppendLine("Generated=" + (generatedNames.Count == 0
                ? "(none)"
                : string.Join(", ", generatedNames)));
            if (skippedReasons.Count > 0)
                report.AppendLine("Skipped=" + string.Join("; ", skippedReasons));

            TraderActionLog.WriteReport("전용 Root 재고 생성기", report.ToString());
            if (generatedThingCount == 0)
                MyLog.Warning("Lilly Root stock generator produced no sellable goods. " + report.ToString().Replace("\n", " | "));
        }

        public override bool HandlesThingDef(ThingDef thingDef)
        {
            return thingDef != null
                && thingDef != ThingDefOf.Silver
                && categoryDef != null
                && categoryDef.DescendantThingDefs != null
                && categoryDef.DescendantThingDefs.Contains(thingDef)
                && thingDef.tradeability != Tradeability.None
                && thingDef.techLevel <= maxTechLevelBuy;
        }

        private static void AddLimited(List<string> list, string value)
        {
            if (list != null && list.Count < 24 && !string.IsNullOrEmpty(value))
                list.Add(value);
        }
    }
}
