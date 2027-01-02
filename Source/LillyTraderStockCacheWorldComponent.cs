using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Lilly.TraderTradeControl
{
    /// <summary>
    /// Prepares merchandise progressively before the dedicated trader is summoned.
    /// A worker thread sees only copied primitive data. Verse objects are generated
    /// and post-processed in bounded batches on the game thread.
    /// </summary>
    public sealed class LillyTraderStockCacheWorldComponent : WorldComponent, IThingHolder
    {
        internal static int MaxGeneratedThingStacks =>
            System.Math.Max(1, TraderTradeControlMod.CurrentSettings?.maxGeneratedStockStacks
                ?? TraderTradeControlSettings.DefaultMaxGeneratedStockStacks);
        private static int nextRandomSeed;

        private ThingOwner<Thing> cachedGoods;
        private bool cacheReady;
        private int cachedTileId = -1;
        private int requestedTileId = -1;
        private string cachedSettingsSignature;
        private string observedSettingsSignature;
        private int nextSignatureCheckTick = -1;

        private IEnumerator<ThingDef> candidateEnumerator;
        private readonly List<CandidateSnapshot> candidateSnapshots = new List<CandidateSnapshot>();
        private readonly HashSet<string> candidateDefNames = new HashSet<string>(StringComparer.Ordinal);
        private HashSet<string> deniedSellDefNames;
        private SettingsSnapshot scanSettings;
        private string scanSettingsSignature;
        private int scanTileId = -1;
        private int scannedDefCount;
        private int eligibleValuedDefCount;
        private int eligibleValuelessDefCount;

        private Task<StockPlan> planningTask;
        private bool discardPlanningTask;
        private List<StockPlanEntry> planEntries;
        private int planIndex;
        private HashSet<string> actualValuelessDefNames;
        private double targetMarketValue;
        private double generatedMarketValue;
        private int generatedDefCount;
        private int generatedStackCount;
        private int plannedDefCount;
        private int skippedPlanEntryCount;
        private string cheapestCandidateSummary = "Not scanned.";
        private int retryAtTick;
        private string statusText = "상품 재고 준비 대기 중";
        private string lastTransferReport = "No stock has been transferred.";
        private bool summonWhenReady;
        private int queuedSummonTileId = -1;
        private int nextAutomaticVisitTick = -1;
        private bool automaticVisitScheduleInitialized;
        private string lastAutomaticVisitBlockReason;
        private bool queuedSummonLogActivity = true;

        internal sealed class CandidateSnapshot
        {
            public string DefName;
            public float BaseMarketValue;
            public int StackLimit;
        }

        internal sealed class SettingsSnapshot
        {
            public int MinimumValue;
            public int MaximumValue;
            public int MaxNonStackablePerDef;
            public int MaxValuelessDefs;
            public int MaxGeneratedThingStacks;
            public int MinValuedDefCount;
            public int MaxValuedDefCount;
            public int CandidateDefsPerTick;
            public int GenerationDefsPerTick;
            public int RetryDelayTicks;
            public int MarketValueOvershootPercent;
            public int MinValuelessStackableCountPerDef;
            public int MaxValuelessStackableCountPerDef;
            public int MaxValuelessNonStackableCountPerDef;
            public int PriceWeightExponentPercent;
            public int PriceWeightMaxMarketValue;
            public int CountVariationPercent;
        }

        internal sealed class StockPlan
        {
            public int TargetValue;
            public int EligibleValuedDefs;
            public int EligibleValuelessDefs;
            public List<StockPlanEntry> Entries = new List<StockPlanEntry>();
        }

        internal sealed class StockPlanEntry
        {
            public string DefName;
            public int Count;
            public float EstimatedUnitValue;
            public bool CandidateWasValueless;
        }

        public LillyTraderStockCacheWorldComponent(World world) : base(world)
        {
            cachedGoods = new ThingOwner<Thing>(this);
        }

        public IThingHolder ParentHolder => world;

        public ThingOwner GetDirectlyHeldThings()
        {
            EnsureOwner();
            return cachedGoods;
        }

        public void GetChildHolders(List<IThingHolder> outChildren)
        {
            EnsureOwner();
            if (outChildren == null)
                return;

            foreach (Thing thing in cachedGoods)
                if (thing is IThingHolder holder)
                    outChildren.Add(holder);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref cachedGoods, "cachedGoods", this);
            Scribe_Values.Look(ref cacheReady, "cacheReady", false);
            Scribe_Values.Look(ref cachedTileId, "cachedTileId", -1);
            Scribe_Values.Look(ref cachedSettingsSignature, "cachedSettingsSignature");
            Scribe_Values.Look(ref targetMarketValue, "targetMarketValue", 0d);
            Scribe_Values.Look(ref generatedMarketValue, "generatedMarketValue", 0d);
            Scribe_Values.Look(ref generatedDefCount, "generatedDefCount", 0);
            Scribe_Values.Look(ref generatedStackCount, "generatedStackCount", 0);
            Scribe_Values.Look(ref nextAutomaticVisitTick, "nextAutomaticVisitTick", -1);
            Scribe_Values.Look(ref automaticVisitScheduleInitialized, "automaticVisitScheduleInitialized", false);
            EnsureOwner();

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                ResetTransientWork();
                observedSettingsSignature = null;
                nextSignatureCheckTick = -1;
                if (!cacheReady)
                    cachedGoods.ClearAndDestroyContents(DestroyMode.Vanish);
                else if (cachedGoods.Count == 0)
                    cacheReady = false;
            }
        }

        public override void FinalizeInit(bool fromLoad)
        {
            base.FinalizeInit(fromLoad);
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            if (settings == null || !settings.enableAutomaticTraderVisits)
            {
                nextAutomaticVisitTick = -1;
                automaticVisitScheduleInitialized = false;
                lastAutomaticVisitBlockReason = null;
            }
            else if (!automaticVisitScheduleInitialized || nextAutomaticVisitTick < 0)
            {
                int currentTick = Find.TickManager?.TicksGame ?? 0;
                nextAutomaticVisitTick = currentTick;
                automaticVisitScheduleInitialized = true;
                ReportAutomaticVisitEvent(settings, "첫 자동 방문 즉시 예약",
                    "NextVisitTick=" + nextAutomaticVisitTick + "; FirstVisitDelay=0");
            }
        }

        public override void WorldComponentTick()
        {
            base.WorldComponentTick();
            if (Current.ProgramState != ProgramState.Playing)
                return;

            EnsureOwner();
            CheckSettingsSignature();
            ProcessAutomaticTraderVisit();

            if (requestedTileId < 0 && !cacheReady)
            {
                Map homeMap = GetDefaultPlayerHomeMap();
                if (homeMap != null)
                    requestedTileId = homeMap.Tile.tileId;
            }

            if (planningTask != null)
            {
                PollPlanningTask();
                if (planningTask != null)
                    return;
            }

            if (cacheReady)
            {
                ProcessQueuedSummon();
                return;
            }

            if (requestedTileId < 0)
                return;

            int ticks = Find.TickManager?.TicksGame ?? 0;
            if (ticks < retryAtTick)
                return;

            if (candidateEnumerator == null && planEntries == null)
                StartCandidateScan();

            if (candidateEnumerator != null)
                ScanCandidateBatch();
            else if (planEntries != null)
                GenerateOneDefBatch();

            // A summon requested during stock preparation is fulfilled immediately
            // after the cache becomes ready. No Thing generation is performed here.
            ProcessQueuedSummon();
        }

        public bool IsReadyFor(PlanetTile tile)
        {
            EnsureOwner();
            CheckSettingsSignature(force: true);
            return cacheReady
                && cachedGoods.Count > 0
                && cachedTileId == tile.tileId
                && string.Equals(cachedSettingsSignature, BuildCurrentSettingsSignature(),
                    StringComparison.Ordinal);
        }

        /// <summary>
        /// Starts or redirects preparation without generating Things or waiting.
        /// Safe to call from a button handler.
        /// </summary>
        public void RequestPreparationFor(PlanetTile tile)
        {
            EnsureOwner();
            CheckSettingsSignature(force: true);
            if (IsReadyFor(tile))
                return;

            if (requestedTileId != tile.tileId || (cacheReady && cachedTileId != tile.tileId))
            {
                requestedTileId = tile.tileId;
                InvalidateCache("상인 재고 준비 대상 변경");
            }

            requestedTileId = tile.tileId;
            retryAtTick = 0;
            if (candidateEnumerator == null && planningTask == null && planEntries == null)
                statusText = "상품 재고 준비 대기 중";
        }

        public void QueueSummonWhenReady(PlanetTile tile, bool logActivity = true)
        {
            requestedTileId = tile.tileId;
            queuedSummonTileId = tile.tileId;
            queuedSummonLogActivity = logActivity;
            summonWhenReady = true;
            RequestPreparationFor(tile);

            statusText = "상품 재고 준비 중입니다. 완료되면 상인을 자동 호출합니다.";
            if (logActivity)
                TraderActionLog.WriteReport("내 상인 호출 대기",
                    "Queued=true; Tile=" + tile.tileId
                    + "; Status=" + StatusText);
        }

        private void ProcessQueuedSummon()
        {
            if (!summonWhenReady || !cacheReady || cachedGoods.Count == 0)
                return;

            int tileId = queuedSummonTileId;
            Map map = Find.Maps?.FirstOrDefault(candidate =>
                candidate != null && candidate.Tile.tileId == tileId);
            if (map == null)
            {
                statusText = "상품 재고 준비 완료. 호출 대상 정착지 맵을 다시 불러오면 자동 호출합니다.";
                return;
            }

            if (!map.IsPlayerHome)
            {
                summonWhenReady = false;
                queuedSummonTileId = -1;
                if (queuedSummonLogActivity)
                    TraderActionLog.WriteReport("내 상인 자동 호출 취소",
                        "Queued map is no longer a player-home map. Tile=" + tileId);
                queuedSummonLogActivity = true;
                return;
            }

            if (!IsReadyFor(map.Tile))
                return;

            // Clear before calling so errors cannot trigger duplicate ships every tick.
            bool logActivity = queuedSummonLogActivity;
            summonWhenReady = false;
            queuedSummonTileId = -1;
            queuedSummonLogActivity = true;
            if (logActivity)
                TraderActionLog.WriteReport("내 상인 자동 호출 시작",
                    "Tile=" + tileId + "; PreparedStacks=" + cachedGoods.Count
                    + "; ActualMarketValue=" + generatedMarketValue.ToString("F0", CultureInfo.InvariantCulture));

            LillyTraderCaller.TryCallPreparedStock(map, logActivity);
        }

        public void RequestRefreshForCurrentMap()
        {
            Map map = GetDefaultPlayerHomeMap();
            if (map == null)
            {
                statusText = "재고를 준비할 플레이어 정착지가 없습니다.";
                return;
            }

            requestedTileId = map.Tile.tileId;
            InvalidateCache("사용자 재고 재생성 요청");
            retryAtTick = 0;
        }

        public void NotifySettingsChanged()
        {
            CheckSettingsSignature(force: true);
        }

        public void NotifyAutomaticVisitSettingsChanged(bool startImmediately = false)
        {
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            if (settings == null)
                return;

            if (!settings.enableAutomaticTraderVisits)
            {
                bool wasEnabled = automaticVisitScheduleInitialized || nextAutomaticVisitTick >= 0;
                nextAutomaticVisitTick = -1;
                automaticVisitScheduleInitialized = false;
                lastAutomaticVisitBlockReason = null;
                if (wasEnabled)
                    ReportAutomaticVisitEvent(settings, "자동 방문 비활성화", "AutomaticVisits=false");
                return;
            }

            settings.NormalizeNumericSettings();
            int currentTick = Find.TickManager?.TicksGame ?? 0;
            lastAutomaticVisitBlockReason = null;
            if (startImmediately || !automaticVisitScheduleInitialized)
            {
                nextAutomaticVisitTick = currentTick;
                automaticVisitScheduleInitialized = true;
                ReportAutomaticVisitEvent(settings, "자동 방문 활성화",
                    "FirstVisit=Immediate; NextVisitTick=" + nextAutomaticVisitTick
                    + "; IntervalDays=" + settings.traderVisitIntervalDays);
                return;
            }

            ScheduleNextAutomaticVisit(currentTick, settings);
            ReportAutomaticVisitEvent(settings, "자동 방문 간격 변경",
                "IntervalDays=" + settings.traderVisitIntervalDays
                + "; NextVisitTick=" + nextAutomaticVisitTick);
        }

        public void NotifyAutomaticVisitLoggingChanged()
        {
            lastAutomaticVisitBlockReason = null;
        }

        private void ScheduleNextAutomaticVisit(int currentTick, TraderTradeControlSettings settings)
        {
            int intervalTicks = settings.traderVisitIntervalDays * GenDate.TicksPerDay;
            nextAutomaticVisitTick = currentTick + intervalTicks;
            automaticVisitScheduleInitialized = true;
        }

        private void ReportAutomaticVisitEvent(
            TraderTradeControlSettings settings,
            string eventName,
            string details)
        {
            if (settings == null || !settings.logAutomaticTraderVisits)
                return;

            TraderActionLog.WriteReport("Lilly 자동 방문",
                eventName + "; " + details
                + "; CurrentTick=" + (Find.TickManager?.TicksGame ?? -1));
        }

        private void ReportAutomaticVisitBlocked(
            TraderTradeControlSettings settings,
            string reason,
            string details)
        {
            if (settings == null || !settings.logAutomaticTraderVisits)
            {
                lastAutomaticVisitBlockReason = null;
                return;
            }

            if (string.Equals(lastAutomaticVisitBlockReason, reason, StringComparison.Ordinal))
                return;

            lastAutomaticVisitBlockReason = reason;
            ReportAutomaticVisitEvent(settings, "자동 방문 보류: " + reason, details);
        }

        private void ProcessAutomaticTraderVisit()
        {
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            if (settings == null || !settings.enableAutomaticTraderVisits)
            {
                nextAutomaticVisitTick = -1;
                automaticVisitScheduleInitialized = false;
                lastAutomaticVisitBlockReason = null;
                return;
            }

            settings.NormalizeNumericSettings();
            int currentTick = Find.TickManager?.TicksGame ?? -1;
            if (currentTick < 0)
                return;

            // Migrate worlds saved by versions that scheduled the first visit one
            // full interval after activation. The new first visit is due immediately, without the legacy 15-day delay.
            if (!automaticVisitScheduleInitialized || nextAutomaticVisitTick < 0)
            {
                nextAutomaticVisitTick = currentTick;
                automaticVisitScheduleInitialized = true;
                ReportAutomaticVisitEvent(settings, "첫 자동 방문 즉시 예약",
                    "NextVisitTick=" + nextAutomaticVisitTick + "; FirstVisitDelay=0");
            }

            if (currentTick < nextAutomaticVisitTick)
                return;

            if (summonWhenReady)
            {
                ScheduleNextAutomaticVisit(currentTick, settings);
                ReportAutomaticVisitEvent(settings, "기존 호출 요청 대기 중",
                    "AutomaticVisitSkipped=true; NextVisitTick=" + nextAutomaticVisitTick);
                return;
            }

            Map map = GetDefaultPlayerHomeMap();
            if (map == null)
            {
                ReportAutomaticVisitBlocked(settings, "플레이어 정착지 맵 없음",
                    "No player-home map is currently available.");
                return;
            }

            if (map.passingShipManager == null)
            {
                ReportAutomaticVisitBlocked(settings, "통과 선박 관리자 없음",
                    "Tile=" + map.Tile.tileId + "; PassingShipManager=null");
                return;
            }

            bool hasActiveLillyShip = map.passingShipManager.passingShips
                .OfType<TradeShip>()
                .Any(ship => ship != null && !ship.Departed
                    && ship.TraderKind?.defName == LillyTraderCaller.TraderKindDefName);
            if (hasActiveLillyShip)
            {
                ScheduleNextAutomaticVisit(currentTick, settings);
                lastAutomaticVisitBlockReason = null;
                ReportAutomaticVisitEvent(settings, "기존 Lilly 상인 방문 중",
                    "DuplicateVisitSkipped=true; IntervalDays=" + settings.traderVisitIntervalDays
                    + "; NextVisitTick=" + nextAutomaticVisitTick);
                return;
            }

            bool hasUsableCommsConsole = map.listerBuildings.allBuildingsColonist
                .OfType<Building_CommsConsole>()
                .Any(console => console.CanUseCommsNow);
            bool hasPoweredOrbitalBeacon = Building_OrbitalTradeBeacon.AllPowered(map).Any();
            if (!hasUsableCommsConsole || !hasPoweredOrbitalBeacon)
            {
                string reason = (!hasUsableCommsConsole && !hasPoweredOrbitalBeacon)
                    ? "통신 단말기와 궤도 무역 비콘 없음"
                    : (!hasUsableCommsConsole ? "작동 중인 통신 단말기 없음" : "작동 중인 궤도 무역 비콘 없음");
                ReportAutomaticVisitBlocked(settings, reason,
                    "Tile=" + map.Tile.tileId
                    + "; HasUsableCommsConsole=" + hasUsableCommsConsole
                    + "; HasPoweredOrbitalBeacon=" + hasPoweredOrbitalBeacon
                    + "; Visit remains due and will retry when requirements are met.");
                return;
            }

            lastAutomaticVisitBlockReason = null;
            ScheduleNextAutomaticVisit(currentTick, settings);
            ReportAutomaticVisitEvent(settings, "자동 방문 호출 시도",
                "Tile=" + map.Tile.tileId
                + "; IntervalDays=" + settings.traderVisitIntervalDays
                + "; StayDurationDays=" + settings.traderStayDurationDays
                + "; NextVisitTick=" + nextAutomaticVisitTick);

            bool called = LillyTraderCaller.TryCallAutomatic(map);
            ReportAutomaticVisitEvent(settings, "자동 방문 호출 결과",
                "Result=" + (called ? "AcceptedOrQueued" : "Failed")
                + "; Tile=" + map.Tile.tileId
                + "; NextVisitTick=" + nextAutomaticVisitTick);
        }

        public bool TryTransferPreparedStock(TradeShip ship, PlanetTile tile, out string report)
        {
            report = null;
            if (ship == null || !IsReadyFor(tile))
            {
                report = "Prepared stock is not ready for tile " + tile.tileId + ". " + StatusText;
                return false;
            }

            int stacksBefore = cachedGoods.Count;
            double valueBefore = generatedMarketValue;
            double targetBefore = targetMarketValue;
            ThingOwner destination = ship.GetDirectlyHeldThings();

            // This transfers already-created Things only. No scan, plan, or generation.
            cachedGoods.TryTransferAllToContainer(destination, true);
            if (cachedGoods.Count != 0)
            {
                report = "Stock transfer incomplete. Remaining cached stacks=" + cachedGoods.Count
                    + "; cache discarded for safe regeneration.";
                InvalidateCache("재고 인계 부분 실패");
                requestedTileId = tile.tileId;
                retryAtTick = 0;
                return false;
            }

            report = "PreparedStockStacks=" + stacksBefore
                + "; TargetMarketValue=" + targetBefore.ToString("F0", CultureInfo.InvariantCulture)
                + "; ActualMarketValue=" + valueBefore.ToString("F0", CultureInfo.InvariantCulture)
                + "; GeneratedDefs=" + generatedDefCount
                + "; GeneratedStacks=" + generatedStackCount
                + "; ValuelessDefs=" + (actualValuelessDefNames?.Count ?? 0);
            lastTransferReport = report;

            cacheReady = false;
            cachedTileId = -1;
            cachedSettingsSignature = null;
            requestedTileId = tile.tileId;
            statusText = "상품 재고 인계 완료. 다음 재고를 준비합니다.";
            ResetTransientWork();
            return true;
        }

        public string StatusText
        {
            get
            {
                if (cacheReady)
                    return "상품 재고 준비 완료: " + cachedGoods.Count
                        + "스택, 실제 가치 " + generatedMarketValue.ToString("N0")
                        + " / 목표 " + targetMarketValue.ToString("N0");
                return statusText ?? "상품 재고 준비 대기 중";
            }
        }

        public string LastTransferReport => lastTransferReport ?? string.Empty;

        private void EnsureOwner()
        {
            if (cachedGoods == null)
                cachedGoods = new ThingOwner<Thing>(this);
        }

        private static Map GetDefaultPlayerHomeMap()
        {
            Map current = Find.CurrentMap;
            if (current != null && current.IsPlayerHome)
                return current;
            return Find.AnyPlayerHomeMap;
        }

        private void CheckSettingsSignature(bool force = false)
        {
            int ticks = Find.TickManager?.TicksGame ?? 0;
            if (!force && nextSignatureCheckTick >= 0 && ticks < nextSignatureCheckTick)
                return;
            nextSignatureCheckTick = ticks + 120;

            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            if (settings == null)
                return;

            string current = BuildSettingsSignature(settings);
            if (string.Equals(current, observedSettingsSignature, StringComparison.Ordinal))
                return;

            observedSettingsSignature = current;
            if (!string.Equals(current, cachedSettingsSignature, StringComparison.Ordinal))
                InvalidateCache("재고 관련 설정 변경");
        }

        private static string BuildCurrentSettingsSignature()
        {
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            return settings == null ? string.Empty : BuildSettingsSignature(settings);
        }

        private static string BuildSettingsSignature(TraderTradeControlSettings settings)
        {
            settings.NormalizeNumericSettings();
            string denied = string.Join(",", (settings.deniedTraderSellDefs ?? new List<string>())
                .Where(name => !string.IsNullOrEmpty(name))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal));
            return settings.lillyTraderStockValueMin + "|"
                + settings.lillyTraderStockValueMax + "|"
                + settings.maxUnstackableItemsPerDef + "|"
                + settings.maxValuelessStockDefs + "|"
                + settings.maxGeneratedStockStacks + "|"
                + settings.minValuedStockDefs + "|"
                + settings.maxValuedStockDefs + "|"
                + settings.stockCandidateDefsPerTick + "|"
                + settings.stockGenerationDefsPerTick + "|"
                + settings.stockRetryDelayTicks + "|"
                + settings.stockMarketValueOvershootPercent + "|"
                + settings.minValuelessStackableCountPerDef + "|"
                + settings.maxValuelessStackableCountPerDef + "|"
                + settings.maxValuelessNonStackableCountPerDef + "|"
                + settings.stockPriceWeightExponentPercent + "|"
                + settings.stockPriceWeightMaxMarketValue + "|"
                + settings.stockCountVariationPercent + "|"
                + denied;
        }

        private void InvalidateCache(string reason)
        {
            EnsureOwner();
            cacheReady = false;
            cachedTileId = -1;
            cachedSettingsSignature = null;
            cachedGoods.ClearAndDestroyContents(DestroyMode.Vanish);
            if (planningTask != null)
                discardPlanningTask = true;
            else
                ResetTransientWork();
            statusText = "상품 재고 갱신 대기 중: " + reason;
        }

        private void ResetTransientWork()
        {
            candidateEnumerator?.Dispose();
            candidateEnumerator = null;
            candidateSnapshots.Clear();
            candidateDefNames.Clear();
            deniedSellDefNames = null;
            scanSettings = null;
            scanSettingsSignature = null;
            scanTileId = -1;
            scannedDefCount = 0;
            eligibleValuedDefCount = 0;
            eligibleValuelessDefCount = 0;
            planEntries = null;
            planIndex = 0;
            actualValuelessDefNames = null;
            if (planningTask == null)
                discardPlanningTask = false;
        }

        private void StartCandidateScan()
        {
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            if (settings == null)
            {
                statusText = "모드 설정을 불러오지 못했습니다.";
                return;
            }

            settings.NormalizeNumericSettings();
            if (requestedTileId < 0)
            {
                Map map = GetDefaultPlayerHomeMap();
                if (map == null)
                {
                    statusText = "상품 재고를 준비할 플레이어 정착지가 없습니다.";
                    return;
                }
                requestedTileId = map.Tile.tileId;
            }

            deniedSellDefNames = new HashSet<string>(
                settings.deniedTraderSellDefs ?? new List<string>(), StringComparer.Ordinal);
            scanSettings = new SettingsSnapshot
            {
                MinimumValue = settings.lillyTraderStockValueMin,
                MaximumValue = settings.lillyTraderStockValueMax,
                MaxNonStackablePerDef = settings.maxUnstackableItemsPerDef,
                MaxValuelessDefs = settings.maxValuelessStockDefs,
                MaxGeneratedThingStacks = settings.maxGeneratedStockStacks,
                MinValuedDefCount = settings.minValuedStockDefs,
                MaxValuedDefCount = settings.maxValuedStockDefs,
                CandidateDefsPerTick = settings.stockCandidateDefsPerTick,
                GenerationDefsPerTick = settings.stockGenerationDefsPerTick,
                RetryDelayTicks = settings.stockRetryDelayTicks,
                MarketValueOvershootPercent = settings.stockMarketValueOvershootPercent,
                MinValuelessStackableCountPerDef = settings.minValuelessStackableCountPerDef,
                MaxValuelessStackableCountPerDef = settings.maxValuelessStackableCountPerDef,
                MaxValuelessNonStackableCountPerDef = settings.maxValuelessNonStackableCountPerDef,
                PriceWeightExponentPercent = settings.stockPriceWeightExponentPercent,
                PriceWeightMaxMarketValue = settings.stockPriceWeightMaxMarketValue,
                CountVariationPercent = settings.stockCountVariationPercent
            };
            scanSettingsSignature = BuildSettingsSignature(settings);
            scanTileId = requestedTileId;
            candidateSnapshots.Clear();
            candidateDefNames.Clear();
            scannedDefCount = 0;
            eligibleValuedDefCount = 0;
            eligibleValuelessDefCount = 0;
            plannedDefCount = 0;
            skippedPlanEntryCount = 0;
            cheapestCandidateSummary = "No valued candidates.";
            candidateEnumerator = ThingCategoryDefOf.Root.DescendantThingDefs.GetEnumerator();
            statusText = "판매 가능 상품 후보 조사 중...";
        }

        private void ScanCandidateBatch()
        {
            TraderTradeControlSettings settings = TraderTradeControlMod.CurrentSettings;
            if (settings == null)
                return;

            try
            {
                int processed = 0;
                bool finished = false;
                int defsPerTick = scanSettings?.CandidateDefsPerTick
                    ?? TraderTradeControlSettings.DefaultStockCandidateDefsPerTick;
                while (processed < defsPerTick)
                {
                    if (!candidateEnumerator.MoveNext())
                    {
                        finished = true;
                        break;
                    }
                    AddCandidateSnapshot(candidateEnumerator.Current);
                    processed++;
                }

                if (finished)
                    StartBackgroundPlanning();
                else
                    statusText = "판매 가능 상품 후보 조사 중... " + candidateSnapshots.Count;
            }
            catch (Exception exception)
            {
                MyLog.Error("Failed while scanning Lilly trader stock candidates.");
                MyLog.Error(exception);
                FailPreparation("상품 후보 조사 실패: " + exception.GetType().Name);
            }
        }

        private void AddCandidateSnapshot(ThingDef def)
        {
            if (def == null || def == ThingDefOf.Silver || !candidateDefNames.Add(def.defName))
                return;

            scannedDefCount++;
            if (!def.tradeability.TraderCanSell()
                || def.techLevel > TechLevel.Archotech
                || (deniedSellDefNames != null && deniedSellDefNames.Contains(def.defName)))
                return;

            float baseValue = def.BaseMarketValue;
            if (float.IsNaN(baseValue) || float.IsInfinity(baseValue))
                baseValue = 0f;

            candidateSnapshots.Add(new CandidateSnapshot
            {
                DefName = def.defName,
                BaseMarketValue = baseValue,
                StackLimit = Math.Max(1, def.stackLimit)
            });

            if (baseValue > 0f)
                eligibleValuedDefCount++;
            else
                eligibleValuelessDefCount++;
        }

        private void StartBackgroundPlanning()
        {
            candidateEnumerator?.Dispose();
            candidateEnumerator = null;

            cheapestCandidateSummary = string.Join(", ", candidateSnapshots
                .Where(candidate => candidate.BaseMarketValue > 0f)
                .OrderBy(candidate => candidate.BaseMarketValue)
                .Take(12)
                .Select(candidate => candidate.DefName + "@"
                    + candidate.BaseMarketValue.ToString("F1", CultureInfo.InvariantCulture)));
            if (string.IsNullOrEmpty(cheapestCandidateSummary))
                cheapestCandidateSummary = "No positive-value candidates.";

            List<CandidateSnapshot> copiedCandidates = candidateSnapshots
                .Select(candidate => new CandidateSnapshot
                {
                    DefName = candidate.DefName,
                    BaseMarketValue = candidate.BaseMarketValue,
                    StackLimit = candidate.StackLimit
                })
                .ToList();

            SettingsSnapshot copiedSettings = new SettingsSnapshot
            {
                MinimumValue = scanSettings.MinimumValue,
                MaximumValue = scanSettings.MaximumValue,
                MaxNonStackablePerDef = scanSettings.MaxNonStackablePerDef,
                MaxValuelessDefs = scanSettings.MaxValuelessDefs,
                MaxGeneratedThingStacks = scanSettings.MaxGeneratedThingStacks,
                MinValuedDefCount = scanSettings.MinValuedDefCount,
                MaxValuedDefCount = scanSettings.MaxValuedDefCount,
                CandidateDefsPerTick = scanSettings.CandidateDefsPerTick,
                GenerationDefsPerTick = scanSettings.GenerationDefsPerTick,
                RetryDelayTicks = scanSettings.RetryDelayTicks,
                MarketValueOvershootPercent = scanSettings.MarketValueOvershootPercent,
                MinValuelessStackableCountPerDef = scanSettings.MinValuelessStackableCountPerDef,
                MaxValuelessStackableCountPerDef = scanSettings.MaxValuelessStackableCountPerDef,
                MaxValuelessNonStackableCountPerDef = scanSettings.MaxValuelessNonStackableCountPerDef,
                PriceWeightExponentPercent = scanSettings.PriceWeightExponentPercent,
                PriceWeightMaxMarketValue = scanSettings.PriceWeightMaxMarketValue,
                CountVariationPercent = scanSettings.CountVariationPercent
            };
            int seed = Environment.TickCount ^ Interlocked.Increment(ref nextRandomSeed);
            statusText = "상품 종류와 목표 가치를 백그라운드에서 계산 중...";
            planningTask = Task.Run(() => BuildStockPlan(copiedCandidates, copiedSettings, seed));
        }

        private void PollPlanningTask()
        {
            if (planningTask == null || !planningTask.IsCompleted)
                return;

            Task<StockPlan> completed = planningTask;
            planningTask = null;

            if (discardPlanningTask)
            {
                discardPlanningTask = false;
                ResetTransientWork();
                retryAtTick = 0;
                return;
            }

            try
            {
                StockPlan plan = completed.GetAwaiter().GetResult();
                if (plan == null || plan.Entries.Count == 0)
                {
                    FailPreparation("판매 허용 목록에서 생성 가능한 상품을 찾지 못했습니다.");
                    return;
                }

                if (scanTileId != requestedTileId ||
                    !string.Equals(scanSettingsSignature, BuildCurrentSettingsSignature(),
                        StringComparison.Ordinal))
                {
                    ResetTransientWork();
                    retryAtTick = 0;
                    return;
                }

                targetMarketValue = plan.TargetValue;
                generatedMarketValue = 0d;
                generatedDefCount = 0;
                generatedStackCount = 0;
                plannedDefCount = plan.Entries.Count;
                skippedPlanEntryCount = 0;
                actualValuelessDefNames = new HashSet<string>(StringComparer.Ordinal);
                planEntries = plan.Entries;
                planIndex = 0;

                TraderActionLog.WriteReport("Lilly 상품 재고 계획",
                    "TargetMarketValue=" + targetMarketValue.ToString("F0", CultureInfo.InvariantCulture)
                    + "; CandidateDefs=" + candidateSnapshots.Count
                    + "; ValuedCandidates=" + plan.EligibleValuedDefs
                    + "; ValuelessCandidates=" + plan.EligibleValuelessDefs
                    + "; PlannedDefs=" + planEntries.Count
                    + "; PlannedValuelessDefs=" + planEntries.Count(entry => entry.CandidateWasValueless)
                    + "; Plan=" + string.Join(", ", planEntries.Select(entry =>
                        entry.DefName + " x" + entry.Count
                            + (entry.CandidateWasValueless ? " (valueless)" :
                                " @" + entry.EstimatedUnitValue.ToString("F1", CultureInfo.InvariantCulture))).Take(45)));
                statusText = "상품 생성 중... 0 / " + planEntries.Count;
            }
            catch (Exception exception)
            {
                MyLog.Error("Background Lilly trader stock planning failed.");
                MyLog.Error(exception);
                FailPreparation("상품 재고 계획 실패: " + exception.GetType().Name);
            }
        }

        internal static StockPlan BuildStockPlan(
            List<CandidateSnapshot> candidates, SettingsSnapshot settings, int seed)
        {
            // Worker thread: copied strings/numbers and System.Random only.
            var random = new Random(seed);
            int minimum = Math.Max(0, settings.MinimumValue);
            int maximum = Math.Max(minimum, settings.MaximumValue);
            long target = minimum == maximum
                ? minimum
                : random.NextInt64(minimum, (long)maximum + 1L);

            List<CandidateSnapshot> valued = candidates
                .Where(candidate => candidate.BaseMarketValue > 0f).ToList();
            List<CandidateSnapshot> valueless = candidates
                .Where(candidate => candidate.BaseMarketValue <= 0f).ToList();

            var plan = new StockPlan
            {
                TargetValue = (int)Math.Min(int.MaxValue, target),
                EligibleValuedDefs = valued.Count,
                EligibleValuelessDefs = valueless.Count
            };

            int nonStackLimit = Math.Max(0, settings.MaxNonStackablePerDef);
            List<CandidateSnapshot> availableValued = valued
                .Where(candidate =>
                    candidate.BaseMarketValue <= target
                    && (candidate.StackLimit > 1 || nonStackLimit > 0))
                .ToList();

            int minValuedDefs = Math.Max(0, settings.MinValuedDefCount);
            int maxValuedDefs = Math.Max(minValuedDefs, settings.MaxValuedDefCount);
            int desiredCount = availableValued.Count == 0
                ? 0
                : Math.Min(availableValued.Count,
                    random.Next(minValuedDefs, maxValuedDefs + 1));
            double remainingBudget = target;

            while (plan.Entries.Count < desiredCount && availableValued.Count > 0)
            {
                List<CandidateSnapshot> affordable = availableValued
                    .Where(candidate => candidate.BaseMarketValue <= remainingBudget)
                    .ToList();
                if (affordable.Count == 0)
                    break;

                CandidateSnapshot candidate = SelectWeightedWithoutReplacement(
                    affordable, 1, random,
                    settings.PriceWeightExponentPercent / 100d,
                    settings.PriceWeightMaxMarketValue)[0];
                availableValued.Remove(candidate);

                double unitValue = Math.Max(0.01d, candidate.BaseMarketValue);
                int affordableUnits = (int)Math.Min(
                    int.MaxValue, Math.Floor(remainingBudget / unitValue));
                if (affordableUnits <= 0)
                    continue;

                int remainingDefSlots = Math.Max(1, desiredCount - plan.Entries.Count);
                double perDefBudget = remainingBudget / remainingDefSlots;
                double variationPercent = Math.Max(0, settings.CountVariationPercent) / 100d;
                double variation = (1d - variationPercent)
                    + random.NextDouble() * variationPercent * 2d;
                double requestedUnits = Math.Floor(perDefBudget * variation / unitValue);
                double requestedCount = Math.Min(affordableUnits, Math.Max(1d, requestedUnits));
                if (candidate.StackLimit <= 1)
                    requestedCount = Math.Min(nonStackLimit, requestedCount);
                int count = (int)requestedCount;
                if (count <= 0)
                    continue;

                plan.Entries.Add(new StockPlanEntry
                {
                    DefName = candidate.DefName,
                    Count = count,
                    EstimatedUnitValue = candidate.BaseMarketValue,
                    CandidateWasValueless = false
                });
                remainingBudget = Math.Max(0d, remainingBudget - unitValue * count);
            }

            int valuelessLimit = Math.Max(0, settings.MaxValuelessDefs);
            if (valuelessLimit > 0 && valueless.Count > 0)
            {
                Shuffle(valueless, random);
                int take = Math.Min(valuelessLimit, valueless.Count);
                for (int i = 0; i < take; i++)
                {
                    CandidateSnapshot candidate = valueless[i];
                    if (candidate.StackLimit <= 1 && nonStackLimit <= 0)
                        continue;

                    int count = candidate.StackLimit <= 1
                        ? Math.Min(nonStackLimit, settings.MaxValuelessNonStackableCountPerDef)
                        : random.Next(settings.MinValuelessStackableCountPerDef,
                            settings.MaxValuelessStackableCountPerDef + 1);
                    if (count <= 0)
                        continue;

                    plan.Entries.Add(new StockPlanEntry
                    {
                        DefName = candidate.DefName,
                        Count = count,
                        EstimatedUnitValue = 0f,
                        CandidateWasValueless = true
                    });
                }
            }

            Shuffle(plan.Entries, random);
            return plan;
        }

        internal static int NextSeed()
        {
            return Environment.TickCount ^ Interlocked.Increment(ref nextRandomSeed);
        }

        private static List<CandidateSnapshot> SelectWeightedWithoutReplacement(
            List<CandidateSnapshot> source, int count, Random random,
            double priceWeightExponent, int priceWeightMaxMarketValue)
        {
            var remaining = new List<CandidateSnapshot>(source);
            var selected = new List<CandidateSnapshot>(Math.Max(0, count));
            while (selected.Count < count && remaining.Count > 0)
            {
                double totalWeight = 0d;
                for (int i = 0; i < remaining.Count; i++)
                {
                    double value = Math.Max(1d, Math.Min(
                        Math.Max(1, priceWeightMaxMarketValue), remaining[i].BaseMarketValue));
                    totalWeight += 1d / Math.Pow(value, priceWeightExponent);
                }

                double roll = random.NextDouble() * totalWeight;
                int chosenIndex = remaining.Count - 1;
                for (int i = 0; i < remaining.Count; i++)
                {
                    double value = Math.Max(1d, Math.Min(
                        Math.Max(1, priceWeightMaxMarketValue), remaining[i].BaseMarketValue));
                    roll -= 1d / Math.Pow(value, priceWeightExponent);
                    if (roll <= 0d)
                    {
                        chosenIndex = i;
                        break;
                    }
                }
                selected.Add(remaining[chosenIndex]);
                remaining.RemoveAt(chosenIndex);
            }
            return selected;
        }

        private static void Shuffle<T>(IList<T> values, Random random)
        {
            for (int i = values.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                T swap = values[i];
                values[i] = values[j];
                values[j] = swap;
            }
        }

        private void GenerateOneDefBatch()
        {
            if (planEntries == null)
                return;

            int defsPerTick = Math.Max(1, scanSettings?.GenerationDefsPerTick
                ?? TraderTradeControlSettings.DefaultStockGenerationDefsPerTick);
            int processedDefs = 0;
            while (planEntries != null
                && processedDefs < defsPerTick
                && generatedStackCount < MaxGeneratedThingStacksForScan
                && planIndex < planEntries.Count)
            {
                StockPlanEntry entry = planEntries[planIndex++];
                processedDefs++;
                if (!entry.CandidateWasValueless && generatedMarketValue >= targetMarketValue)
                    continue;
                try { GenerateSinglePlannedDef(entry); }
                catch (Exception exception)
                {
                    skippedPlanEntryCount++;
                    MyLog.Warning("Could not prepare stock for ThingDef '" + entry.DefName
                        + "': " + exception.GetType().Name + ": " + exception.Message);
                    TraderActionLog.WriteReport("Lilly 상품 재고 항목 예외",
                        "ThingDef=" + entry.DefName + "; " + exception);
                }
            }
            if (planEntries != null
                && (generatedStackCount >= MaxGeneratedThingStacksForScan || planIndex >= planEntries.Count))
                CompletePreparation();
        }

        private void GenerateSinglePlannedDef(StockPlanEntry entry)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(entry.DefName);
            if (def == null || !def.tradeability.TraderCanSell())
            {
                skippedPlanEntryCount++;
                TraderActionLog.WriteReport("Lilly 상품 재고 항목 건너뜀",
                    "ThingDef=" + entry.DefName
                    + "; Reason=" + (def == null ? "Def not found" : "No longer trader-sellable"));
                return;
            }
            TraderKindDef traderKind =
                DefDatabase<TraderKindDef>.GetNamedSilentFail(LillyTraderCaller.TraderKindDefName);
            if (traderKind == null)
            {
                FailPreparation("전용 TraderKindDef를 찾지 못했습니다.");
                return;
            }

            int acceptedThingCount = 0;
            int remainingStackCapacity = MaxGeneratedThingStacksForScan - generatedStackCount;
            long maxUnitsForRemainingStacks = (long)Math.Max(1, def.stackLimit) * remainingStackCapacity;
            int requestedCount = (int)Math.Min((long)entry.Count, maxUnitsForRemainingStacks);
            foreach (Thing thing in StockGeneratorUtility.TryMakeForStock(def, requestedCount, null))
            {
                if (thing == null) continue;
                thing.PostGeneratedForTrader(traderKind, new PlanetTile(scanTileId), null);
                if (TryStoreGeneratedThing(thing, entry.DefName))
                    acceptedThingCount++;
                if (generatedStackCount >= MaxGeneratedThingStacksForScan)
                    break;
            }

            if (acceptedThingCount > 0)
                generatedDefCount++;
            else
            {
                skippedPlanEntryCount++;
                TraderActionLog.WriteReport("Lilly 상품 재고 항목 생성 결과 0",
                    "ThingDef=" + entry.DefName
                    + "; PlannedCount=" + entry.Count
                    + "; EstimatedUnitValue=" + entry.EstimatedUnitValue.ToString("F1", CultureInfo.InvariantCulture)
                    + "; TargetMarketValue=" + targetMarketValue.ToString("F0", CultureInfo.InvariantCulture)
                    + "; ActualMarketValue=" + generatedMarketValue.ToString("F0", CultureInfo.InvariantCulture));
            }
            statusText = "상품 생성 중... " + planIndex + " / " + planEntries.Count
                + " (" + cachedGoods.Count + "스택)";
        }

        private int MaxGeneratedThingStacksForScan => Math.Max(1,
            scanSettings?.MaxGeneratedThingStacks ?? MaxGeneratedThingStacks);

        private bool TryStoreGeneratedThing(Thing thing, string defName)
        {
            if (thing == null || thing.Destroyed || thing.stackCount <= 0)
                return false;
            if (generatedStackCount >= MaxGeneratedThingStacksForScan)
            {
                thing.Destroy(DestroyMode.Vanish);
                return false;
            }

            float unitValue;
            try { unitValue = thing.MarketValue; }
            catch (Exception exception)
            {
                MyLog.Warning("Could not read market value for '" + defName + "': " + exception.GetType().Name);
                unitValue = 0f;
            }

            bool hasValue = unitValue > 0f && !float.IsNaN(unitValue) && !float.IsInfinity(unitValue);
            if (hasValue)
            {
                double ceiling = targetMarketValue
                    * ((scanSettings?.MarketValueOvershootPercent
                        ?? TraderTradeControlSettings.DefaultStockMarketValueOvershootPercent) / 100d);
                double remaining = Math.Max(0d, ceiling - generatedMarketValue);
                int allowedUnits = (int)Math.Min(thing.stackCount, Math.Floor(remaining / unitValue));
                if (allowedUnits <= 0)
                {
                    thing.Destroy(DestroyMode.Vanish);
                    return false;
                }
                if (allowedUnits < thing.stackCount)
                    thing.stackCount = allowedUnits;

                double actualValue = unitValue * thing.stackCount;
                if (double.IsNaN(actualValue) || double.IsInfinity(actualValue) || actualValue <= 0d)
                {
                    thing.Destroy(DestroyMode.Vanish);
                    return false;
                }
                if (!cachedGoods.TryAdd(thing, true))
                {
                    thing.Destroy(DestroyMode.Vanish);
                    return false;
                }
                generatedMarketValue += actualValue;
            }
            else
            {
                if (actualValuelessDefNames == null)
                    actualValuelessDefNames = new HashSet<string>(StringComparer.Ordinal);
                if (!actualValuelessDefNames.Contains(defName))
                {
                    int limit = scanSettings?.MaxValuelessDefs ?? 5;
                    if (actualValuelessDefNames.Count >= limit)
                    {
                        thing.Destroy(DestroyMode.Vanish);
                        return false;
                    }
                    actualValuelessDefNames.Add(defName);
                }
                if (!cachedGoods.TryAdd(thing, true))
                {
                    thing.Destroy(DestroyMode.Vanish);
                    return false;
                }
            }

            generatedStackCount++;
            return true;
        }

        private void CompletePreparation()
        {
            planEntries = null;
            candidateSnapshots.Clear();
            candidateDefNames.Clear();
            candidateEnumerator?.Dispose();
            candidateEnumerator = null;

            cacheReady = cachedGoods.Count > 0;
            if (!cacheReady)
            {
                FailPreparation("생성 가능한 상품 재고가 없습니다.");
                return;
            }

            cachedTileId = scanTileId;
            cachedSettingsSignature = scanSettingsSignature;
            retryAtTick = 0;
            statusText = "상품 재고 준비 완료: " + cachedGoods.Count
                + "스택, 실제 가치 " + generatedMarketValue.ToString("N0")
                + " / 목표 " + targetMarketValue.ToString("N0");

            TraderActionLog.WriteReport("Lilly 상품 재고 준비 완료",
                "Ready=true; Tile=" + cachedTileId
                + "; CandidateDefs=" + scannedDefCount
                + "; EligibleValuedDefs=" + eligibleValuedDefCount
                + "; EligibleValuelessDefs=" + eligibleValuelessDefCount
                + "; GeneratedDefs=" + generatedDefCount
                + "; GeneratedStacks=" + generatedStackCount
                + "; ValuelessDefs=" + (actualValuelessDefNames?.Count ?? 0)
                + "; TargetMarketValue=" + targetMarketValue.ToString("F0", CultureInfo.InvariantCulture)
                + "; ActualMarketValue=" + generatedMarketValue.ToString("F0", CultureInfo.InvariantCulture)
                + "; Shortfall=" + Math.Max(0d, targetMarketValue - generatedMarketValue)
                    .ToString("F0", CultureInfo.InvariantCulture));
        }

        private void FailPreparation(string reason)
        {
            cacheReady = false;
            cachedTileId = -1;
            cachedSettingsSignature = null;
            cachedGoods?.ClearAndDestroyContents(DestroyMode.Vanish);
            int retryDelay = scanSettings?.RetryDelayTicks
                ?? TraderTradeControlSettings.DefaultStockRetryDelayTicks;
            retryAtTick = (Find.TickManager?.TicksGame ?? 0) + retryDelay;
            statusText = reason + " 다음 재시도까지 대기합니다.";
            TraderActionLog.WriteReport("Lilly 상품 재고 준비 실패",
                reason + "; ScannedDefs=" + scannedDefCount
                + "; EligibleValuedDefs=" + eligibleValuedDefCount
                + "; EligibleValuelessDefs=" + eligibleValuelessDefCount
                + "; PlannedDefs=" + plannedDefCount
                + "; SkippedPlanEntries=" + skippedPlanEntryCount
                + "; GeneratedDefs=" + generatedDefCount
                + "; GeneratedStacks=" + generatedStackCount
                + "; TargetMarketValue=" + targetMarketValue.ToString("F0", CultureInfo.InvariantCulture)
                + "; ActualMarketValue=" + generatedMarketValue.ToString("F0", CultureInfo.InvariantCulture)
                + "; CheapestCandidates=" + cheapestCandidateSummary
                + "; RetryAtTick=" + retryAtTick);
            ResetTransientWork();
        }
    }
}