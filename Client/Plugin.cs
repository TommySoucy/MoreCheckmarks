using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using MoreCheckmarks.Game;
using MoreCheckmarks.Patches;
using SPTushonka.Reflection.Patching;

namespace MoreCheckmarks
{
    [BepInPlugin(Guid, Name, PluginInfo.Version)]
    // The core of SPT has the version of SPT, so BepInEx does not load the mod on any other than 5.0.
    [BepInDependency("com.sptushonka.core", "~5.0.0")]
    public class Plugin : BasePlugin
    {
        public const string Guid = "VIP.TommySoucy.MoreCheckmarks";
        public const string Name = "MoreCheckmarks";

        internal static ManualLogSource LogSource;

        public override void Load()
        {
            LogSource = Log;
            Settings.Bind(Config);

            Tracker.Install();
            ScreenUpdater.Install();
            ItemPage.Install();
            AddComponent<Tracker>();
            AddComponent<ScreenUpdater>();
            AddComponent<ItemPage>();
            Enable(new RaidStartPatch());
            Enable(new InventoryOpenPatch());
            Enable(new ItemHoverPatch());
            Enable(new MarkShowPatch());
            Enable(new RequirementShowPatch());
            Enable(new ItemViewKillPatch());
            Enable(new MarkTooltipPatch());
            Enable(new ItemTooltipPatch());
            Enable(new TraderItemTooltipPatch());
            Enable(new OwnItemTooltipPatch());
            Enable(new LootNamePatch());
            Enable(new ItemMenuPatch());

            LogSource.LogInfo($"{Name} {PluginInfo.Version} loaded");
        }

        /// <summary>A patch that no longer fits the game must not take the others down.</summary>
        private static void Enable(ModulePatch patch)
        {
            try
            {
                patch.Enable();
            }
            catch (Exception e)
            {
                LogSource.LogError($"{patch.GetType().Name} could not be enabled: {e}");
            }
        }
    }
}
