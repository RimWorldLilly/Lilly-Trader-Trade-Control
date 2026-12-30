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
        private static string ownTraderNameBuffer = "Lilly";
        private static bool ownTraderNameBufferInitialized;

        internal static void Draw(Rect inRect, TraderTradeControlSettings settings)
        {
            float y = inRect.y + 8f;
            float halfWidth = (inRect.width - 12f) / 2f;
            bool changed = false;
            bool ownTraderNameChanged = false;
            bool oldRemoveOtherTraders = settings.removeOtherTraders;

            Widgets.Label(new Rect(inRect.x, y, inRect.width, 26f), "상인 유형별 설정 적용");
            y += 30f;

            changed |= DrawToggle(new Rect(inRect.x, y, halfWidth, 28f),
                "방문객 상인", ref settings.applyToVisitorTraders);
            changed |= DrawToggle(new Rect(inRect.x + halfWidth + 12f, y, halfWidth, 28f),
                "캐러밴 상인", ref settings.applyToCaravanTraders);
            y += 30f;

            changed |= DrawToggle(new Rect(inRect.x, y, halfWidth, 28f),
                "궤도 상인", ref settings.applyToOrbitalTraders);
            changed |= DrawToggle(new Rect(inRect.x + halfWidth + 12f, y, halfWidth, 28f),
                "정착지 상인", ref settings.applyToSettlementTraders);
            y += 30f;

            changed |= DrawToggle(new Rect(inRect.x, y, halfWidth, 28f),
                "내 상인", ref settings.applyToOwnTrader);
            changed |= DrawToggle(new Rect(inRect.x + halfWidth + 12f, y, halfWidth, 28f),
                "기타 상인", ref settings.applyToOtherTraders);
            y += 32f;

            Widgets.Label(new Rect(inRect.x, y, 132f, 28f), "내 상인 이름");
            Rect ownNameRect = new Rect(inRect.x + 136f, y, 220f, 28f);
            if (!ownTraderNameBufferInitialized)
            {
                ownTraderNameBuffer = settings.ownTraderName ?? "Lilly";
                ownTraderNameBufferInitialized = true;
            }
            string updatedOwnName = Widgets.TextField(ownNameRect, ownTraderNameBuffer);
            if (updatedOwnName != ownTraderNameBuffer)
            {
                ownTraderNameBuffer = updatedOwnName;
                settings.ownTraderName = updatedOwnName;
                changed = true;
                ownTraderNameChanged = true;
            }
            TooltipHandler.TipRegion(ownNameRect,
                "ITrader.TraderName과 대소문자를 구분하지 않고 완전히 일치하는 상인을 '내 상인'으로 분류합니다. 호출되는 모드 상인도 이 이름을 사용합니다. 기본값은 Lilly입니다.");
            y += 32f;

            changed |= DrawToggle(new Rect(inRect.x, y, inRect.width, 28f),
                "기타 상인 제거", ref settings.removeOtherTraders);
            TooltipHandler.TipRegion(new Rect(inRect.x, y, inRect.width, 28f),
                "내 상인 이름과 일치하지 않고 방문객/캐러밴/궤도/정착지로 분류되지 않는 ITrader만 월드에서 제거합니다.");
            y += 34f;

            changed |= DrawToggle(new Rect(inRect.x, y, inRect.width, 28f),
                "상인이 모든 품목 구매 가능", ref settings.allowAllItemsPurchasable);
            y += 34f;

            Widgets.Label(new Rect(inRect.x, y, 280f, 28f), "비스택 품목 최대 생성 개수");
            Rect numberRect = new Rect(inRect.x + 285f, y, 110f, 28f);
            int oldValue = settings.maxUnstackableItemsPerDef;
            Widgets.TextFieldNumeric<int>(numberRect, ref settings.maxUnstackableItemsPerDef,
                ref maxCountBuffer, 0f, int.MaxValue);
            settings.maxUnstackableItemsPerDef = System.Math.Max(0, settings.maxUnstackableItemsPerDef);
            if (settings.maxUnstackableItemsPerDef != oldValue)
                changed = true;
            TooltipHandler.TipRegion(numberRect, "ThingDef 종류별 비스택 재고의 최대 생성 개수입니다. 0은 생성하지 않습니다.");
            y += 34f;

            Widgets.Label(new Rect(inRect.x, y, 170f, 28f), "전용 상인 보유 은화");
            Widgets.Label(new Rect(inRect.x + 174f, y, 42f, 28f), "최소");
            Rect silverMinRect = new Rect(inRect.x + 216f, y, 105f, 28f);
            int oldSilverMin = settings.lillyTraderSilverMin;
            int oldSilverMax = settings.lillyTraderSilverMax;
            Widgets.TextFieldNumeric<int>(silverMinRect, ref settings.lillyTraderSilverMin,
                ref silverMinBuffer, 0f, TraderTradeControlSettings.MaxSafeSilverStock);
            Widgets.Label(new Rect(inRect.x + 328f, y, 42f, 28f), "최대");
            Rect silverMaxRect = new Rect(inRect.x + 370f, y, 105f, 28f);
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

            TooltipHandler.TipRegion(new Rect(inRect.x, y, 480f, 28f),
                "호출하는 Lilly 상인의 은화 최소/최대 보유량입니다. 최대 입력은 int.MaxValue보다 1 작은 2,147,483,646입니다. 큰 값은 매우 많은 은화 스택을 생성해 메모리와 성능에 영향을 줄 수 있습니다.");
            y += 38f;

            float buttonGap = 12f;
            float callWidth = Mathf.Min(180f, (inRect.width - buttonGap) * 0.42f);
            float manageWidth = inRect.width - callWidth - buttonGap;
            Rect callRect = new Rect(inRect.x, y, callWidth, 32f);
            Rect manageRect = new Rect(callRect.xMax + buttonGap, y, manageWidth, 32f);

            if (Widgets.ButtonText(callRect, "내 상인 호출"))
                LillyTraderCaller.TryCallFromSettings();
            TooltipHandler.TipRegion(callRect,
                "이 모드가 정의한 Lilly 전용 궤도 상인만 호출합니다. 통신 단말기와 궤도 무역 비콘이 필요합니다.");

            if (Widgets.ButtonText(manageRect, "거래 품목 관리"))
                Find.WindowStack.Add(new TradeItemsWindow(settings));

            y += 38f;
            float diagnosticGap = 6f;
            float diagnosticWidth = (inRect.width - diagnosticGap * 3f) / 4f;
            if (Widgets.ButtonText(new Rect(inRect.x, y, diagnosticWidth, 30f), "상인 점검 로그"))
                TraderDiagnostics.InspectTraders();
            if (Widgets.ButtonText(new Rect(inRect.x + diagnosticWidth + diagnosticGap, y,
                    diagnosticWidth, 30f), "기타 상인 정리"))
                TraderDiagnostics.RunCleanupNow();
            if (Widgets.ButtonText(new Rect(inRect.x + (diagnosticWidth + diagnosticGap) * 2f, y,
                    diagnosticWidth, 30f), "비스택 재고 점검"))
                TraderDiagnostics.InspectNonStackableStock();
            if (Widgets.ButtonText(new Rect(inRect.x + (diagnosticWidth + diagnosticGap) * 3f, y,
                    diagnosticWidth, 30f), "재고 상한 적용"))
                TraderDiagnostics.EnforceNonStackableStockLimits();

            y += 34f;
            Rect tradeCheckRect = new Rect(inRect.x, y, 220f, 30f);
            if (Widgets.ButtonText(tradeCheckRect, "현재 거래창 점검"))
                TraderDiagnostics.InspectCurrentTradeSession();

            if (changed)
                TraderTradeControlMod.Instance?.WriteSettings();

            if (settings.removeOtherTraders &&
                ((!oldRemoveOtherTraders && settings.removeOtherTraders) || ownTraderNameChanged))
            {
                Find.World?.GetComponent<OtherTraderCleanupWorldComponent>()?.CleanupNow();
            }
        }

        private static bool DrawToggle(Rect rect, string label, ref bool value)
        {
            bool old = value;
            Widgets.CheckboxLabeled(rect, label, ref value);
            return old != value;
        }
    }
}