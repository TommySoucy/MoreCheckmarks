#nullable disable
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MoreCheckmarks.Rules
{
    /// <summary>What the server's needs route sends. Compiled into both the client and the server.</summary>
    public sealed class NeedsPayload
    {
        /// <summary>False when the server could not collect the needs, so the lists say nothing.</summary>
        [JsonPropertyName("ready")] public bool Ready { get; set; }

        /// <summary>The quests that are not finished and can count.</summary>
        [JsonPropertyName("quests")] public List<PayloadQuest> Quests { get; set; } = new List<PayloadQuest>();

        [JsonPropertyName("crafts")] public List<PayloadCraft> Crafts { get; set; } = new List<PayloadCraft>();

        [JsonPropertyName("barters")] public List<PayloadBarter> Barters { get; set; } = new List<PayloadBarter>();

        /// <summary>Quests that must never count, also when the game knows them.</summary>
        [JsonPropertyName("excludedQuestIds")] public List<string> ExcludedQuestIds { get; set; } = new List<string>();

        public static string ToJson(NeedsPayload p) => JsonSerializer.Serialize(p);

        /// <summary>Throws when the text is not a payload. No list in the result is null.</summary>
        public static NeedsPayload FromJson(string json)
        {
            var payload = JsonSerializer.Deserialize<NeedsPayload>(json)
                          ?? throw new JsonException("The needs payload is null.");

            payload.Quests ??= new List<PayloadQuest>();
            payload.Crafts ??= new List<PayloadCraft>();
            payload.Barters ??= new List<PayloadBarter>();
            payload.ExcludedQuestIds ??= new List<string>();

            foreach (var quest in payload.Quests)
            {
                quest.Prerequisites ??= new List<string>();
                quest.ExclusiveWith ??= new List<string>();
                quest.Objectives ??= new List<PayloadObjective>();
                foreach (var objective in quest.Objectives)
                    objective.Items ??= Array.Empty<string>();
            }

            foreach (var craft in payload.Crafts)
                craft.Items ??= new List<PayloadItem>();
            foreach (var barter in payload.Barters)
                barter.Items ??= new List<PayloadItem>();

            return payload;
        }
    }

    public sealed class PayloadQuest
    {
        [JsonPropertyName("id")] public string Id { get; set; }
        [JsonPropertyName("story")] public bool Story { get; set; }

        /// <summary>False for hidden story steps. Their name is never sent.</summary>
        [JsonPropertyName("hasName")] public bool HasName { get; set; }

        /// <summary>Quests whose state still blocks this one.</summary>
        [JsonPropertyName("prerequisites")] public List<string> Prerequisites { get; set; } = new List<string>();

        /// <summary>Those of them that have to fail. Doing one closes this quest, so the item page does not send the player there.</summary>
        [JsonPropertyName("haveToFail")] public List<string> HaveToFail { get; set; } = new List<string>();

        /// <summary>Something other than quests or the player level blocks this one.</summary>
        [JsonPropertyName("otherGate")] public bool OtherGate { get; set; }

        /// <summary>Quests that rule this one out, or that it rules out.</summary>
        [JsonPropertyName("exclusiveWith")] public List<string> ExclusiveWith { get; set; } = new List<string>();

        [JsonPropertyName("objectives")] public List<PayloadObjective> Objectives { get; set; } = new List<PayloadObjective>();
    }

    public sealed class PayloadObjective
    {
        [JsonPropertyName("id")] public string Id { get; set; }

        /// <summary>HandoverItem, FindItem, LeaveItemAtLocation or PlaceBeacon.</summary>
        [JsonPropertyName("kind")] public string Kind { get; set; }

        /// <summary>The accepted items. Any of them will do.</summary>
        [JsonPropertyName("items")] public string[] Items { get; set; } = Array.Empty<string>();

        [JsonPropertyName("amount")] public int Amount { get; set; }
        [JsonPropertyName("fir")] public bool Fir { get; set; }
    }

    public sealed class PayloadItem
    {
        [JsonPropertyName("id")] public string Id { get; set; }
        [JsonPropertyName("amount")] public int Amount { get; set; }
    }

    public sealed class PayloadCraft
    {
        [JsonPropertyName("product")] public string Product { get; set; }
        [JsonPropertyName("area")] public int Area { get; set; }

        /// <summary>The area level the recipe needs, 0 if it needs none.</summary>
        [JsonPropertyName("level")] public int Level { get; set; }

        [JsonPropertyName("items")] public List<PayloadItem> Items { get; set; } = new List<PayloadItem>();
    }

    public sealed class PayloadBarter
    {
        [JsonPropertyName("traderId")] public string TraderId { get; set; }
        [JsonPropertyName("traderName")] public string TraderName { get; set; }

        /// <summary>The loyalty level the offer needs.</summary>
        [JsonPropertyName("level")] public int Level { get; set; }

        [JsonPropertyName("product")] public string Product { get; set; }
        [JsonPropertyName("items")] public List<PayloadItem> Items { get; set; } = new List<PayloadItem>();
    }
}
