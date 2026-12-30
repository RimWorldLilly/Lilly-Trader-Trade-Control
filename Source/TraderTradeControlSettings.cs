using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Lilly.TraderTradeControl
{
    public sealed class TraderTradeControlSettings : ModSettings
    {
        public bool applyToOwnTrader = true;
        public bool applyToVisitorTraders = true;
        public bool applyToCaravanTraders = true;
        public bool applyToOrbitalTraders = true;
        public bool applyToSettlementTraders = true;
        public bool applyToOtherTraders;

        public string ownTraderName = "Lilly";
        public bool allowAllItemsPurchasable;
        public bool removeOtherTraders;
        public bool debugLogging;
        public int maxUnstackableItemsPerDef = 5;
        public int lillyTraderSilverMin = 2000;
        public int lillyTraderSilverMax = 4000;
        public int lillyTraderStockValueMin = 30000;
        public int lillyTraderStockValueMax = 60000;
        public int maxValuelessStockDefs = 5;

        // IntRange.RandomInRange uses max + 1 for an inclusive upper bound.
        public const int MaxSafeSilverStock = int.MaxValue - 1;
        public const int MaxSafeStockMarketValue = 1000000000;

        public void NormalizeNumericSettings()
        {
            maxUnstackableItemsPerDef = System.Math.Max(0, maxUnstackableItemsPerDef);
            lillyTraderSilverMin = System.Math.Max(0,
                System.Math.Min(MaxSafeSilverStock, lillyTraderSilverMin));
            lillyTraderSilverMax = System.Math.Max(lillyTraderSilverMin,
                System.Math.Min(MaxSafeSilverStock, lillyTraderSilverMax));
            lillyTraderStockValueMin = System.Math.Max(0,
                System.Math.Min(MaxSafeStockMarketValue, lillyTraderStockValueMin));
            lillyTraderStockValueMax = System.Math.Max(lillyTraderStockValueMin,
                System.Math.Min(MaxSafeStockMarketValue, lillyTraderStockValueMax));
            maxValuelessStockDefs = System.Math.Max(0, System.Math.Min(20, maxValuelessStockDefs));
        }

        public void NormalizeForSave()
        {
            ownTraderName ??= "Lilly";
            deniedTraderSellDefs ??= new List<string>();
            deniedTraderBuyDefs ??= new List<string>();
            allowedTraderBuyDefs ??= new List<string>();
            NormalizeNumericSettings();
        }

        // Selling is enabled by default; this list stores explicit exclusions.
        public List<string> deniedTraderSellDefs = new List<string>();

        // Buying defaults to vanilla PlayerCanSell; these lists store exceptions.
        public List<string> deniedTraderBuyDefs = new List<string>();
        public List<string> allowedTraderBuyDefs = new List<string>();

        public bool IsOwnTrader(ITrader trader)
        {
            string configuredName = ownTraderName?.Trim();
            if (trader == null || string.IsNullOrEmpty(configuredName))
                return false;

            try
            {
                string actualName = trader.TraderName?.Trim();
                return !string.IsNullOrEmpty(actualName) &&
                    string.Equals(configuredName, actualName, StringComparison.OrdinalIgnoreCase);
            }
            catch (NullReferenceException)
            {
                // Some modded/stale ITrader implementations expose an unsafe TraderName.
                return false;
            }
        }

        public bool IsTraderGroupEnabled(TraderGroup group)
        {
            switch (group)
            {
                case TraderGroup.Own: return applyToOwnTrader;
                case TraderGroup.Visitor: return applyToVisitorTraders;
                case TraderGroup.Caravan: return applyToCaravanTraders;
                case TraderGroup.Orbital: return applyToOrbitalTraders;
                case TraderGroup.Settlement: return applyToSettlementTraders;
                case TraderGroup.Other: return applyToOtherTraders;
                default: return false;
            }
        }

        public bool IsTraderSellAllowed(ThingDef def)
        {
            return def != null && !Contains(deniedTraderSellDefs, def.defName);
        }

        public bool IsTraderBuyAllowed(ThingDef def)
        {
            if (def == null)
                return false;
            if (allowAllItemsPurchasable)
                return true;
            if (Contains(allowedTraderBuyDefs, def.defName))
                return true;
            return def.tradeability.PlayerCanSell() && !Contains(deniedTraderBuyDefs, def.defName);
        }

        public bool HasTraderBuyOverrides =>
            deniedTraderBuyDefs.Count > 0 || allowedTraderBuyDefs.Count > 0;

        public void SetTraderSellAllowed(ThingDef def, bool allowed)
        {
            if (def != null)
                SetContains(deniedTraderSellDefs, def.defName, !allowed);
        }

        public void SetTraderBuyAllowed(ThingDef def, bool allowed)
        {
            if (def == null)
                return;

            if (allowed)
            {
                Remove(deniedTraderBuyDefs, def.defName);
                if (!def.tradeability.PlayerCanSell())
                    Add(allowedTraderBuyDefs, def.defName);
                else
                    Remove(allowedTraderBuyDefs, def.defName);
            }
            else
            {
                Remove(allowedTraderBuyDefs, def.defName);
                if (def.tradeability.PlayerCanSell())
                    Add(deniedTraderBuyDefs, def.defName);
                else
                    Remove(deniedTraderBuyDefs, def.defName);
            }
        }

        public void SetTraderSellAllowedForAll(IEnumerable<ThingDef> defs, bool allowed)
        {
            if (defs == null) return;
            foreach (ThingDef def in defs)
                SetTraderSellAllowed(def, allowed);
        }

        public void SetTraderBuyAllowedForAll(IEnumerable<ThingDef> defs, bool allowed)
        {
            if (defs == null) return;
            foreach (ThingDef def in defs)
                SetTraderBuyAllowed(def, allowed);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref applyToOwnTrader, "applyToOwnTrader", true);
            Scribe_Values.Look(ref applyToVisitorTraders, "applyToVisitorTraders", true);
            Scribe_Values.Look(ref applyToCaravanTraders, "applyToCaravanTraders", true);
            Scribe_Values.Look(ref applyToOrbitalTraders, "applyToOrbitalTraders", true);
            Scribe_Values.Look(ref applyToSettlementTraders, "applyToSettlementTraders", true);
            Scribe_Values.Look(ref applyToOtherTraders, "applyToOtherTraders", false);
            Scribe_Values.Look(ref ownTraderName, "ownTraderName", "Lilly");
            Scribe_Values.Look(ref allowAllItemsPurchasable, "allowAllItemsPurchasable", false);
            Scribe_Values.Look(ref removeOtherTraders, "removeOtherTraders", false);
            Scribe_Values.Look(ref debugLogging, "debugLogging", false);
            Scribe_Values.Look(ref maxUnstackableItemsPerDef, "maxUnstackableItemsPerDef", 5);
            Scribe_Values.Look(ref lillyTraderSilverMin, "lillyTraderSilverMin", 2000);
            Scribe_Values.Look(ref lillyTraderSilverMax, "lillyTraderSilverMax", 4000);
            Scribe_Values.Look(ref lillyTraderStockValueMin, "lillyTraderStockValueMin", 30000);
            Scribe_Values.Look(ref lillyTraderStockValueMax, "lillyTraderStockValueMax", 60000);
            Scribe_Values.Look(ref maxValuelessStockDefs, "maxValuelessStockDefs", 5);

            Scribe_Collections.Look(ref deniedTraderSellDefs, "deniedTraderSellDefs", LookMode.Value);
            Scribe_Collections.Look(ref deniedTraderBuyDefs, "deniedTraderBuyDefs", LookMode.Value);
            Scribe_Collections.Look(ref allowedTraderBuyDefs, "allowedTraderBuyDefs", LookMode.Value);

            if (Scribe.mode == LoadSaveMode.PostLoadInit ||
                Scribe.mode == LoadSaveMode.Saving)
            {
                NormalizeForSave();
            }
        }

        private static bool Contains(List<string> values, string key)
        {
            return values != null && values.Contains(key);
        }

        private static void Add(List<string> values, string key)
        {
            if (values != null && !values.Contains(key))
                values.Add(key);
        }

        private static void Remove(List<string> values, string key)
        {
            values?.RemoveAll(value => value == key);
        }

        private static void SetContains(List<string> values, string key, bool contains)
        {
            if (values == null) return;
            if (contains) Add(values, key);
            else Remove(values, key);
        }
    }
}