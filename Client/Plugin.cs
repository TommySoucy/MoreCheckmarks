using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace MoreCheckmarks
{
    [BepInPlugin(Guid, Name, PluginInfo.Version)]
    [BepInDependency("com.sptushonka.core")]
    public class Plugin : BasePlugin
    {
        public const string Guid = "VIP.TommySoucy.MoreCheckmarks";
        public const string Name = "MoreCheckmarks";

        internal static ManualLogSource LogSource;

        public override void Load()
        {
            LogSource = Log;
            Settings.Bind(Config);
            LogSource.LogInfo($"{Name} {PluginInfo.Version} loaded");
        }
    }
}
