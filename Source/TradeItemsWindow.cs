using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.TraderTradeControl
{
    internal enum TradeItemViewFilter
    {
        All,
        SellAllowed,
        SellDenied,
        BuyAllowed,
        BuyDenied
    }

    public sealed class TradeItemsWindow : Window
    {
        private const float RowHeight = 28f;
        private readonly TraderTradeControlSettings settings;
        private readonly List<ThingDef> allDefs;
        private readonly List<ThingDef> filteredDefs = new List<ThingDef>();

        private Vector2 scrollPosition;
        private string searchText = string.Empty;
        private TradeItemViewFilter viewFilter = TradeItemViewFilter.All;
        private string previousSearch = string.Empty;
        private TradeItemViewFilter previousFilter = TradeItemViewFilter.All;
        private bool filterDirty = true;

        public TradeItemsWindow(TraderTradeControlSettings settings)
        {
            this.settings = settings;
            allDefs = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(def => def != null)
                .OrderBy(def => def.modContentPack?.Name ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ThenBy(def => def.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
                .ToList();

            doCloseX = true;
            closeOnClickedOutside = false;
            absorbInputAroundWindow = true;
            forcePause = false;
        }

        public override Vector2 InitialSize => new Vector2(1000f, 720f);

        public override void DoWindowContents(Rect inRect)
        {
            float y = inRect.y;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 26f), "거래 품목 관리");
            y += 30f;

            Widgets.Label(new Rect(inRect.x, y, 54f, 26f), "검색 : ");
            Rect searchRect = new Rect(inRect.x + 58f, y, 300f, 26f);
            string updatedSearch = Widgets.TextField(searchRect, searchText);
            if (updatedSearch != searchText)
            {
                searchText = updatedSearch;
                filterDirty = true;
            }

            Rect filterRect = new Rect(searchRect.xMax + 10f, y, 220f, 26f);
            if (Widgets.ButtonText(filterRect, "보기: " + FilterLabel(viewFilter)))
            {
                viewFilter = (TradeItemViewFilter)(((int)viewFilter + 1) %
                    Enum.GetValues(typeof(TradeItemViewFilter)).Length);
                filterDirty = true;
            }

            if (filterDirty || previousSearch != searchText || previousFilter != viewFilter)
                RefreshFilteredDefs();

            Rect countRect = new Rect(filterRect.xMax + 12f, y, 180f, 26f);
            Widgets.Label(countRect, "표시: " + filteredDefs.Count + " / " + allDefs.Count);
            y += 32f;

            float gap = 6f;
            float buttonWidth = (inRect.width - gap * 3f) / 4f;
            bool changed = false;

            if (Widgets.ButtonText(new Rect(inRect.x, y, buttonWidth, 28f), "표시 항목 판매 허용"))
            {
                settings.SetTraderSellAllowedForAll(filteredDefs, true);
                changed = true;
                filterDirty = true;
            }
            if (Widgets.ButtonText(new Rect(inRect.x + buttonWidth + gap, y, buttonWidth, 28f), "표시 항목 판매 해제"))
            {
                settings.SetTraderSellAllowedForAll(filteredDefs, false);
                changed = true;
                filterDirty = true;
            }

            bool buyDisabled = settings.allowAllItemsPurchasable;
            if (Widgets.ButtonText(new Rect(inRect.x + (buttonWidth + gap) * 2f, y, buttonWidth, 28f),
                    "표시 항목 구매 허용") && !buyDisabled)
            {
                settings.SetTraderBuyAllowedForAll(filteredDefs, true);
                changed = true;
                filterDirty = true;
            }
            if (Widgets.ButtonText(new Rect(inRect.x + (buttonWidth + gap) * 3f, y, buttonWidth, 28f),
                    "표시 항목 구매 해제") && !buyDisabled)
            {
                settings.SetTraderBuyAllowedForAll(filteredDefs, false);
                changed = true;
                filterDirty = true;
            }

            if (buyDisabled)
                TooltipHandler.TipRegion(new Rect(inRect.x + (buttonWidth + gap) * 2f, y,
                    buttonWidth * 2f + gap, 28f), "모든 품목 구매 가능이 켜져 있어 개별 구매 선택은 적용되지 않습니다.");

            y += 34f;

            Rect headerRect = new Rect(inRect.x, y, inRect.width, 26f);
            Widgets.DrawMenuSection(headerRect);
            float defWidth = headerRect.width * 0.40f;
            float modWidth = headerRect.width * 0.34f;
            float sellWidth = headerRect.width * 0.13f;

            Widgets.Label(new Rect(headerRect.x + 8f, headerRect.y, defWidth - 8f, 26f), "품목");
            Widgets.Label(new Rect(headerRect.x + defWidth, headerRect.y, modWidth, 26f), "출처 모드");
            Widgets.Label(new Rect(headerRect.x + defWidth + modWidth, headerRect.y, sellWidth, 26f), "상인 판매");
            Widgets.Label(new Rect(headerRect.x + defWidth + modWidth + sellWidth, headerRect.y,
                headerRect.width - defWidth - modWidth - sellWidth, 26f), "상인 구매");
            y += 28f;

            Rect outRect = new Rect(inRect.x, y, inRect.width, inRect.height - y);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 18f, filteredDefs.Count * RowHeight);
            Widgets.BeginScrollView(outRect, ref scrollPosition, viewRect);

            int first = System.Math.Max(0, (int)(scrollPosition.y / RowHeight) - 1);
            int last = System.Math.Min(filteredDefs.Count,
                (int)((scrollPosition.y + outRect.height) / RowHeight) + 2);

            for (int i = first; i < last; i++)
            {
                ThingDef def = filteredDefs[i];
                Rect rowRect = new Rect(0f, i * RowHeight, viewRect.width, RowHeight);
                if (Mouse.IsOver(rowRect))
                    Widgets.DrawHighlight(rowRect);

                float x = rowRect.x;
                Widgets.Label(new Rect(x + 8f, rowRect.y, defWidth - 8f, RowHeight), def.LabelCap);
                Widgets.Label(new Rect(x + defWidth, rowRect.y, modWidth, RowHeight),
                    def.modContentPack?.Name ?? "Unknown");

                bool sellAllowed = settings.IsTraderSellAllowed(def);
                bool oldSell = sellAllowed;
                float sellX = x + defWidth + modWidth + (sellWidth - 24f) / 2f;
                Widgets.Checkbox(new Vector2(sellX, rowRect.y + 2f), ref sellAllowed, 24f);
                if (sellAllowed != oldSell)
                {
                    settings.SetTraderSellAllowed(def, sellAllowed);
                    changed = true;
                    filterDirty = true;
                }

                bool buyAllowed = settings.IsTraderBuyAllowed(def);
                bool oldBuy = buyAllowed;
                float buyX = x + defWidth + modWidth + sellWidth +
                             (rowRect.width - defWidth - modWidth - sellWidth - 24f) / 2f;
                Widgets.Checkbox(new Vector2(buyX, rowRect.y + 2f), ref buyAllowed, 24f, buyDisabled);
                if (buyAllowed != oldBuy && !buyDisabled)
                {
                    settings.SetTraderBuyAllowed(def, buyAllowed);
                    changed = true;
                    filterDirty = true;
                }

                if (i < last - 1)
                    Widgets.DrawLineHorizontal(rowRect.x, rowRect.yMax, rowRect.width);
            }

            Widgets.EndScrollView();

            if (changed)
            {
                TraderTradeControlMod.Instance?.WriteSettings();
                RefreshFilteredDefs();
            }
        }

        private void RefreshFilteredDefs()
        {
            filteredDefs.Clear();
            foreach (ThingDef def in allDefs)
            {
                if (!string.IsNullOrWhiteSpace(searchText))
                {
                    string search = searchText.Trim();
                    string label = def.LabelCap.ToString();
                    string defName = def.defName ?? string.Empty;
                    string modName = def.modContentPack?.Name ?? string.Empty;

                    if (label.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                        defName.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                        modName.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                }

                bool sell = settings.IsTraderSellAllowed(def);
                bool buy = settings.IsTraderBuyAllowed(def);
                switch (viewFilter)
                {
                    case TradeItemViewFilter.SellAllowed:
                        if (!sell) continue;
                        break;
                    case TradeItemViewFilter.SellDenied:
                        if (sell) continue;
                        break;
                    case TradeItemViewFilter.BuyAllowed:
                        if (!buy) continue;
                        break;
                    case TradeItemViewFilter.BuyDenied:
                        if (buy) continue;
                        break;
                }
                filteredDefs.Add(def);
            }

            previousSearch = searchText;
            previousFilter = viewFilter;
            filterDirty = false;
        }

        private static string FilterLabel(TradeItemViewFilter filter)
        {
            switch (filter)
            {
                case TradeItemViewFilter.SellAllowed: return "판매 선택됨";
                case TradeItemViewFilter.SellDenied: return "판매 선택 안 됨";
                case TradeItemViewFilter.BuyAllowed: return "구매 선택됨";
                case TradeItemViewFilter.BuyDenied: return "구매 선택 안 됨";
                default: return "전체 항목";
            }
        }
    }
}
