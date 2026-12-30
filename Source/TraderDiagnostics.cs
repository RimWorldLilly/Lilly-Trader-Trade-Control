using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using LudeonTK;
using Lilly;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Lilly.TraderTradeControl
{
    internal static class TraderDiagnostics
    {
        private sealed class TraderEntry
        {
            public ITrader Trader;
            public object Entity;
            public string FoundIn;
        }

        private static List<TraderEntry> CollectTraders()
        {
            var result = new List<TraderEntry>();
            var seen = new HashSet<object>();

            List<WorldObject> worldObjects = Find.World?.worldObjects?.AllWorldObjects?.ToList();
            if (worldObjects != null)
            {
                foreach (WorldObject worldObject in worldObjects)
                    if (worldObject is ITrader trader)
                        Add(result, seen, trader, worldObject, "WorldObjects");
            }

            List<Map> maps = Find.Maps?.ToList();
            if (maps != null)
            {
                foreach (Map map in maps)
                {
                    List<PassingShip> ships = map?.passingShipManager?.passingShips?.ToList();
                    if (ships != null)
                    {
                        foreach (PassingShip ship in ships)
                            if (ship is ITrader trader)
                                Add(result, seen, trader, ship, "PassingShips");
                    }

                    List<Thing> things = map?.listerThings?.AllThings?.ToList();
                    if (things != null)
                    {
                        foreach (Thing thing in things)
                            if (thing is ITrader trader)
                                Add(result, seen, trader, thing, "MapThings");
                    }
                }
            }

            if (TradeSession.trader != null)
                Add(result, seen, TradeSession.trader, TradeSession.trader, "CurrentTradeSession");

            return result;
        }

        private static void Add(
            List<TraderEntry> entries,
            HashSet<object> seen,
            ITrader trader,
            object entity,
            string foundIn)
        {
            if (trader == null)
                return;

            object key = entity ?? (object)trader;
            if (!seen.Add(key))
                return;

            entries.Add(new TraderEntry { Trader = trader, Entity = entity ?? (object)trader, FoundIn = foundIn });
        }

        internal static void InspectTraders()
        {
            TraderActionLog.RecordButton("상인 점검");
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            List<TraderEntry> entries = CollectTraders();
            var report = new StringBuilder();
            report.AppendLine("=== Lilly Trader Trade Control: Trader inspection ===");
            report.AppendLine("RemoveOtherTraders=" + (settings?.removeOtherTraders ?? false)
                + "; OwnTraderName=" + (settings?.ownTraderName ?? "(null)")
                + "; CurrentMap=" + (Find.CurrentMap?.Parent?.Label ?? "(none)")
                + "; FoundITrader=" + entries.Count);

            foreach (TraderGroup group in Enum.GetValues(typeof(TraderGroup)))
            {
                report.AppendLine("Group " + group + ": " +
                    entries.Count(entry => TraderTypeResolver.Resolve(entry.Trader) == group));
            }

            OtherTraderCleanupWorldComponent component =
                Find.World?.GetComponent<OtherTraderCleanupWorldComponent>();
            report.AppendLine("CleanupWorldComponent=" + (component != null)
                + "; PendingSpawnCandidates=" + (component?.PendingCandidateCount ?? 0));

            for (int i = 0; i < entries.Count; i++)
            {
                TraderEntry entry = entries[i];
                ITrader trader = entry.Trader;
                TraderGroup group = TraderTypeResolver.Resolve(trader);
                TraderKindDef kind = trader.TraderKind;
                string sourceMod = kind?.modContentPack?.Name ?? "(unknown/core)";
                string reason;

                if (settings == null || !settings.removeOtherTraders)
                    reason = "PRESERVED: Remove Other Traders is disabled";
                else if (group != TraderGroup.Other)
                    reason = "PRESERVED: runtime type is classified as " + group;
                else if (OtherTraderRemovalUtility.IsRemovalSupported(entry.Entity))
                    reason = "REMOVE TARGET: supported lifecycle";
                else
                    reason = "REMOVE TARGET BUT UNSUPPORTED: no generic lifecycle";

                report.AppendLine(
                    "#" + (i + 1)
                    + " name='" + (trader.TraderName ?? "(null)") + "'"
                    + "; group=" + group
                    + "; runtimeType=" + entry.Entity.GetType().FullName
                    + "; foundIn=" + entry.FoundIn
                    + "; TraderKindDef=" + (kind?.defName ?? "(null)")
                    + "; sourceMod=" + sourceMod
                    + "; result=" + reason);
            }

            TraderActionLog.WriteReport("상인 점검", report.ToString());
            Messages.Message("상인 점검 결과를 별도 버튼 로그 파일에 기록했습니다.", MessageTypeDefOf.NeutralEvent, false);
        }

        internal static void RunCleanupNow()
        {
            TraderActionLog.RecordButton("기타 상인 정리");
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            if (settings == null || !settings.removeOtherTraders)
            {
                TraderActionLog.WriteReport("기타 상인 정리", "SKIPPED: Remove Other Traders 옵션이 꺼져 있습니다.");
                MyLog.Warning("Manual other-trader cleanup skipped: option is disabled.");
                Messages.Message("기타 상인 제거 옵션이 꺼져 있습니다.", MessageTypeDefOf.RejectInput, false);
                return;
            }

            OtherTraderCleanupWorldComponent component =
                Find.World?.GetComponent<OtherTraderCleanupWorldComponent>();
            if (component == null)
            {
                TraderActionLog.WriteReport("기타 상인 정리", "FAILED: OtherTraderCleanupWorldComponent is missing from the current world.");
                MyLog.Error("OtherTraderCleanupWorldComponent is missing from the current world.");
                Messages.Message("상인 정리 구성 요소를 찾지 못했습니다. Player.log를 확인하세요.",
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            int removed = component.CleanupNow();
            TraderActionLog.WriteReport("기타 상인 정리", "Completed. Removed entities=" + removed);
            Messages.Message("기타 상인 정리 완료: " + removed + "개 제거. ButtonActions.log를 확인하세요.",
                MessageTypeDefOf.NeutralEvent, false);
            InspectTraders();
        }

        internal static void InspectNonStackableStock()
        {
            TraderActionLog.RecordButton("비스택 재고 점검");
            int limit = TraderTradeControlSettingsLimit.Current;
            List<TraderEntry> entries = CollectTraders();
            var report = new StringBuilder();
            int inspected = 0;
            int uninspectable = 0;
            int personalTradersSkipped = 0;
            int overLimitDefs = 0;

            report.AppendLine("=== Lilly Trader Trade Control: Non-stackable stock inspection ===");
            report.AppendLine("PerThingDefLimit=" + limit);

            foreach (TraderEntry entry in entries)
            {
                if (entry.Entity is Pawn || entry.Entity is Caravan)
                {
                    personalTradersSkipped++;
                    continue;
                }

                List<Thing> goods = GetGoods(entry);
                if (goods == null)
                {
                    uninspectable++;
                    continue;
                }

                inspected++;
                Dictionary<ThingDef, int> counts =
                    NonStackableStockLimitUtility.CountLimitedThings(goods);
                foreach (KeyValuePair<ThingDef, int> pair in counts.OrderByDescending(value => value.Value))
                {
                    if (pair.Value <= limit)
                        continue;

                    overLimitDefs++;
                    report.AppendLine(
                        "OVER LIMIT: trader='" + (entry.Trader.TraderName ?? "(null)") + "'"
                        + "; runtimeType=" + entry.Entity.GetType().FullName
                        + "; ThingDef=" + pair.Key.defName
                        + "; sourceMod=" + (pair.Key.modContentPack?.Name ?? "(unknown)")
                        + "; count=" + pair.Value
                        + "; limit=" + limit);
                }
            }

            report.AppendLine("InspectedTraders=" + inspected
                + "; PersonalPawnOrCaravanSkipped=" + personalTradersSkipped
                + "; UninspectableTraders=" + uninspectable
                + "; OverLimitThingDefs=" + overLimitDefs);
            if (overLimitDefs == 0)
                report.AppendLine("No over-limit non-stackable goods found in inspectable trader inventories.");

            TraderActionLog.WriteReport("비스택 재고 점검", report.ToString());
            Messages.Message("비스택 재고 점검 결과를 별도 버튼 로그 파일에 기록했습니다.", MessageTypeDefOf.NeutralEvent, false);
        }

        internal static void EnforceNonStackableStockLimits()
        {
            TraderActionLog.RecordButton("재고 상한 적용");
            int limit = TraderTradeControlSettingsLimit.Current;
            List<TraderEntry> entries = CollectTraders();
            int inspected = 0;
            int notMutable = 0;
            int personalTradersSkipped = 0;
            int removed = 0;

            foreach (TraderEntry entry in entries)
            {
                if (entry.Entity is Pawn || entry.Entity is Caravan)
                {
                    personalTradersSkipped++;
                    continue;
                }

                ThingOwner owner = GetStockOwner(entry.Entity);
                if (owner == null)
                {
                    notMutable++;
                    continue;
                }

                inspected++;
                IEnumerable<Thing> goods = entry.Entity is TradeShip ship ? ship.Goods : null;
                removed += NonStackableStockLimitUtility.ClampOwner(owner, limit, goods);
            }

            TraderActionLog.WriteReport("재고 상한 적용",
                "Completed. Limit=" + limit + "; Inspected=" + inspected + "; Removed=" + removed
                + "; PersonalPawnOrCaravanSkipped=" + personalTradersSkipped
                + "; NotMutable=" + notMutable);
            Messages.Message("재고 상한 적용 완료: " + removed + "개 제거. ButtonActions.log를 확인하세요.",
                MessageTypeDefOf.NeutralEvent, false);
            InspectNonStackableStock();
        }

        internal static void InspectCurrentTradeSession()
        {
            TraderActionLog.RecordButton("현재 거래창 점검");
            var report = new StringBuilder();
            report.AppendLine("=== Lilly Trader Trade Control: Current trade session ===");

            ITrader trader = TradeSession.trader;
            if (trader == null)
            {
                report.AppendLine("TradeSession.trader=(null). Open a trade window first.");
                TraderActionLog.WriteReport("현재 거래창 점검", report.ToString());
                Messages.Message("활성 거래 세션이 없습니다. 상인 거래창을 연 뒤 점검하세요.",
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            TraderGroup group = TraderTypeResolver.Resolve(trader);
            TraderKindDef kind = trader.TraderKind;
            report.AppendLine("RuntimeType=" + trader.GetType().FullName
                + "; TraderKindDef=" + (kind?.defName ?? "(null)")
                + "; Group=" + group
                + "; SourceMod=" + (kind?.modContentPack?.Name ?? "(unknown/core)")
                + "; RemoveOtherTraders=" + (settings?.removeOtherTraders ?? false)
                + "; ShouldManage=" + TradeFilterManager.ShouldManage(trader));

            try
            {
                List<Thing> traderGoods = trader.Goods?.Where(thing => thing != null).ToList()
                    ?? new List<Thing>();
                List<Thing> playerGoods = trader.ColonyThingsWillingToBuy(TradeSession.playerNegotiator)
                    ?.Where(thing => thing != null).ToList() ?? new List<Thing>();

                int acceptedTraderGoods = traderGoods.Count(thing =>
                    TradeFilterManager.CanTraderSell(trader, thing.def));
                int acceptedPlayerGoods = playerGoods.Count(thing =>
                    TradeFilterManager.CanTraderBuy(trader, thing.def));

                report.AppendLine("TraderGoods=" + traderGoods.Count
                    + "; TraderGoodsAllowed=" + acceptedTraderGoods
                    + "; PlayerOffers=" + playerGoods.Count
                    + "; PlayerOffersAllowed=" + acceptedPlayerGoods);

                if (traderGoods.Count > 0 && acceptedTraderGoods == 0)
                    report.AppendLine("DIAGNOSIS: all trader goods are rejected by the Trader Sells rule.");
                if (playerGoods.Count > 0 && acceptedPlayerGoods == 0)
                    report.AppendLine("DIAGNOSIS: all player offers are rejected by the Trader Buys rule.");
                if (traderGoods.Count == 0)
                    report.AppendLine("DIAGNOSIS: ITrader.Goods is empty before the trade window is populated.");
                if (playerGoods.Count == 0)
                    report.AppendLine("DIAGNOSIS: ITrader.ColonyThingsWillingToBuy returns no player offers.");
            }
            catch (Exception exception)
            {
                report.AppendLine("TradeSessionInspectionFailed=" + exception);
            }

            TraderActionLog.WriteReport("현재 거래창 점검", report.ToString());
            Messages.Message("현재 거래 세션 점검 결과를 별도 버튼 로그 파일에 기록했습니다.",
                MessageTypeDefOf.NeutralEvent, false);
        }

        [DebugAction("Lilly Trader", "Inspect current trade session", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugInspectTradeSession() => InspectCurrentTradeSession();

        private static List<Thing> GetGoods(TraderEntry entry)
        {
            if (entry.Entity is Pawn || entry.Entity is Caravan)
                return null;

            if (entry.Entity is TradeShip ship)
                return ship.Goods?.ToList() ?? new List<Thing>();

            ThingOwner owner = GetStockOwner(entry.Entity);
            if (owner != null)
                return NonStackableStockLimitUtility.SnapshotOwner(owner);

            if (ReferenceEquals(entry.Trader, TradeSession.trader))
            {
                try
                {
                    return entry.Trader.Goods?.ToList() ?? new List<Thing>();
                }
                catch (Exception exception)
                {
                    MyLog.Warning("Could not inspect current trader Goods: " + exception.GetType().Name);
                }
            }

            return null;
        }

        private static ThingOwner GetStockOwner(object entity)
        {
            if (entity is TradeShip ship)
                return ship.GetDirectlyHeldThings();

            if (entity is Settlement settlement)
                return NonStackableStockLimitUtility.GetSettlementStockOwner(settlement);

            // Pawn/Caravan holders contain personal inventory or caravan contents, not a single trader stock list.
            if (entity is Pawn || entity is Caravan)
                return null;

            if (entity is IThingHolder holder)
                return holder.GetDirectlyHeldThings();

            return null;
        }

        [DebugAction("Lilly Trader", "Inspect trader entities", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugInspectTraders() => InspectTraders();

        [DebugAction("Lilly Trader", "Run other trader cleanup now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugCleanupTraders() => RunCleanupNow();

        [DebugAction("Lilly Trader", "Inspect non-stackable trader stock", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugInspectStock() => InspectNonStackableStock();

        [DebugAction("Lilly Trader", "Enforce non-stackable stock limits now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugEnforceStockLimits() => EnforceNonStackableStockLimits();
    }
}
