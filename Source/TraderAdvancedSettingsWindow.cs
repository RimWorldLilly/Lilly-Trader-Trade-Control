using UnityEngine;
using Verse;

namespace Lilly.TraderTradeControl
{
    internal sealed class TraderAdvancedSettingsWindow : Window
    {
        private readonly TraderTradeControlSettings settings;
        private Vector2 scrollPosition;
        private string maxStacksBuffer, minValuedDefsBuffer, maxValuedDefsBuffer;
        private string candidateDefsPerTickBuffer, generationDefsPerTickBuffer, retryDelayBuffer;
        private string overshootPercentBuffer, minValuelessStackBuffer, maxValuelessStackBuffer;
        private string maxValuelessNonStackBuffer, weightExponentBuffer, weightMaxValueBuffer;
        private string countVariationBuffer, cleanupIntervalBuffer;
        private string traderVisitIntervalBuffer, traderStayDurationBuffer;

        public TraderAdvancedSettingsWindow(TraderTradeControlSettings settings)
        {
            this.settings = settings;
            maxStacksBuffer = settings.maxGeneratedStockStacks.ToString();
            minValuedDefsBuffer = settings.minValuedStockDefs.ToString();
            maxValuedDefsBuffer = settings.maxValuedStockDefs.ToString();
            candidateDefsPerTickBuffer = settings.stockCandidateDefsPerTick.ToString();
            generationDefsPerTickBuffer = settings.stockGenerationDefsPerTick.ToString();
            retryDelayBuffer = settings.stockRetryDelayTicks.ToString();
            overshootPercentBuffer = settings.stockMarketValueOvershootPercent.ToString();
            minValuelessStackBuffer = settings.minValuelessStackableCountPerDef.ToString();
            maxValuelessStackBuffer = settings.maxValuelessStackableCountPerDef.ToString();
            maxValuelessNonStackBuffer = settings.maxValuelessNonStackableCountPerDef.ToString();
            weightExponentBuffer = settings.stockPriceWeightExponentPercent.ToString();
            weightMaxValueBuffer = settings.stockPriceWeightMaxMarketValue.ToString();
            countVariationBuffer = settings.stockCountVariationPercent.ToString();
            cleanupIntervalBuffer = settings.otherTraderCleanupIntervalTicks.ToString();
            traderVisitIntervalBuffer = settings.traderVisitIntervalDays.ToString();
            traderStayDurationBuffer = settings.traderStayDurationDays.ToString();
            doCloseButton = true;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
            draggable = true;
        }

        public override Vector2 InitialSize => new Vector2(720f, 640f);

