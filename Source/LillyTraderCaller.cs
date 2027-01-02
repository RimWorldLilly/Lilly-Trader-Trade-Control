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
        private static int preparedStockCallDepth;

        internal static bool IsPreparedStockCallActive => preparedStockCallDepth > 0;

        internal static void EnterPreparedStockCall()
        {
            preparedStockCallDepth++;
        }

        internal static void ExitPreparedStockCall()
        {
            if (preparedStockCallDepth > 0)
                preparedStockCallDepth--;
        }

        public static bool TryCallFromSettings()
        {
            TraderActionLog.RecordButton("내 상인 호출");
            if (Current.ProgramState != ProgramState.Playing)
                return Fail("게임을 불러온 뒤 내 상인을 호출할 수 있습니다.", true);

            Map map = Find.CurrentMap != null && Find.CurrentMap.IsPlayerHome
                ? Find.CurrentMap
                : Find.AnyPlayerHomeMap;

            return TryCall(map, true, true);
        }

        public static bool TryCall(Map map)
        {
            return TryCall(map, true, true);
        }

        internal static bool TryCallAutomatic(Map map)
        {
            bool logActivity = TraderTradeControlMod.CurrentSettings?.logAutomaticTraderVisits ?? true;
            return TryCall(map, true, logActivity);
        }

        internal static bool TryCallPreparedStock(Map map, bool logActivity = true)
        {
            return TryCall(map, false, logActivity);
        }

        private static bool TryCall(Map map, bool queueIfStockIsPreparing, bool logActivity)
        {
            if (map == null || !map.IsPlayerHome)
                return Fail("내 상인을 호출하려면 플레이어 정착지 맵이 필요합니다."), logActivity);

            bool hasUsableCommsConsole = map.listerBuildings.allBuildingsColonist
                .OfType<Building_CommsConsole>()
                .Any(console => console.CanUseCommsNow);
            if (!hasUsableCommsConsole)
                return Fail("내 상인을 호출하려면 작동 중인 통신 단말기가 필요합니다."), logActivity);

            if (!Building_OrbitalTradeBeacon.AllPowered(map).Any())
                return Fail("내 상인과 거래하려면 작동 중인 궤도 무역 비콘이 필요합니다."), logActivity);

            TraderKindDef traderKind = DefDatabase<TraderKindDef>.GetNamedSilentFail(TraderKindDefName);
            if (traderKind == null)
                return Fail("모드 전용 상인 정의를 찾을 수 없습니다: " + TraderKindDefName), logActivity);

            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            settings?.NormalizeNumericSettings();

            StockGenerator_LillySilver silverGenerator = traderKind.stockGenerators
                .OfType<StockGenerator_LillySilver>()
                .FirstOrDefault(generator => generator.HandlesThingDef(ThingDefOf.Silver));
            if (silverGenerator == null)
                return Fail("Lilly 상인 정의에 전용 은화 StockGenerator가 없습니다."), logActivity);

            LillyTraderStockCacheWorldComponent stockCache =
                Find.World?.GetComponent<LillyTraderStockCacheWorldComponent>();
            if (stockCache == null)
                return Fail("전용 상인 재고 준비 시스템을 찾지 못했습니다."), logActivity);

            if (!stockCache.IsReadyFor(map.Tile))
            {
                if (!queueIfStockIsPreparing)
                    return Fail("자동 호출 시점에 상품 재고 캐시가 준비되지 않았습니다. " + stockCache.StatusText), logActivity);

                stockCache.QueueSummonWhenReady(map.Tile, logActivity);
                string queuedMessage =
                    "상품 재고를 준비하고 있습니다. 준비가 끝나면 Lilly 상인을 자동으로 호출합니다.";
                Messages.Message(queuedMessage, MessageTypeDefOf.NeutralEvent, false);
                if (logActivity)
                    TraderActionLog.WriteReport("내 상인 호출 대기", queuedMessage
                        + "; Status=" + stockCache.StatusText);
                return true;
            }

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
                EnterPreparedStockCall();
                try
                {
                    newShip.GenerateThings();
                }
                finally
                {
                    ExitPreparedStockCall();
                }

                int stayDurationDays = settings?.traderStayDurationDays
                    ?? TraderTradeControlSettings.DefaultTraderStayDurationDays;
                newShip.ticksUntilDeparture = stayDurationDays * GenDate.TicksPerDay;

                if (!stockCache.TryTransferPreparedStock(newShip, map.Tile, out string stockCacheReport))
                {
                    newShip.Depart();
                    return Fail("준비된 상품 재고를 상인에게 전달하지 못했습니다. " + stockCache.StatusText), logActivity);
                }

                List<Thing> generatedGoods = newShip.Goods.Where(thing => thing != null).ToList();
                List<Thing> generatedSellGoods = generatedGoods
                    .Where(thing => thing.def != ThingDefOf.Silver)
                    .ToList();
                long generatedSilver = generatedGoods
                    .Where(thing => thing.def == ThingDefOf.Silver)
                    .Sum(thing => (long)thing.stackCount);

                int sellGoodsAllowedBySettings = generatedSellGoods.Count(thing =>
                    TradeFilterManager.CanTraderSell(newShip, thing.def));

                string generationReport = "TraderKindDef=" + traderKind.defName
                    + "; StockGenerators=" + (traderKind.stockGenerators?.Count ?? 0)
                    + "; StockSource=PreparedStockCache"
                    + "; NonStackableLimit=" + TraderTradeControlSettingsLimit.Current
                    + "; TotalGoods=" + generatedGoods.Count
                    + "; SellGoods=" + generatedSellGoods.Count
                    + "; SellGoodsAllowedBySettings=" + sellGoodsAllowedBySettings
                    + "; SellGoodsBlockedBySettings=" + (generatedSellGoods.Count - sellGoodsAllowedBySettings)
                    + "; StayDurationDays=" + stayDurationDays
                    + "; TicksUntilDeparture=" + newShip.ticksUntilDeparture
                    + "; Silver=" + generatedSilver
                    + "; SilverConfiguredRange=" + (settings?.lillyTraderSilverMin ?? 2000)
                    + "~" + (settings?.lillyTraderSilverMax ?? 4000)
                    + "; SilverStacks=" + generatedGoods.Count(thing => thing.def == ThingDefOf.Silver)
                    + "; " + stockCacheReport
                    + "; SellGoodsDefs=" + string.Join(", ", generatedSellGoods
                        .Select(thing => thing.def?.defName)
                        .Where(name => !string.IsNullOrEmpty(name))
                        .Distinct()
                        .Take(40));
                if (logActivity)
                    TraderActionLog.WriteReport("전용 상인 재고 생성 결과", generationReport);

                if (generatedSellGoods.Count == 0)
                {
                    newShip.Depart();
                    return Fail("Lilly 상인에게 은화 외 판매 품목이 생성되지 않았습니다. Root 카테고리의 거래 가능 품목 수와 Player.log를 확인하세요."), logActivity);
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
                    + "; StayDurationDays=" + stayDurationDays
                    + "; Silver=" + generatedSilver
                    + "; SilverRange=" + (settings?.lillyTraderSilverMin ?? 2000)
                    + "~" + (settings?.lillyTraderSilverMax ?? 4000);
                if (logActivity)
                {
                    TraderActionLog.WriteReport("내 상인 호출", successMessage);
                    MyLog.Success(successMessage);
                }
                return true;
            }
            catch (Exception exception)
            {
                if (newShip?.passingShipManager != null && !newShip.Departed)
                    newShip.Depart();

                MyLog.Error("Failed to call the mod-owned trader.");
                MyLog.Error(exception);
                return Fail("Lilly 상인 호출 중 오류가 발생했습니다. 로그를 확인하세요."), logActivity);
            }
        }

        private static bool Fail(string message, bool logActivity)
        {
            if (logActivity)
            {
                TraderActionLog.WriteReport("내 상인 호출 실패", message);
                MyLog.Warning(message);
            }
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