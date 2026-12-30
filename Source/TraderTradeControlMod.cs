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
            new Harmony("Lilly.TraderTradeControl").PatchAll(Assembly.GetExecutingAssembly());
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
    }
}
