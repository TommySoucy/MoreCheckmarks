using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Quest;
using SPTarkov.Server.Core.Models.Spt.Mod;
using Path = System.IO.Path;

namespace MoreCheckmarks;

/// <summary>
/// This is the replacement for the former package.json data. This is required for all mods.
///
/// This is where we define all the metadata associated with this mod.
/// You don't have to do anything with it, other than fill it out.
/// All properties must be implemented; properties you don't use may be left null.
/// It is read by the mod loader when this mod is loaded.
///
/// SPT 4.1 replaced the AbstractModMetadata abstract class with the IModMetadata interface, so
/// these are interface implementations rather than overrides, and IsBundleMod became HasPrepatcher.
/// </summary>
public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "custom-static-MoreCheckmarksRoutes";
    public string Name { get; init; } = "MoreCheckmarksBackend";
    public string Author { get; init; } = "VIP";
    public List<string>? Contributors { get; init; }
    // Taken from <Version> in the csproj so the two cannot drift (they already had: the csproj
    // said 2.2.0 while this said 2.3.0).
    public SemanticVersioning.Version Version { get; init; } =
        new(typeof(ModMetadata).Assembly.GetName().Version!.ToString(3));
    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");

    public bool HasPrepatcher { get; init; }
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
    public string? Url { get; init; }
    public string License { get; init; } = "MIT";
}

// 4.1 removed OnLoadOrder.Database and OnLoadOrder.PostDBModLoader (the tables are injected
// directly now, so they are always populated). PostLoad runs after trader registration and the
// callback stages, which is what this mod's reads actually need.
[Injectable(InjectionType = InjectionType.Singleton, TypePriority = OnLoadOrder.PostLoad)]
public class MoreCheckmarksServer(
    ISptLogger<MoreCheckmarksServer> logger,
    NeedsService needsService,
    QuestHelper questHelper
    ) : IOnLoad
{
    private string modFolder = "";

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        modFolder = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? "";
        needsService.Config = MoreCheckmarksServerConfig.LoadOrCreate(modFolder, msg => logger.Error(msg));
        WriteQuestReference();
        logger.Success("MoreCheckmarks data loaded.");
        return Task.CompletedTask;
    }

    private void WriteQuestReference()
    {
        if (string.IsNullOrEmpty(modFolder))
        {
            return;
        }
        try
        {
            var traderNames = needsService.TraderNames();
            var header = new[]
            {
                "# MoreCheckmarks quest reference - auto-generated on server start.",
                "# Format: Quest Name [Trader] = questId",
                "# Paste a questId into excludedQuestIds in config.json to hide it.",
                ""
            };
            var lines = new List<string>();

            foreach (var quest in questHelper.GetQuestsFromDb())
            {
                // 5.0 keeps the display name in the quest's own locale block; Name is only a locale key.
                if (quest.Localization == null
                    || !quest.Localization.TryGetValue("en", out var locale)
                    || !locale.TryGetValue($"{quest.Id} name", out var name)
                    || string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }
                var trader = traderNames.TryGetValue(quest.TraderId, out var tn) ? tn : quest.TraderId.ToString();
                // Some names hold a line break, which would split the entry over two lines.
                lines.Add($"{name.ReplaceLineEndings(" ").Trim()} [{trader}] = {quest.Id}");
            }

            lines.Sort(StringComparer.OrdinalIgnoreCase);
            File.WriteAllLines(Path.Combine(modFolder, "quest-id-reference.txt"), header.Concat(lines));
        }
        catch (Exception ex)
        {
            logger.Error($"Failed to write quest-id-reference.txt: {ex.Message}");
        }
    }
}
