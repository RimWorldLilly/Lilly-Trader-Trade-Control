using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Lilly.TraderTradeControl
{
    internal static class TraderSettingsWindow
    {
        private static string maxCountBuffer = "5";
        private static string silverMinBuffer = "2000";
        private static string silverMaxBuffer = "4000";
        private static string stockValueMinBuffer = "30000";
        private static string stockValueMaxBuffer = "60000";
        private static string valuelessStockBuffer = "5";
        private static string ownTraderNameBuffer = "Lilly";
        private static bool ownTraderNameBufferInitialized;
        private static bool numericBuffersInitialized;

        private const float PanelGap = 10f;
        private const float MainPanelHeight = 390f;
        private const float DiagnosticsPanelHeight = 96f;

        internal static void Draw(Rect inRect, TraderTradeControlSettings settings)
        {
            InitializeNumericBuffers(settings);

            float columnWidth = (inRect.width - PanelGap) * 0.5f;
            float panelY = inRect.y + 6f;
            bool changed = false;
            bool ownTraderNameChanged = false;
            bool oldRemoveOtherTraders = settings.removeOtherTraders;

            Rect traderPanel = new Rect(inRect.x, panelY, columnWidth, MainPanelHeight);
            Rect stockPanel = new Rect(traderPanel.xMax + PanelGap, panelY,
                columnWidth, MainPanelHeight);

            DrawTraderPanel(traderPanel, settings, ref changed, ref ownTraderNameChanged);
            DrawStockPanel(stockPanel, settings, ref changed);

            Rect diagnosticsPanel = new Rect(inRect.x,
                panelY + MainPanelHeight + PanelGap, inRect.width, DiagnosticsPanelHeight);
            DrawDiagnosticsPanel(diagnosticsPanel);

            if (changed)
                TraderTradeControlMod.Instance?.WriteSettings();

            if (settings.removeOtherTraders &&
                ((!oldRemoveOtherTraders && settings.removeOtherTraders) || ownTraderNameChanged))
            {
                Find.World?.GetComponent<OtherTraderCleanupWorldComponent>()?.CleanupNow();
            }
        }

        private static void InitializeNumericBuffers(TraderTradeControlSettings settings)
        {
            if (numericBuffersInitialized || settings == null)
                return;

            // Widgets.TextFieldNumeric keeps the supplied buffer text and does not
            // refresh it from the bound value when it is already non-null. Initialize
            // each buffer from the ModSettings instance loaded by GetSettings<T>().
            maxCountBuffer = settings.maxUnstackableItemsPerDef.ToString();
            silverMinBuffer = settings.lillyTraderSilverMin.ToString();
            silverMaxBuffer = settings.lillyTraderSilverMax.ToString();
            stockValueMinBuffer = settings.lillyTraderStockValueMin.ToString();
            stockValueMaxBuffer = settings.lillyTraderStockValueMax.ToString();
            valuelessStockBuffer = settings.maxValuelessStockDefs.ToString();
            ownTraderNameBuffer = settings.ownTraderName ?? "Lilly";
            ownTraderNameBufferInitialized = true;
            numericBuffersInitialized = true;
        }

        private static void DrawTraderPanel(
            Rect rect,
            TraderTradeControlSettings settings,
            ref bool changed,
            ref bool ownTraderNameChanged)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(8f);
            float y = inner.y;

            Widgets.Label(new Rect(inner.x, y, inner.width, 22f), "상인 유형");
            y += 25f;

            float gap = 8f;
            float width = (inner.width - gap) * 0.5f;
            changed |= DrawToggle(new Rect(inner.x, y, width, 25f),
                "내 상인", ref settings.applyToOwnTrader);
            changed |= DrawToggle(new Rect(inner.x + width + gap, y, width, 25f),
                "방문객 상인", ref settings.applyToVisitorTraders);
            y += 27f;

            changed |= DrawToggle(new Rect(inner.x, y, width, 25f),
                "캐러밴 상인", ref settings.applyToCaravanTraders);
            changed |= DrawToggle(new Rect(inner.x + width + gap, y, width, 25f),
                "궤도 상인", ref settings.applyToOrbitalTraders);
            y += 27f;

            changed |= DrawToggle(new Rect(inner.x, y, width, 25f),
                "정착지 상인", ref settings.applyToSettlementTraders);
            changed |= DrawToggle(new Rect(inner.x + width + gap, y, width, 25f),
                "기타 상인", ref settings.applyToOtherTraders);
            y += 28f;

            const float nameLabelWidth = 78f;
            Widgets.Label(new Rect(inner.x, y, nameLabelWidth, 26f), "내 상인 이름");
            Rect nameRect = new Rect(inner.x + nameLabelWidth, y,
                Mathf.Max(80f, inner.width - nameLabelWidth), 26f);
            if (!ownTraderNameBufferInitialized)
            {
                ownTraderNameBuffer = settings.ownTraderName ?? "Lilly";
                ownTraderNameBufferInitialized = true;
            }

            string updatedName = Widgets.TextField(nameRect, ownTraderNameBuffer);
            if (updatedName != ownTraderNameBuffer)
            {
                ownTraderNameBuffer = updatedName;
                settings.ownTraderName = updatedName;
                changed = true;
                ownTraderNameChanged = true;
            }
            TooltipHandler.TipRegion(nameRect,
                "ITrader.TraderName과 대소문자를 구분하지 않고 완전히 일치하는 상인을 '내 상인'으로 분류합니다. 기본값은 Lilly입니다.");
            y += 28f;

            Rect removeRect = new Rect(inner.x, y, inner.width, 25f);
            changed |= DrawToggle(removeRect, "기타 상인 제거", ref settings.removeOtherTraders);
            TooltipHandler.TipRegion(removeRect,
                "내 상인 이름과 일치하지 않고 방문객/캐러밴/궤도/정착지로 분류되지 않는 ITrader만 월드에서 제거합니다.");
        }

        private static void DrawStockPanel(
            Rect rect,
            TraderTradeControlSettings settings,
            ref bool changed)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(8f);
            float y = inner.y;

            Widgets.Label(new Rect(inner.x, y, inner.width, 22f), "거래 및 재고");
            y += 25f;
            changed |= DrawToggle(new Rect(inner.x, y, inner.width, 25f),
                "상인이 모든 품목 구매 가능", ref settings.allowAllItemsPurchasable);
            y += 28f;

            const float labelWidth = 34f;
            const float fieldWidth = 70f;
            Widgets.Label(new Rect(inner.x, y, inner.width - fieldWidth - 8f, 26f),
                "비스택 품목 최대 생성 개수");
            Rect countRect = new Rect(inner.xMax - fieldWidth, y, fieldWidth, 26f);
            int oldCount = settings.maxUnstackableItemsPerDef;
            Widgets.TextFieldNumeric<int>(countRect, ref settings.maxUnstackableItemsPerDef,
                ref maxCountBuffer, 0f, int.MaxValue);
            settings.maxUnstackableItemsPerDef = System.Math.Max(0, settings.maxUnstackableItemsPerDef);
            if (settings.maxUnstackableItemsPerDef != oldCount)
                changed = true;
            TooltipHandler.TipRegion(countRect,
                "ThingDef 종류별 비스택 재고의 최대 개수입니다. 0은 생성하지 않습니다.");
            y += 29f;

            int oldSilverMin = settings.lillyTraderSilverMin;
            int oldSilverMax = settings.lillyTraderSilverMax;
            float pairFieldWidth = Mathf.Max(52f, (inner.width - labelWidth * 2f - 14f) * 0.5f);
            Widgets.Label(new Rect(inner.x, y, inner.width, 20f), "전용 상인 은화");
            y += 20f;
            Widgets.Label(new Rect(inner.x, y, labelWidth, 25f), "최소");
            Rect silverMinRect = new Rect(inner.x + labelWidth, y, pairFieldWidth, 25f);
            Widgets.TextFieldNumeric<int>(silverMinRect, ref settings.lillyTraderSilverMin,
                ref silverMinBuffer, 0f, TraderTradeControlSettings.MaxSafeSilverStock);
            float maxLabelX = silverMinRect.xMax + 7f;
            Widgets.Label(new Rect(maxLabelX, y, labelWidth, 25f), "최대");
            Rect silverMaxRect = new Rect(maxLabelX + labelWidth, y,
                Mathf.Max(52f, inner.xMax - maxLabelX - labelWidth), 25f);
            Widgets.TextFieldNumeric<int>(silverMaxRect, ref settings.lillyTraderSilverMax,
                ref silverMaxBuffer, 0f, TraderTradeControlSettings.MaxSafeSilverStock);

            int enteredSilverMin = settings.lillyTraderSilverMin;
            int enteredSilverMax = settings.lillyTraderSilverMax;
            settings.NormalizeNumericSettings();
            if (settings.lillyTraderSilverMin != enteredSilverMin)
                silverMinBuffer = settings.lillyTraderSilverMin.ToString();
            if (settings.lillyTraderSilverMax != enteredSilverMax)
                silverMaxBuffer = settings.lillyTraderSilverMax.ToString();
            if (settings.lillyTraderSilverMin != oldSilverMin ||
                settings.lillyTraderSilverMax != oldSilverMax)
                changed = true;
            TooltipHandler.TipRegion(silverMinRect, "전용 Lilly 상인의 최소 은화 수량입니다.");
            TooltipHandler.TipRegion(silverMaxRect, "전용 Lilly 상인의 최대 은화 수량입니다.");
            y += 28f;

            int oldStockMin = settings.lillyTraderStockValueMin;
            int oldStockMax = settings.lillyTraderStockValueMax;
            Widgets.Label(new Rect(inner.x, y, inner.width, 20f), "전용 상인 상품 재고 가치");
            y += 20f;
            Widgets.Label(new Rect(inner.x, y, labelWidth, 25f), "최소");
            Rect stockMinRect = new Rect(inner.x + labelWidth, y, pairFieldWidth, 25f);
            Widgets.TextFieldNumeric<int>(stockMinRect, ref settings.lillyTraderStockValueMin,
                ref stockValueMinBuffer, 0f, TraderTradeControlSettings.MaxSafeStockMarketValue);
            maxLabelX = stockMinRect.xMax + 7f;
            Widgets.Label(new Rect(maxLabelX, y, labelWidth, 25f), "최대");
            Rect stockMaxRect = new Rect(maxLabelX + labelWidth, y,
                Mathf.Max(52f, inner.xMax - maxLabelX - labelWidth), 25f);
            Widgets.TextFieldNumeric<int>(stockMaxRect, ref settings.lillyTraderStockValueMax,
                ref stockValueMaxBuffer, 0f, TraderTradeControlSettings.MaxSafeStockMarketValue);

            int enteredStockMin = settings.lillyTraderStockValueMin;
            int enteredStockMax = settings.lillyTraderStockValueMax;
            settings.NormalizeNumericSettings();
            if (settings.lillyTraderStockValueMin != enteredStockMin)
                stockValueMinBuffer = settings.lillyTraderStockValueMin.ToString();
            if (settings.lillyTraderStockValueMax != enteredStockMax)
                stockValueMaxBuffer = settings.lillyTraderStockValueMax.ToString();
            if (settings.lillyTraderStockValueMin != oldStockMin ||
                settings.lillyTraderStockValueMax != oldStockMax)
                changed = true;
            TooltipHandler.TipRegion(stockMinRect,
                "은화와 별도로 생성할 상품의 최소 총 시장 가치입니다. 실제 생성된 Thing.MarketValue로 검사합니다.");
            TooltipHandler.TipRegion(stockMaxRect,
                "상품 재고의 최대 목표 시장 가치입니다. 실제 재고는 목표값의 110%를 넘지 않도록 제한합니다.");
            y += 28f;

            Widgets.Label(new Rect(inner.x, y, inner.width - fieldWidth - 8f, 26f),
                "가치 없는 상품 종류 상한");
            Rect valuelessRect = new Rect(inner.xMax - fieldWidth, y, fieldWidth, 26f);
            int oldValueless = settings.maxValuelessStockDefs;
            Widgets.TextFieldNumeric<int>(valuelessRect, ref settings.maxValuelessStockDefs,
                ref valuelessStockBuffer, 0f, 500f);
            settings.NormalizeNumericSettings();
            if (settings.maxValuelessStockDefs != oldValueless)
            {
                valuelessStockBuffer = settings.maxValuelessStockDefs.ToString();
                changed = true;
            }
            TooltipHandler.TipRegion(valuelessRect,
                "시장 가치가 0 이하인 서로 다른 ThingDef의 최대 종류 수입니다. 가치 합계에는 포함하지 않습니다. 0은 생성하지 않습니다.");
            y += 29f;

            float buttonGap = 7f;
            float buttonWidth = (inner.width - buttonGap) * 0.5f;
            Rect callRect = new Rect(inner.x, y, buttonWidth, 29f);
            Rect manageRect = new Rect(callRect.xMax + buttonGap, y, buttonWidth, 29f);
            if (Widgets.ButtonText(callRect, "내 상인 호출"))
                LillyTraderCaller.TryCallFromSettings();
            TooltipHandler.TipRegion(callRect,
                "상품 재고가 준비되어 있으면 즉시 호출합니다. 준비 중이면 요청을 대기열에 등록하고 준비 완료 시 자동 호출합니다.");
            if (Widgets.ButtonText(manageRect, "거래 품목 관리"))
            {
                TraderActionLog.RecordButton("거래 품목 관리");
                Find.WindowStack.Add(new TradeItemsWindow(settings));
            }
            y += 34f;

            LillyTraderStockCacheWorldComponent stockCache =
                Find.World?.GetComponent<LillyTraderStockCacheWorldComponent>();
            Rect statusRect = new Rect(inner.x, y, inner.width, 28f);
            Widgets.Label(statusRect, stockCache?.StatusText ?? "월드 로드 후 상품 재고를 준비합니다.");
            TooltipHandler.TipRegion(statusRect,
                "후보 조사는 틱마다 분할합니다. 순수 데이터만 백그라운드에서 계획하며 Thing 생성과 후처리는 메인 스레드에서 분할 실행합니다.");
            y += 29f;

            Rect refreshRect = new Rect(inner.x, y, 124f, 25f);
            if (Widgets.ButtonText(refreshRect, "재고 다시 준비"))
                stockCache?.RequestRefreshForCurrentMap();
            TooltipHandler.TipRegion(refreshRect,
                "현재 플레이어 정착지의 상품 재고 캐시를 폐기하고 새 목표 가치로 다시 준비합니다.");

            Rect advancedRect = new Rect(refreshRect.xMax + 8f, y, 124f, 25f);
            if (Widgets.ButtonText(advancedRect, "고급 숫자 설정"))
            {
                TraderActionLog.RecordButton("고급 숫자 설정");
                Find.WindowStack.Add(new TraderAdvancedSettingsWindow(settings));
            }
            TooltipHandler.TipRegion(advancedRect,
                "상품 종류, 전체 스택, 틱당 후보 조사량과 생성량, 시장가치 여유, 무가치 상품 수량, 가중치 및 정리 주기를 조정합니다.");
        }

        private static void DrawDiagnosticsPanel(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(8f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 20f), "진단 및 수동 작업");

            const float gap = 6f;
            float topButtonWidth = (inner.width - gap * 2f) / 3f;
            float firstY = inner.y + 22f;
            if (Widgets.ButtonText(new Rect(inner.x, firstY, topButtonWidth, 27f), "상인 점검"))
                TraderDiagnostics.InspectTraders();
            if (Widgets.ButtonText(new Rect(inner.x + topButtonWidth + gap, firstY,
                    topButtonWidth, 27f), "기타 상인 정리"))
                TraderDiagnostics.RunCleanupNow();
            if (Widgets.ButtonText(new Rect(inner.x + (topButtonWidth + gap) * 2f, firstY,
                    topButtonWidth, 27f), "비스택 재고 점검"))
                TraderDiagnostics.InspectNonStackableStock();

            float bottomWidth = (inner.width - gap * 2f) / 3f;
            float secondY = firstY + 29f;
            if (Widgets.ButtonText(new Rect(inner.x, secondY, bottomWidth, 27f), "재고 상한 적용"))
                TraderDiagnostics.EnforceNonStackableStockLimits();
            if (Widgets.ButtonText(new Rect(inner.x + bottomWidth + gap, secondY,
                    bottomWidth, 27f), "현재 거래창 점검"))
                TraderDiagnostics.InspectCurrentTradeSession();
            if (Widgets.ButtonText(new Rect(inner.x + (bottomWidth + gap) * 2f, secondY,
                    bottomWidth, 27f), "로그 폴더 열기"))
                TraderActionLog.OpenLogFolder();
        }

        private static bool DrawToggle(Rect rect, string label, ref bool value)
        {
            bool old = value;
            Widgets.CheckboxLabeled(rect, label, ref value);
            if (old != value)
                TraderActionLog.RecordButton(label, value ? "Enabled" : "Disabled");
            return old != value;
        }
    }
}