        public override void DoWindowContents(Rect inRect)
        {
            if (settings == null)
                return;

            bool stockSettingsChanged = false;
            bool cleanupSettingsChanged = false;
            bool visitScheduleSettingsChanged = false;
            bool visitDurationSettingsChanged = false;
            bool automaticVisitEnabledChanged = false;
            bool automaticVisitLoggingChanged = false;
            int previousVisitIntervalDays = settings.traderVisitIntervalDays;
            Rect viewRect = new Rect(0f, 0f, inRect.width - 18f, 760f);
            Widgets.BeginScrollView(inRect, ref scrollPosition, viewRect);
            float y = 0f;
            float width = viewRect.width;

            DrawSectionHeader(new Rect(0f, y, width, 26f), "상인 방문 일정");
            y += 30f;
            Rect autoVisitRect = new Rect(0f, y, width, 27f);
            bool previousAutoVisit = settings.enableAutomaticTraderVisits;
            Widgets.CheckboxLabeled(autoVisitRect, "상인 자동 방문 사용", ref settings.enableAutomaticTraderVisits);
            automaticVisitEnabledChanged = previousAutoVisit != settings.enableAutomaticTraderVisits;
            if (automaticVisitEnabledChanged)
                visitScheduleSettingsChanged = true;
            TooltipHandler.TipRegion(autoVisitRect,
                "켜면 Lilly 전용 상인을 즉시 한 번 호출하고, 이후 설정한 방문 주기로 반복합니다. 통신 단말기나 궤도 무역 비콘이 없으면 조건이 충족될 때까지 시도 대기합니다. 끄면 자동 호출을 중지합니다.");
            y += 29f;

            Rect loggingRect = new Rect(0f, y, width, 27f);
            bool previousVisitLogging = settings.logAutomaticTraderVisits;
            Widgets.CheckboxLabeled(loggingRect, "자동 방문 진단 로그 기록", ref settings.logAutomaticTraderVisits);
            automaticVisitLoggingChanged = previousVisitLogging != settings.logAutomaticTraderVisits;
            TooltipHandler.TipRegion(loggingRect,
                "자동 방문의 즉시 예약, 호출 결과 및 호출 보류 사유를 ButtonActions.log에 기록합니다. 같은 보류 사유는 반복 기록하지 않습니다. 끄면 자동 방문 진단 기록을 중지합니다.");
            y += 29f;

            visitScheduleSettingsChanged |= DrawIntegerRow(width, ref y, "상인 방문 주기 (일)",
                ref settings.traderVisitIntervalDays, ref traderVisitIntervalBuffer, 2, 365,
                "첫 자동 방문은 즉시 시도하고, 이후 자동 방문 사이에 적용되는 게임 내 일수입니다. 현재 상인 유지 시간보다 최소 하루 길게 유지됩니다.");
            visitDurationSettingsChanged |= DrawIntegerRow(width, ref y, "상인 방문 유지 시간 (일)",
                ref settings.traderStayDurationDays, ref traderStayDurationBuffer, 1, 60,
                "새로 생성되는 Lilly 전용 TradeShip이 출항하기 전까지 머무는 게임 내 일수입니다. 이미 방문 중인 상인에는 소급 적용되지 않습니다.");

            y += 8f;
            DrawSectionHeader(new Rect(0f, y, width, 26f), "상품 종류 및 생성 처리량");
            y += 30f;
            stockSettingsChanged |= DrawIntegerRow(width, ref y, "가치 있는 상품 최소 종류",
                ref settings.minValuedStockDefs, ref minValuedDefsBuffer, 0, 500,
                "상품 재고 계획에서 선택할 가치 있는 ThingDef 종류의 최소값입니다.");
            stockSettingsChanged |= DrawIntegerRow(width, ref y, "가치 있는 상품 최대 종류",
                ref settings.maxValuedStockDefs, ref maxValuedDefsBuffer, 0, 500,
                "상품 재고 계획에서 선택할 가치 있는 ThingDef 종류의 최대값입니다.");
            stockSettingsChanged |= DrawIntegerRow(width, ref y, "전체 상품 최대 스택",
                ref settings.maxGeneratedStockStacks, ref maxStacksBuffer, 1, 10000,
                "캐시 또는 폴백 상인이 생성할 상품 Thing 스택의 전체 상한입니다.");
            stockSettingsChanged |= DrawIntegerRow(width, ref y, "틱당 후보 조사 Def 수",
                ref settings.stockCandidateDefsPerTick, ref candidateDefsPerTickBuffer, 1, 10000,
                "후보 조사 단계에서 한 게임 틱에 검사할 ThingDef 수입니다. 높이면 준비가 빨라질 수 있지만 순간 부하가 커집니다.");
            stockSettingsChanged |= DrawIntegerRow(width, ref y, "틱당 상품 생성 Def 수",
                ref settings.stockGenerationDefsPerTick, ref generationDefsPerTickBuffer, 1, 50,
                "상품 생성 단계에서 한 게임 틱에 처리할 ThingDef 수입니다. 기본값 1은 프레임 부하를 낮춥니다.");
            stockSettingsChanged |= DrawIntegerRow(width, ref y, "재고 준비 실패 재시도 틱",
                ref settings.stockRetryDelayTicks, ref retryDelayBuffer, 60, 600000,
                "상품 준비가 실패했을 때 다음 자동 시도까지 기다리는 게임 틱 수입니다.");

            y += 8f;
            DrawSectionHeader(new Rect(0f, y, width, 26f), "시장 가치 및 상품 선택");
            y += 30f;
            stockSettingsChanged |= DrawIntegerRow(width, ref y, "목표 가치 초과 허용률 (%)",
                ref settings.stockMarketValueOvershootPercent, ref overshootPercentBuffer, 100, 200,
                "목표 시장 가치 대비 실제 상품 가치의 최대 비율입니다. 100은 초과를 허용하지 않습니다.");
            stockSettingsChanged |= DrawIntegerRow(width, ref y, "가격 가중치 강도 (%)",
                ref settings.stockPriceWeightExponentPercent, ref weightExponentBuffer, 0, 100,
                "낮은 시장 가치의 상품을 선택할 확률에 적용하는 가중치 강도입니다. 0은 모든 후보의 가중치를 같게 합니다.");
            stockSettingsChanged |= DrawIntegerRow(width, ref y, "가격 가중치 상한 시장 가치",
                ref settings.stockPriceWeightMaxMarketValue, ref weightMaxValueBuffer, 1,
                TraderTradeControlSettings.MaxSafeStockMarketValue,
                "가격 가중치를 계산할 때 단가를 이 값보다 크게 취급하지 않습니다. 상품 총 가치 목표와는 별도입니다.");
            stockSettingsChanged |= DrawIntegerRow(width, ref y, "품목별 수량 배분 변동률 (%)",
                ref settings.stockCountVariationPercent, ref countVariationBuffer, 0, 50,
                "가치 예산을 품목별 수량으로 바꿀 때 적용하는 무작위 변동률입니다. 0은 변동 없이 배분합니다.");

            y += 8f;
            DrawSectionHeader(new Rect(0f, y, width, 26f), "시장 가치가 없는 상품");
            y += 30f;
            stockSettingsChanged |= DrawIntegerRow(width, ref y, "스택형 상품 최소 수량",
                ref settings.minValuelessStackableCountPerDef, ref minValuelessStackBuffer, 1, 100000,
                "시장 가치가 0 이하인 스택형 ThingDef 하나에 생성할 최소 단위 수입니다.");
            stockSettingsChanged |= DrawIntegerRow(width, ref y, "스택형 상품 최대 수량",
                ref settings.maxValuelessStackableCountPerDef, ref maxValuelessStackBuffer, 1, 100000,
                "시장 가치가 0 이하인 스택형 ThingDef 하나에 생성할 최대 단위 수입니다.");
            stockSettingsChanged |= DrawIntegerRow(width, ref y, "비스택 상품 종류별 최대 수량",
                ref settings.maxValuelessNonStackableCountPerDef, ref maxValuelessNonStackBuffer, 0, 10000,
                "시장 가치가 0 이하인 비스택 ThingDef 하나에 생성할 최대 수량입니다. 기존 비스택 품목 상한도 함께 적용됩니다.");

            y += 8f;
            DrawSectionHeader(new Rect(0f, y, width, 26f), "기타 상인 자동 정리");
            y += 30f;
            cleanupSettingsChanged |= DrawIntegerRow(width, ref y, "기타 상인 정리 검사 간격 틱",
                ref settings.otherTraderCleanupIntervalTicks, ref cleanupIntervalBuffer, 60, 600000,
                "기타 상인 제거 기능이 켜져 있을 때 월드 상인 목록을 다시 검사하는 간격입니다.");
            Widgets.EndScrollView();

            if (stockSettingsChanged || cleanupSettingsChanged
                || visitScheduleSettingsChanged || visitDurationSettingsChanged
                || automaticVisitLoggingChanged)
            {
                settings.NormalizeForSave();
                if (settings.traderVisitIntervalDays != previousVisitIntervalDays)
                    visitScheduleSettingsChanged = true;
                ResetBuffersToNormalizedValues();
                TraderTradeControlMod.Instance?.WriteSettings();
                if (stockSettingsChanged)
                    Find.World?.GetComponent<LillyTraderStockCacheWorldComponent>()?.NotifySettingsChanged();
                if (cleanupSettingsChanged)
                    Find.World?.GetComponent<OtherTraderCleanupWorldComponent>()?.NotifySettingsChanged();
                if (visitScheduleSettingsChanged)
                    Find.World?.GetComponent<LillyTraderStockCacheWorldComponent>()?.NotifyAutomaticVisitSettingsChanged(
                        startImmediately: automaticVisitEnabledChanged && settings.enableAutomaticTraderVisits);
                if (automaticVisitLoggingChanged)
                    Find.World?.GetComponent<LillyTraderStockCacheWorldComponent>()?.NotifyAutomaticVisitLoggingChanged();
            }
        }

