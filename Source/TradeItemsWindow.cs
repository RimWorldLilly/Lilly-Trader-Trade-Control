using System;
using System.Collections.Generic;
using System.Linq;
using Lilly.Framework.Core;
using Lilly.Framework.UI;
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
        private readonly List<ThingDef> visibleDefs = new List<ThingDef>();
        private readonly List<ModCategoryTreeNode> categoryNodes;
        private readonly Dictionary<string, ThingCategoryDef> categoryByKey;
        private readonly List<ModCategoryTreeItem<ThingDef>> pickerItems =
            new List<ModCategoryTreeItem<ThingDef>>();
        private readonly Dictionary<string, ModCategoryTreeItem<ThingDef>> pickerItemsByKey =
            new Dictionary<string, ModCategoryTreeItem<ThingDef>>(StringComparer.Ordinal);
        private readonly HashSet<string> pickerSelectedKeys =
            new HashSet<string>(StringComparer.Ordinal);
        private readonly ModCategoryTreeState pickerState = new ModCategoryTreeState();

        private TradeItemViewFilter viewFilter = TradeItemViewFilter.All;
        private bool filterDirty = true;
        private bool visibleCacheDirty = true;
        private string cachedVisibleSearch;
        private string cachedVisibleMod;
        private string cachedVisibleCategory;
        private TradeItemViewFilter cachedVisibleFilter;

        public TradeItemsWindow(TraderTradeControlSettings settings)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));

            // Keep the source list stable. The Framework creates and caches the display order once.
            allDefs = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(def => def != null)
                .ToList();

            categoryNodes = ModCategoryTreeFactory.FromThingCategories(
                DefDatabase<ThingCategoryDef>.AllDefsListForReading);
            categoryByKey = DefDatabase<ThingCategoryDef>.AllDefsListForReading
                .Where(category => category != null)
                .GroupBy(DefIdentity.GetKey, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

            doCloseX = true;
            closeOnClickedOutside = false;
            absorbInputAroundWindow = true;
            forcePause = false;

            RefreshFilteredDefs();
        }

        public override Vector2 InitialSize => new Vector2(1180f, 760f);

        public override void PostClose()
        {
            base.PostClose();
            TraderTradeControlMod.Instance?.WriteSettings();
        }

        public override void DoWindowContents(Rect inRect)
        {
            float y = inRect.y;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 26f), "거래 품목 관리");
            y += 30f;

            ModCategoryTreeDrawer.DrawSearchOnly(
                new Rect(inRect.x, y, ModCategoryTreeDrawer.SearchOnlyPreferredWidth, 26f),
                pickerState);

            Rect countRect = new Rect(
                inRect.x + ModCategoryTreeDrawer.SearchOnlyPreferredWidth + 10f,
                y,
                inRect.width - ModCategoryTreeDrawer.SearchOnlyPreferredWidth - 10f,
                26f);
            Widgets.Label(countRect, "표시: " + visibleDefs.Count + " / " + allDefs.Count);
            y += 32f;

            DrawViewFilterRadios(new Rect(inRect.x, y, inRect.width, 28f));
            y += 34f;

            if (filterDirty)
                RefreshFilteredDefs();

            EnsureVisibleDefs();

            // Reuse the cached visible list; do not copy thousands of ThingDefs per GUI pass.
            List<ThingDef> bulkTargets = visibleDefs;
            float gap = 6f;
            float buttonWidth = (inRect.width - gap * 3f) / 4f;
            bool bulkChanged = false;

            if (Widgets.ButtonText(new Rect(inRect.x, y, buttonWidth, 28f),
                    "표시 항목 판매 허용"))
            {
                TraderActionLog.RecordButton("표시 항목 판매 허용");
                settings.SetTraderSellAllowedForAll(bulkTargets, true);
                bulkChanged = true;
            }
            if (Widgets.ButtonText(new Rect(inRect.x + buttonWidth + gap, y, buttonWidth, 28f),
                    "표시 항목 판매 해제"))
            {
                TraderActionLog.RecordButton("표시 항목 판매 해제");
                settings.SetTraderSellAllowedForAll(bulkTargets, false);
                bulkChanged = true;
            }

            bool buyDisabled = settings.allowAllItemsPurchasable;
            Rect buyAllowRect = new Rect(
                inRect.x + (buttonWidth + gap) * 2f, y, buttonWidth, 28f);
            Rect buyDenyRect = new Rect(
                inRect.x + (buttonWidth + gap) * 3f, y, buttonWidth, 28f);
            if (Widgets.ButtonText(buyAllowRect, "표시 항목 구매 허용") && !buyDisabled)
            {
                TraderActionLog.RecordButton("표시 항목 구매 허용");
                settings.SetTraderBuyAllowedForAll(bulkTargets, true);
                bulkChanged = true;
            }
            if (Widgets.ButtonText(buyDenyRect, "표시 항목 구매 해제") && !buyDisabled)
            {
                TraderActionLog.RecordButton("표시 항목 구매 해제");
                settings.SetTraderBuyAllowedForAll(bulkTargets, false);
                bulkChanged = true;
            }

            if (buyDisabled)
            {
                TooltipHandler.TipRegion(
                    new Rect(buyAllowRect.x, y, buyAllowRect.width + gap + buyDenyRect.width, 28f),
                    "모든 품목 구매 가능이 켜져 있어 개별 구매 선택은 적용되지 않습니다.");
            }

            if (bulkChanged)
            {
                TraderTradeControlMod.Instance?.WriteSettings();
                foreach (ThingDef changedDef in bulkTargets)
                {
                    string changedKey = DefIdentity.GetKey(changedDef);
                    if (settings.IsTraderSellAllowed(changedDef) || settings.IsTraderBuyAllowed(changedDef))
                        pickerSelectedKeys.Add(changedKey);
                    else
                        pickerSelectedKeys.Remove(changedKey);
                }
                if (viewFilter != TradeItemViewFilter.All)
                    RefreshFilteredDefs();
            }

            y += 34f;
            Rect treeRect = new Rect(inRect.x, y, inRect.width, Mathf.Max(0f, inRect.height - y));
            bool rowChanged = false;

            ModCategoryTreeDrawer.Draw(
                treeRect,
                pickerItems,
                categoryNodes,
                pickerSelectedKeys,
                pickerState,
                isItemSelected: item => pickerSelectedKeys.Contains(item.Key),
                setItemSelected: (item, selected) =>
                {
                    if (selected) pickerSelectedKeys.Add(item.Key);
                    else pickerSelectedKeys.Remove(item.Key);
                },
                drawItem: (rowRect, item, active, setActive) =>
                {
                    if (DrawItemRow(rowRect, item.Value, buyDisabled))
                    {
                        rowChanged = true;
                        if (settings.IsTraderSellAllowed(item.Value) || settings.IsTraderBuyAllowed(item.Value))
                            pickerSelectedKeys.Add(item.Key);
                        else
                            pickerSelectedKeys.Remove(item.Key);
                    }
                },
                itemRowHeight: RowHeight,
                drawItemHeader: DrawItemHeader,
                showModColumn: true,
                showBulkActions: false,
                showMissingItems: false,
                modColumnTitle: "출처 모드",
                categoryColumnTitle: "카테고리",
                showStatusFilterButtons: false,
                showNavigationCounts: false);

            if (rowChanged)
            {
                TraderTradeControlMod.Instance?.WriteSettings();
                if (viewFilter != TradeItemViewFilter.All)
                    RefreshFilteredDefs();
            }
        }

        private void DrawViewFilterRadios(Rect rect)
        {
            const float labelWidth = 48f;
            const float radioWidth = 146f;
            const float gap = 8f;

            Widgets.Label(new Rect(rect.x, rect.y, labelWidth, rect.height), "보기:");
            float x = rect.x + labelWidth;

            DrawViewFilterRadio(ref x, rect.y, rect.height, radioWidth, gap,
                TradeItemViewFilter.All, "전체 항목");
            DrawViewFilterRadio(ref x, rect.y, rect.height, radioWidth, gap,
                TradeItemViewFilter.SellAllowed, "판매 선택됨");
            DrawViewFilterRadio(ref x, rect.y, rect.height, radioWidth, gap,
                TradeItemViewFilter.SellDenied, "판매 선택 안 됨");
            DrawViewFilterRadio(ref x, rect.y, rect.height, radioWidth, gap,
                TradeItemViewFilter.BuyAllowed, "구매 선택됨");
            DrawViewFilterRadio(ref x, rect.y, rect.height, radioWidth, gap,
                TradeItemViewFilter.BuyDenied, "구매 선택 안 됨");
        }

        private void DrawViewFilterRadio(
            ref float x,
            float y,
            float height,
            float width,
            float gap,
            TradeItemViewFilter filter,
            string label)
        {
            bool selected = viewFilter == filter;
            Rect radioRect = new Rect(x, y + (height - 24f) * 0.5f, 24f, 24f);
            Rect labelRect = new Rect(radioRect.xMax + 4f, y,
                Mathf.Max(0f, width - 28f), height);

            bool clicked = Widgets.RadioButton(
                new Vector2(radioRect.x, radioRect.y), selected);
            Widgets.Label(labelRect, label);
            if (Widgets.ButtonInvisible(labelRect, true))
                clicked = true;

            if (clicked && !selected)
            {
                viewFilter = filter;
                TraderActionLog.RecordButton("품목 보기 필터 변경", FilterLabel(filter));
                filterDirty = true;
            }

            x += width + gap;
        }

        private void RefreshFilteredDefs()
        {
            filteredDefs.Clear();
            foreach (ThingDef def in allDefs)
            {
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

            pickerItems.Clear();
            pickerItemsByKey.Clear();
            pickerSelectedKeys.Clear();

            foreach (ThingDef def in filteredDefs)
            {
                string key = DefIdentity.GetKey(def);
                List<string> categoryKeys = ModCategoryTreeFactory.GetThingCategoryKeys(
                    def.thingCategories);
                var item = new ModCategoryTreeItem<ThingDef>(
                    key,
                    def.LabelCap.ToString(),
                    DefSelectionUtility.GetModGroupKey(def),
                    DefSelectionUtility.GetModGroupLabel(def),
                    def,
                    categoryKeys);

                pickerItems.Add(item);
                pickerItemsByKey[key] = item;

                // The framework's navigation counts represent items with at least one
                // enabled trade direction. The two actual permissions remain independent.
                if (settings.IsTraderSellAllowed(def) || settings.IsTraderBuyAllowed(def))
                    pickerSelectedKeys.Add(key);
            }

            pickerState.InvalidateDataCache();
            filterDirty = false;
            visibleCacheDirty = true;
        }

        private void EnsureVisibleDefs()
        {
            string search = (pickerState.SearchText ?? string.Empty).Trim();
            string modKey = pickerState.SelectedModKey ?? ModCategoryTreeState.AllModsKey;
            string categoryKey = pickerState.SelectedCategoryKey
                ?? ModCategoryTreeState.AllCategoriesKey;

            if (!visibleCacheDirty
                && cachedVisibleFilter == viewFilter
                && string.Equals(cachedVisibleSearch, search, StringComparison.Ordinal)
                && string.Equals(cachedVisibleMod, modKey, StringComparison.Ordinal)
                && string.Equals(cachedVisibleCategory, categoryKey, StringComparison.Ordinal))
                return;

            visibleDefs.Clear();
            ThingCategoryDef selectedCategory = null;
            bool invalidCategory = false;

            if (categoryKey != ModCategoryTreeState.AllCategoriesKey
                && categoryKey != ModCategoryTreeState.UncategorizedKey
                && categoryKey != ModCategoryTreeState.MissingKey)
            {
                invalidCategory = !categoryByKey.TryGetValue(categoryKey, out selectedCategory);
            }

            if (!invalidCategory && categoryKey != ModCategoryTreeState.MissingKey)
            {
                foreach (ThingDef def in filteredDefs)
                {
                    if (modKey != ModCategoryTreeState.AllModsKey
                        && !string.Equals(DefSelectionUtility.GetModGroupKey(def), modKey,
                            StringComparison.Ordinal))
                        continue;

                    if (categoryKey == ModCategoryTreeState.UncategorizedKey)
                    {
                        if (pickerItemsByKey.TryGetValue(DefIdentity.GetKey(def), out var item)
                            && item.CategoryKeys.Count > 0)
                            continue;
                    }
                    else if (selectedCategory != null
                        && !ThingCategoryHierarchyUtility.ThingDefHasCategory(def, selectedCategory))
                    {
                        continue;
                    }

                    if (search.Length > 0)
                    {
                        if (!pickerItemsByKey.TryGetValue(DefIdentity.GetKey(def), out var item)
                            || !MatchesSearch(item, search))
                            continue;
                    }

                    visibleDefs.Add(def);
                }
            }

            cachedVisibleFilter = viewFilter;
            cachedVisibleSearch = search;
            cachedVisibleMod = modKey;
            cachedVisibleCategory = categoryKey;
            visibleCacheDirty = false;
        }

        private bool MatchesSearch(ModCategoryTreeItem<ThingDef> item, string search)
        {
            if (Contains(item.Key, search)
                || Contains(item.Label, search)
                || Contains(item.ModKey, search)
                || Contains(item.ModLabel, search)
                || item.SearchValues.Any(value => Contains(value, search)))
                return true;

            foreach (string categoryKey in item.CategoryKeys)
            {
                var visited = new HashSet<ThingCategoryDef>();
                if (!categoryByKey.TryGetValue(categoryKey, out ThingCategoryDef current))
                    continue;

                while (current != null && current != ThingCategoryDefOf.Root && visited.Add(current))
                {
                    if (Contains(current.defName, search) || Contains(current.LabelCap.ToString(), search))
                        return true;
                    current = current.parent;
                }
            }

            return false;
        }

        private static bool Contains(string value, string search)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void DrawItemHeader(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            float nameWidth = rect.width * 0.58f;
            float sellWidth = rect.width * 0.21f;

            Widgets.Label(new Rect(rect.x + 8f, rect.y, nameWidth - 8f, rect.height), "품목");
            Widgets.Label(new Rect(rect.x + nameWidth, rect.y, sellWidth, rect.height), "상인 판매");
            Widgets.Label(new Rect(rect.x + nameWidth + sellWidth, rect.y,
                rect.width - nameWidth - sellWidth, rect.height), "상인 구매");
        }

        private bool DrawItemRow(Rect rect, ThingDef def, bool buyDisabled)
        {
            bool changed = false;
            if (Mouse.IsOver(rect))
                Widgets.DrawHighlight(rect);

            float nameWidth = rect.width * 0.58f;
            float sellWidth = rect.width * 0.21f;
            Rect nameRect = new Rect(rect.x + 8f, rect.y + 2f,
                Mathf.Max(0f, nameWidth - 12f), rect.height - 4f);
            Widgets.Label(nameRect, Text.ClampTextWithEllipsis(nameRect, def.LabelCap.ToString()));

            bool sellAllowed = settings.IsTraderSellAllowed(def);
            bool oldSell = sellAllowed;
            float sellX = rect.x + nameWidth + (sellWidth - 24f) / 2f;
            Widgets.Checkbox(new Vector2(sellX, rect.y + (rect.height - 24f) / 2f),
                ref sellAllowed, 24f);
            if (sellAllowed != oldSell)
            {
                settings.SetTraderSellAllowed(def, sellAllowed);
                changed = true;
            }

            bool buyAllowed = settings.IsTraderBuyAllowed(def);
            bool oldBuy = buyAllowed;
            float buyWidth = rect.width - nameWidth - sellWidth;
            float buyX = rect.x + nameWidth + sellWidth + (buyWidth - 24f) / 2f;
            Widgets.Checkbox(new Vector2(buyX, rect.y + (rect.height - 24f) / 2f),
                ref buyAllowed, 24f, buyDisabled);
            if (buyAllowed != oldBuy && !buyDisabled)
            {
                settings.SetTraderBuyAllowed(def, buyAllowed);
                changed = true;
            }

            Widgets.DrawLineHorizontal(rect.x, rect.yMax, rect.width);
            return changed;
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