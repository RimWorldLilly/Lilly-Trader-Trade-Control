using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Lilly;
using Verse;

namespace Lilly.TraderTradeControl
{
    public sealed class TraderTradeControlMod : Mod
    {
        public static TraderTradeControlMod Instance { get; private set; }
        public static TraderTradeControlSettings CurrentSettings => Instance?.settings;

        private readonly TraderTradeControlSettings settings;

        public TraderTradeControlMod(ModContentPack content) : base(content)
        {
            Instance = this;
            settings = GetSettings<TraderTradeControlSettings>();
            MyLog.DebugEnabledProvider = () => settings.debugLogging;

            string settingsPath = GetExpectedSettingsPath();
            MyLog.Message("Mod Settings loaded. FileExists=" + File.Exists(settingsPath)
                + "; Path=" + settingsPath
                + "; SilverRange=" + settings.lillyTraderSilverMin + "~" + settings.lillyTraderSilverMax
                + "; MerchandiseValueRange=" + settings.lillyTraderStockValueMin
                + "~" + settings.lillyTraderStockValueMax
                + "; DeniedSellDefs=" + (settings.deniedTraderSellDefs?.Count ?? 0)
                + "; DeniedBuyDefs=" + (settings.deniedTraderBuyDefs?.Count ?? 0)
                + "; AllowedBuyDefs=" + (settings.allowedTraderBuyDefs?.Count ?? 0));

            ApplyHarmonyPatchesSafely(
                new Harmony("Lilly.TraderTradeControl"),
                Assembly.GetExecutingAssembly());

            MyLog.Message("Trader Trade Control initialized.");
        }

        public override string SettingsCategory()
        {
            return "Lilly Trader Trade Control";
        }

        public override void DoSettingsWindowContents(UnityEngine.Rect inRect)
        {
            TraderSettingsWindow.Draw(inRect, settings);
        }

        public override void WriteSettings()
        {
            if (settings == null)
            {
                base.WriteSettings();
                return;
            }

            try
            {
                if (!ReferenceEquals(settings.Mod, this))
                    throw new InvalidOperationException(
                        "TraderTradeControlSettings is not attached to the active TraderTradeControlMod instance.");

                settings.NormalizeForSave();
                settings.Write();

                string settingsPath = GetExpectedSettingsPath();
                if (!File.Exists(settingsPath))
                    throw new IOException("RimWorld settings file was not created: " + settingsPath);

                MyLog.Message("Mod Settings saved. Path=" + settingsPath
                    + "; Bytes=" + new FileInfo(settingsPath).Length
                    + "; SilverRange=" + settings.lillyTraderSilverMin + "~" + settings.lillyTraderSilverMax
                    + "; MerchandiseValueRange=" + settings.lillyTraderStockValueMin
                    + "~" + settings.lillyTraderStockValueMax
                    + "; DeniedSellDefs=" + settings.deniedTraderSellDefs.Count
                    + "; DeniedBuyDefs=" + settings.deniedTraderBuyDefs.Count
                    + "; AllowedBuyDefs=" + settings.allowedTraderBuyDefs.Count);

                Find.World?.GetComponent<LillyTraderStockCacheWorldComponent>()?.NotifySettingsChanged();
            }
            catch (Exception exception)
            {
                MyLog.Error("Failed to save Lilly Trader Trade Control Mod Settings.");
                MyLog.Error(exception);
            }
        }

        private string GetExpectedSettingsPath()
        {
            string fileName = "Mod_" + Content.FolderName + "_" + GetType().Name + ".xml";
            return Path.Combine(GenFilePaths.ConfigFolderPath, GenText.SanitizeFilename(fileName));
        }

        private static void ApplyHarmonyPatchesSafely(Harmony harmony, Assembly assembly)
        {
            Type[] patchTypes;
            try
            {
                patchTypes = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                MyLog.Error("Some mod types could not be loaded while discovering Harmony patches. Continuing with available types.");
                MyLog.Error(exception);
                patchTypes = exception.Types.Where(type => type != null).ToArray();
            }

            foreach (Type patchType in patchTypes)
            {
                if (patchType == null ||
                    !Attribute.IsDefined(patchType, typeof(HarmonyPatch), false))
                    continue;

                try
                {
                    // Isolate every patch class. One missing or incompatible RimWorld
                    // target must not abort the Mod constructor and hide Mod Settings.
                    harmony.CreateClassProcessor(patchType).Patch();
                }
                catch (Exception exception)
                {
                    MyLog.Error("Failed to apply Harmony patch class '" + patchType.FullName +
                        "'. Other patches and the Mod Settings menu will remain available.");
                    MyLog.Error(exception);
                }
            }
        }
    }
}
