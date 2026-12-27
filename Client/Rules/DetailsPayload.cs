#nullable disable
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MoreCheckmarks.Rules
{
    /// <summary>
    /// What the server's details route sends: all that an item page shows and the needs do not have. Compiled
    /// into both the client and the server.
    /// </summary>
    public sealed class DetailsPayload
    {
        /// <summary>False when the server could not collect the details, so the lists say nothing.</summary>
        [JsonPropertyName("ready")] public bool Ready { get; set; }

        [JsonPropertyName("crafts")] public List<DetailsCraft> Crafts { get; set; } = new List<DetailsCraft>();
        [JsonPropertyName("offers")] public List<DetailsOffer> Offers { get; set; } = new List<DetailsOffer>();
        [JsonPropertyName("rewards")] public List<DetailsReward> Rewards { get; set; } = new List<DetailsReward>();

        /// <summary>Only quests with a name the player can see.</summary>
        [JsonPropertyName("quests")] public List<DetailsQuest> Quests { get; set; } = new List<DetailsQuest>();

        /// <summary>The side, "Usec" or "Bear", of every kind of dogtag. Barters take any kind of the right side.</summary>
        [JsonPropertyName("dogtags")]
        public Dictionary<string, string> Dogtags { get; set; } = new Dictionary<string, string>();

        public static string ToJson(DetailsPayload p) => JsonSerializer.Serialize(p);

        /// <summary>Throws when the text is not a payload. No list in the result is null.</summary>
        public static DetailsPayload FromJson(string json)
        {
            var payload = JsonSerializer.Deserialize<DetailsPayload>(json)
                          ?? throw new JsonException("The details payload is null.");

            payload.Crafts ??= new List<DetailsCraft>();
            payload.Offers ??= new List<DetailsOffer>();
            payload.Rewards ??= new List<DetailsReward>();
            payload.Quests ??= new List<DetailsQuest>();
            payload.Dogtags ??= new Dictionary<string, string>();
            foreach (var craft in payload.Crafts) craft.Items ??= new List<DetailsItem>();
            foreach (var offer in payload.Offers) offer.Price ??= new List<DetailsItem>();
            foreach (var quest in payload.Quests) quest.Gates ??= new List<Gate>();
            return payload;
        }
    }

    public sealed class DetailsItem
    {
        [JsonPropertyName("id")] public string Id { get; set; }
        [JsonPropertyName("n")] public int Amount { get; set; }

        /// <summary>Needed for a craft, but not used up.</summary>
        [JsonPropertyName("tool"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Tool { get; set; }

        /// <summary>So much of one item is used up, in percent. 0 for whole items.</summary>
        [JsonPropertyName("percent"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Percent { get; set; }

        /// <summary>For dogtags only: "Usec", "Bear" or "Any".</summary>
        [JsonPropertyName("side"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Side { get; set; }

        /// <summary>The lowest level a dogtag may have.</summary>
        [JsonPropertyName("from"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int FromLevel { get; set; }
    }

    /// <summary>What has to be done before a recipe or an offer can be used.</summary>
    public abstract class DetailsLocked
    {
        /// <summary>It was locked when the server answered.</summary>
        [JsonPropertyName("locked"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Locked { get; set; }

        /// <summary>The quest that unlocks it. Null when that is not known, or must not be told.</summary>
        [JsonPropertyName("quest"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string QuestId { get; set; }

        /// <summary>Accepting the quest is enough.</summary>
        [JsonPropertyName("onStart"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool OnStart { get; set; }
    }

    public sealed class DetailsCraft : DetailsLocked
    {
        [JsonPropertyName("product")] public string Product { get; set; }
        [JsonPropertyName("n")] public int Amount { get; set; }
        [JsonPropertyName("area")] public int Area { get; set; }
        [JsonPropertyName("level")] public int Level { get; set; }
        [JsonPropertyName("seconds")] public double Seconds { get; set; }
        [JsonPropertyName("items")] public List<DetailsItem> Items { get; set; } = new List<DetailsItem>();
    }

    public sealed class DetailsOffer : DetailsLocked
    {
        [JsonPropertyName("trader")] public string TraderId { get; set; }
        [JsonPropertyName("level")] public int Level { get; set; }
        [JsonPropertyName("product")] public string Product { get; set; }

        /// <summary>How many parts are in it, for weapons and armour.</summary>
        [JsonPropertyName("parts"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Parts { get; set; }

        [JsonPropertyName("price")] public List<DetailsItem> Price { get; set; } = new List<DetailsItem>();
    }

    public sealed class DetailsReward
    {
        [JsonPropertyName("quest")] public string QuestId { get; set; }
        [JsonPropertyName("item")] public string ItemId { get; set; }
        [JsonPropertyName("n")] public int Amount { get; set; }

        /// <summary>Given when the quest is accepted.</summary>
        [JsonPropertyName("onStart"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool OnStart { get; set; }
    }

    public sealed class DetailsQuest
    {
        [JsonPropertyName("id")] public string Id { get; set; }
        [JsonPropertyName("trader")] public string TraderId { get; set; }

        /// <summary>Everything besides quests that this one asks for, whether it is met or not.</summary>
        [JsonPropertyName("gates")] public List<Gate> Gates { get; set; } = new List<Gate>();
    }

    /// <summary>Something that must be reached before a quest or a hideout level.</summary>
    public sealed class Gate
    {
        public const string PlayerLevel = "level";
        public const string Loyalty = "loyalty";
        public const string Standing = "standing";
        public const string Area = "area";
        public const string Skill = "skill";

        public const string Unlock = "unlock";

        /// <summary>So many more quests of a trader.</summary>
        public const string MoreQuests = "quests";

        /// <summary>A quest that has to fail.</summary>
        public const string Failed = "failed";

        /// <summary>Known to the game only.</summary>
        public const string Other = "other";

        /// <summary>Everything the player cannot look up.</summary>
        public const string Story = "story";

        [JsonPropertyName("kind")] public string Kind { get; set; }

        /// <summary>A trader, a type of hideout area, a skill or a quest.</summary>
        [JsonPropertyName("of"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Target { get; set; }

        [JsonPropertyName("n"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public double Value { get; set; }

        /// <summary>The quests that count for <see cref="MoreQuests"/> and were not completed yet.</summary>
        [JsonPropertyName("any"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<string> Counting { get; set; }
    }
}
