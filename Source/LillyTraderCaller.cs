using System;
using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;

namespace Lilly.TraderTradeControl
{
    internal static class LillyTraderCaller
    {
        public const string TraderKindDefName = "Lilly_OrbitalTrader";
        private const string DefaultTraderName = "Lilly";

        public static bool TryCallFromSettings()
        {
            TraderActionLog.RecordButton("내 상인 호출");
            if (Current.ProgramState != ProgramState.Playing)
                return Fail("게임을 불러온 뒤 내 상인을 호출할 수 있습니다.");

            Map map = Find.CurrentMap != null && Find.CurrentMap.IsPlayerHome
                ? Find.CurrentMap
                : Find.AnyPlayerHomeMap;

            return TryCall(map);
        }

        public static bool TryCall(Map map)
        {
            if (map == null || !map.IsPlayerHome)
                return Fail("내 상인을 호출하려면 플레이어 정착지 맵이 필요합니다.");

            bool hasUsableCommsConsole = map.listerBuildings.allBuildingsColonist
                .OfType<Building_CommsConsole>()
                .Any(console => console.CanUseCommsNow);
            if (!hasUsableCommsConsole)
                return Fail("내 상인을 호출하려면 작동 중인 통신 단말기가 필요합니다.");

            if (!Building_OrbitalTradeBeacon.AllPowered(map).Any())
                return Fail("내 상인과 거래하려면 작동 중인 궤도 무역 비콘이 필요합니다.");

            TraderKindDef traderKind = DefDatabase<TraderKindDef>.GetNamedSilentFail(TraderKindDefName);
            if (traderKind == null)
                return Fail("모드 전용 상인 정의를 찾을 수 없습니다: " + TraderKindDefName);

            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            settings?.NormalizeNumericSettings();

            StockGenerator_SingleDef silverGenerator = traderKind.stockGenerators
                .OfType<StockGenerator_SingleDef>()
                .FirstOrDefault(generator => generator.HandlesThingDef(ThingDefOf.Silver));
            if (silverGenerator == null)
                return Fail("Lilly 상인 정의에 은화 StockGenerator_SingleDef가 없습니다.");

            silverGenerator.countRange = new IntRange(
                settings?.lillyTraderSilverMin ?? 2000,
                settings?.lillyTraderSilverMax ?? 4000);

            string traderName = settings?.ownTraderName?.Trim();
            if (string.IsNullOrEmpty(traderName))
                traderName = DefaultTraderName;

            TradeShip newShip = null;
            try
            {
                newShip = new TradeShip(traderKind)
                {
                    name = traderName,
                    WasAnnounced = false
                };

                // Match vanilla orbital-trader arrival ordering: register the ship before
                // generating stock so holder ownership and trader stock patches see it.
                map.passingShipManager.AddShip(newShip);
                newShip.GenerateThings();

                List<Thing> generatedGoods = newShip.Goods.Where(thing => thing != null).ToList();
                List<Thing> generatedSellGoods = generatedGoods
                    .Where(thing => thing.def != ThingDefOf.Silver)
                    .ToList();
                int generatedSilver = generatedGoods
                    .Where(thing => thing.def == ThingDefOf.Silver)
                    .Sum(thing => thing.stackCount);

                ThingCategoryDef rootCategory = ThingCategoryDefOf.Root;
                ThingCategoryDef legacyItemsCategory =
                    DefDatabase<ThingCategoryDef>.GetNamedSilentFail("Items");
                List<ThingDef> rootDescendants = rootCategory?.DescendantThingDefs?
                    .Where(def => def != null).Distinct().ToList() ?? new List<ThingDef>();
                List<ThingDef> oldItemsDescendants = legacyItemsCategory?.DescendantThingDefs?
                    .Where(def => def != null).Distinct().ToList() ?? new List<ThingDef>();
                int rootTraderSellCandidates = rootDescendants.Count(def =>
                    def != ThingDefOf.Silver && def.tradeability.TraderCanSell());
                int rootWithinTechLimitCandidates = rootDescendants.Count(def =>
                    def != ThingDefOf.Silver && def.tradeability.TraderCanSell()
                    && def.techLevel <= TechLevel.Archotech);
                int oldItemsTraderSellCandidates = oldItemsDescendants.Count(def =>
                    def != ThingDefOf.Silver && def.tradeability.TraderCanSell());
                int sellGoodsAllowedBySettings = generatedSellGoods.Count(thing =>
                    TradeFilterManager.CanTraderSell(newShip, thing.def));

                string generationReport = "TraderKindDef=" + traderKind.defName
                    + "; StockGenerators=" + (traderKind.stockGenerators?.Count ?? 0)
                    + "; StockCategory=Root"
                    + "; RootDescendantThingDefs=" + rootDescendants.Count
                    + "; RootTraderSellCandidates=" + rootTraderSellCandidates
                    + "; RootWithinTechLimitCandidates=" + rootWithinTechLimitCandidates
                    + "; PreviousItemsCategoryTraderSellCandidates=" + oldItemsTraderSellCandidates
                    + "; NonStackableLimit=" + TraderTradeControlSettingsLimit.Current
                    + "; TotalGoods=" + generatedGoods.Count
                    + "; SellGoods=" + generatedSellGoods.Count
                    + "; SellGoodsAllowedBySettings=" + sellGoodsAllowedBySettings
                    + "; SellGoodsBlockedBySettings=" + (generatedSellGoods.Count - sellGoodsAllowedBySettings)
                    + "; Silver=" + generatedSilver
                    + "; SellGoodsDefs=" + string.Join(", ", generatedSellGoods
                        .Select(thing => thing.def?.defName)
                        .Where(name => !string.IsNullOrEmpty(name))
                        .Distinct()
                        .Take(40));
                TraderActionLog.WriteReport("전용 상인 재고 생성 결과", generationReport);

                if (generatedSellGoods.Count == 0)
                {
                    newShip.Depart();
                    return Fail("Lilly 상인에게 은화 외 판매 품목이 생성되지 않았습니다. Root 카테고리의 거래 가능 품목 수와 Player.log를 확인하세요.");
                }

                TaggedString letterText = "TraderArrival".Translate(
                    newShip.name,
                    newShip.def.label,
                    "TraderArrivalNoFaction".Translate());
                IncidentParms letterParms = new IncidentParms
                {
                    target = map,
                    traderKind = traderKind
                };
                IncidentWorker.SendIncidentLetter(
                    traderKind.LabelCap,
                    letterText,
                    LetterDefOf.PositiveEvent,
                    letterParms,
                    LookTargets.Invalid,
                    null,
                    Array.Empty<NamedArgument>());
                newShip.WasAnnounced = true;

                string successMessage = "Called mod-owned trader '" + traderName + "' on map " + map.Parent.Label
                    + "; SellGoods=" + generatedSellGoods.Count
                    + "; Silver=" + generatedSilver;
                TraderActionLog.WriteReport("내 상인 호출", successMessage);
                MyLog.Success(successMessage);
                return true;
            }
            catch (Exception exception)
            {
                if (newShip?.passingShipManager != null && !newShip.Departed)
                    newShip.Depart();

                MyLog.Error("Failed to call the mod-owned trader.");
                MyLog.Error(exception);
                return Fail("Lilly 상인 호출 중 오류가 발생했습니다. 로그를 확인하세요.");
            }
        }

        private static bool Fail(string message)
        {
            TraderActionLog.WriteReport("내 상인 호출 실패", message);
            MyLog.Warning(message);
            if (Current.ProgramState == ProgramState.Playing)
                Messages.Message(message, MessageTypeDefOf.RejectInput, false);
            else if (Find.WindowStack != null)
                Find.WindowStack.Add(new Dialog_MessageBox(message));
            return false;
        }
    }

    internal static class LillyTraderDebugActions
    {
        [DebugAction("Lilly Trader", "Call mod-created Lilly trader",
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void CallModCreatedTrader()
        {
            LillyTraderCaller.TryCallFromSettings();
        }
    }
}