        private static void DrawSectionHeader(Rect rect, string label)
        {
            Widgets.DrawLineHorizontal(rect.x, rect.yMax - 2f, rect.width);
            Widgets.Label(rect, label);
        }

        private bool DrawIntegerRow(float width, ref float y, string label,
            ref int value, ref string buffer, int minimum, int maximum, string tooltip)
        {
            Rect row = new Rect(0f, y, width, 27f);
            Widgets.Label(new Rect(row.x, row.y, row.width - 150f, row.height), label);
            Rect field = new Rect(row.xMax - 136f, row.y, 128f, row.height);
            int oldValue = value;
            Widgets.TextFieldNumeric<int>(field, ref value, ref buffer, minimum, maximum);
            value = System.Math.Max(minimum, System.Math.Min(maximum, value));
            if (value != oldValue)
                buffer = value.ToString();
            TooltipHandler.TipRegion(row, tooltip);
            y += 29f;
            return value != oldValue;
        }

        private void ResetBuffersToNormalizedValues()
        {
            maxStacksBuffer = settings.maxGeneratedStockStacks.ToString();
            minValuedDefsBuffer = settings.minValuedStockDefs.ToString();
            maxValuedDefsBuffer = settings.maxValuedStockDefs.ToString();
            candidateDefsPerTickBuffer = settings.stockCandidateDefsPerTick.ToString();
            generationDefsPerTickBuffer = settings.stockGenerationDefsPerTick.ToString();
            retryDelayBuffer = settings.stockRetryDelayTicks.ToString();
            overshootPercentBuffer = settings.stockMarketValueOvershootPercent.ToString();
            minValuelessStackBuffer = settings.minValuelessStackableCountPerDef.ToString();
            maxValuelessStackBuffer = settings.maxValuelessStackableCountPerDef.ToString();
            maxValuelessNonStackBuffer = settings.maxValuelessNonStackableCountPerDef.ToString();
            weightExponentBuffer = settings.stockPriceWeightExponentPercent.ToString();
            weightMaxValueBuffer = settings.stockPriceWeightMaxMarketValue.ToString();
            countVariationBuffer = settings.stockCountVariationPercent.ToString();
            cleanupIntervalBuffer = settings.otherTraderCleanupIntervalTicks.ToString();
            traderVisitIntervalBuffer = settings.traderVisitIntervalDays.ToString();
            traderStayDurationBuffer = settings.traderStayDurationDays.ToString();
        }
    }
}
