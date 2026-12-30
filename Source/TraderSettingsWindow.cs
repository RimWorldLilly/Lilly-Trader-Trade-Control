using UnityEngine;
using Verse;

namespace Lilly.TraderTradeControl
{
    internal static class TraderSettingsWindow
    {
        private static string maxCountBuffer = "5";

        internal static void Draw(Rect inRect, TraderTradeControlSettings settings)
        {
            float y = inRect.y + 8f;
            float halfWidth = (inRect.width - 12f) / 2f;
            bool changed = false;

            Widgets.Label(new Rect(inRect.x, y, inRect.width, 26f), "상인 유형별 설정 적용");
            y += 30f;

            changed |= DrawToggle(new Rect(inRect.x, y, halfWidth, 28f), "방문객 상인", ref settings.applyToVisitorTraders);
            changed |= DrawToggle(new Rect(inRect.x + halfWidth + 12f, y, halfWidth, 28f), "캐러밴 상인", ref settings.applyToCaravanTraders);
            y += 30f;

            changed |= DrawToggle(new Rect(inRect.x, y, halfWidth, 28f), "궤도 상인", ref settings.applyToOrbitalTraders);
            changed |= DrawToggle(new Rect(inRect.x + halfWidth + 12f, y, halfWidth, 28f), "정착지 상인", ref settings.applyToSettlementTraders);
            y += 30f;

            changed |= DrawToggle(new Rect(inRect.x, y, halfWidth, 28f), "기타 상인", ref settings.applyToOtherTraders);
            changed |= DrawToggle(new Rect(inRect.x + halfWidth + 12f, y, halfWidth, 28f), "기타 상인 제거", ref settings.removeOtherTraders);
            y += 38f;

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
            y += 38f;

            Rect openRect = new Rect(inRect.x, y, 230f, 32f);
            if (Widgets.ButtonText(openRect, "거래 품목 관리"))
                Find.WindowStack.Add(new TradeItemsWindow(settings));

            if (changed)
                TraderTradeControlMod.Instance?.WriteSettings();
        }

        private static bool DrawToggle(Rect rect, string label, ref bool value)
        {
            bool old = value;
            Widgets.CheckboxLabeled(rect, label, ref value);
            return old != value;
        }
    }
}
