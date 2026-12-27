#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MoreCheckmarks;

/// <summary>
/// User-editable server configuration, stored as config.json next to the mod DLL.
/// </summary>
public class MoreCheckmarksServerConfig
{
    [JsonPropertyName("hideInactiveEventQuests")]
    public bool HideInactiveEventQuests { get; set; } = true;

    [JsonPropertyName("excludedQuestIds")]
    public List<string> ExcludedQuestIds { get; set; } = new();

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    /// <summary>
    /// Loads config.json from the given folder. Creates it with defaults if missing. A file that cannot be
    /// read is never written over, because the player's list of quests is in it.
    /// Never throws; returns defaults on any error.
    /// </summary>
    public static MoreCheckmarksServerConfig LoadOrCreate(string modFolder, Action<string>? logError = null)
    {
        var path = Path.Combine(modFolder, "config.json");
        var fresh = new MoreCheckmarksServerConfig();
        if (File.Exists(path))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<MoreCheckmarksServerConfig>(File.ReadAllText(path))
                             ?? throw new JsonException("It holds no settings.");
                parsed.ExcludedQuestIds ??= new();
                return parsed;
            }
            catch (Exception ex)
            {
                logError?.Invoke($"MoreCheckmarks: could not read {path}, so the default settings are used. " +
                                 $"The file was not changed. Correct it and restart the server. ({ex.Message})");
                return fresh;
            }
        }

        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(fresh, WriteOptions));
        }
        catch (Exception ex)
        {
            logError?.Invoke($"MoreCheckmarks: could not create {path}: {ex.Message}");
        }
        return fresh;
    }
}
