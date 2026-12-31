using MoreCheckmarks.Rules;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Quest;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Commerce;

namespace MoreCheckmarks;

/// <summary>
/// Collects what the client cannot find out on its own. Only reads the database: the objects are
/// the server's live ones.
/// </summary>
[Injectable(InjectionType.Singleton)]
public class NeedsService(
    ISptLogger<NeedsService> logger,
    ProfileHelper profileHelper,
    QuestHelper questHelper,
    QuestAvailabilityHelper questAvailabilityHelper,
    TradersTable tradersTable,
    HideoutTable hideoutTable,
    TemplateTable templateTable,
    LocaleTable localeTable,
    FenceService fenceService,
    QuestConfig questConfig)
{
    private static readonly string[] ObjectiveKinds =
        ["HandoverItem", "FindItem", "LeaveItemAtLocation", "PlaceBeacon"];

    public MoreCheckmarksServerConfig Config { get; set; } = new();

    public NeedsPayload Build(MongoId sessionId)
    {
        var payload = new NeedsPayload();
        var profile = profileHelper.GetPmcProfile(sessionId);
        if (profile?.Info?.Side == null)
        {
            logger.Warning("MoreCheckmarks: the profile is not loaded yet, sending no needs.");
            return payload;
        }

        var english = EnglishLocale();
        AddQuests(payload, profile, english);
        AddCrafts(payload);
        AddBarters(payload, TraderNames(english));
        payload.Ready = true;
        return payload;
    }

    /// <summary>The readable name of every trader that has one.</summary>
    public Dictionary<MongoId, string> TraderNames() => TraderNames(EnglishLocale());

    private Dictionary<MongoId, string> TraderNames(IReadOnlyDictionary<string, string> english)
    {
        var names = new Dictionary<MongoId, string>();
        foreach (var (id, trader) in tradersTable)
        {
            // Some base nicknames are internal keys (trader_btr); the locale has the readable name.
            var name = english.TryGetValue($"{id} Nickname", out var readable) && !string.IsNullOrWhiteSpace(readable)
                ? readable
                : trader?.Base?.Nickname;
            if (!string.IsNullOrEmpty(name))
            {
                names[id] = name;
            }
        }

        return names;
    }

    private IReadOnlyDictionary<string, string> EnglishLocale() =>
        (localeTable.Global.TryGetValue("en", out var english) ? english.Value : null)
        ?? (IReadOnlyDictionary<string, string>)new Dictionary<string, string>();

    private void AddQuests(NeedsPayload payload, PmcData profile, IReadOnlyDictionary<string, string> english)
    {
        var quests = questHelper.GetQuestsFromDb();
        var excluded = new HashSet<string>(Config.ExcludedQuestIds);

        // The profile's list is live, so copy it before reading.
        var statuses = new Dictionary<string, QuestStatusEnum>();
        foreach (var quest in profile.Quests?.ToArray() ?? [])
        {
            statuses.TryAdd(quest.QId, quest.Status);
        }

        var outOfReach = OutOfReach(quests, statuses);
        var exclusive = ExclusivePairs(quests);
        foreach (var quest in quests)
        {
            try
            {
                string id = quest.Id;
                if (excluded.Contains(id) || outOfReach.Contains(id) || NeverCounts(quest, profile))
                {
                    excluded.Add(id);
                    continue;
                }

                if (statuses.GetValueOrDefault(id, QuestStatusEnum.Locked) is QuestStatusEnum.Success
                    or QuestStatusEnum.Fail or QuestStatusEnum.MarkedAsFailed or QuestStatusEnum.Expired)
                {
                    continue;
                }

                var entry = new PayloadQuest
                {
                    Id = id,
                    Story = quest.IsStoryQuest == true,
                    HasName = HasName(quest, english)
                };
                if (exclusive.TryGetValue(id, out var rivals))
                {
                    entry.ExclusiveWith.AddRange(rivals);
                }

                AddGates(entry, quest, profile, statuses);
                AddObjectives(entry, quest);
                payload.Quests.Add(entry);
            }
            catch (Exception ex)
            {
                Skipped("quest", quest?.Id, ex);
            }
        }

        payload.ExcludedQuestIds.AddRange(excluded);
    }

    private bool NeverCounts(Quest quest, PmcData profile) =>
        (Config.HideInactiveEventQuests && !questAvailabilityHelper.ShowEventQuestToPlayer(quest.Id))
        || questAvailabilityHelper.QuestIsForOtherSide(profile.Info!.Side, quest.Id)
        || string.Equals(quest.ProgressSource, "arena", StringComparison.OrdinalIgnoreCase)
        || !quest.PrestigeLevelRequirementsMet(profile);

    /// <summary>
    /// Quests that are no longer in the game but still in the data. SPT never sends retired ones to the client, and
    /// other withheld ones only to a player who already has them (QuestHelper.GetClientQuests). Quests that can only
    /// follow one of them are out of reach too.
    /// </summary>
    private HashSet<string> OutOfReach(List<Quest> quests, Dictionary<string, QuestStatusEnum> statuses)
    {
        var neverOffered = new List<string>();
        var waiting = new Dictionary<string, List<string[]>>();
        foreach (var quest in quests)
        {
            try
            {
                string id = quest.Id;
                var status = statuses.GetValueOrDefault(id, QuestStatusEnum.Locked);
                if (questConfig.RetiredQuests.Contains(quest.Id)
                    || (questConfig.WithheldQuests.Contains(quest.Id)
                        && status is QuestStatusEnum.Locked or QuestStatusEnum.AvailableForStart))
                {
                    neverOffered.Add(id);
                }
                // Story quests start by rules of their own.
                else if (status == QuestStatusEnum.Locked && quest.IsStoryQuest != true)
                {
                    waiting[id] = (quest.Conditions.AvailableForStart ?? [])
                        .Where(condition => condition.ConditionType == "Quest" && !IsMet(condition))
                        .Select(condition => Targets(condition).ToArray())
                        .ToList();
                }
            }
            catch (Exception ex)
            {
                Skipped("start conditions of quest", quest?.Id, ex);
            }
        }

        return QuestReach.OutOfReach(neverOffered, waiting);

        bool IsMet(QuestCondition condition) => Targets(condition).Exists(target =>
            condition.Status?.Contains(statuses.GetValueOrDefault(target, QuestStatusEnum.Locked)) == true);
    }

    /// <summary>Which quests rule each other out: one fails when the other is completed.</summary>
    private Dictionary<string, HashSet<string>> ExclusivePairs(List<Quest> quests)
    {
        var pairs = new Dictionary<string, HashSet<string>>();

        void Pair(string quest, string rival)
        {
            if (!pairs.TryGetValue(quest, out var rivals))
            {
                pairs.Add(quest, rivals = []);
            }

            rivals.Add(rival);
        }

        foreach (var quest in quests)
        {
            try
            {
                foreach (var condition in quest.Conditions.Fail ?? [])
                {
                    if (condition.ConditionType != "Quest"
                        || condition.Status?.Contains(QuestStatusEnum.Success) != true)
                    {
                        continue;
                    }

                    foreach (var rival in Targets(condition))
                    {
                        Pair(quest.Id, rival);
                        Pair(rival, quest.Id);
                    }
                }
            }
            catch (Exception ex)
            {
                Skipped("fail conditions of quest", quest?.Id, ex);
            }
        }

        return pairs;
    }

    /// <summary>A name the player can see. Hidden story steps have none.</summary>
    private static bool HasName(Quest quest, IReadOnlyDictionary<string, string> english)
    {
        var key = $"{quest.Id} name";
        // The quest's own texts come first. Mods may only fill the global locale.
        return (quest.Localization != null
                && quest.Localization.TryGetValue("en", out var own)
                && own.TryGetValue(key, out var name)
                && !string.IsNullOrWhiteSpace(name))
               || (english.TryGetValue(key, out var global) && !string.IsNullOrWhiteSpace(global));
    }

    private void AddGates(PayloadQuest entry, Quest quest, PmcData profile,
        Dictionary<string, QuestStatusEnum> statuses)
    {
        // A mod's quest may leave the list out.
        foreach (var condition in quest.Conditions.AvailableForStart ?? [])
        {
            if (condition.ConditionType == "Quest")
            {
                foreach (var target in Targets(condition))
                {
                    var status = statuses.GetValueOrDefault(target, QuestStatusEnum.Locked);
                    if (condition.Status?.Contains(status) != true && !entry.Prerequisites.Contains(target))
                    {
                        entry.Prerequisites.Add(target);
                        if (HasToFail(condition)) entry.HaveToFail.Add(target);
                    }
                }
            }
            // Quests whose prestige level is not met never get here, so that condition blocks nothing.
            else if (condition.ConditionType != "PrestigeLevel"
                     && (condition.ConditionType != "Level"
                         || !questAvailabilityHelper.DoesPlayerLevelFulfilCondition(profile.Info!.Level ?? 1, condition)))
            {
                entry.OtherGate = true;
            }
        }
    }

    private void AddObjectives(PayloadQuest entry, Quest quest)
    {
        foreach (var condition in quest.Conditions.AvailableForFinish ?? [])
        {
            if (!ObjectiveKinds.Contains(condition.ConditionType))
            {
                continue;
            }

            // Special quest items keep the game's own mark, and unknown items cannot be owned.
            var items = Targets(condition)
                .Where(id => templateTable.Items.TryGetValue(id, out var item) && item.Properties?.QuestItem != true)
                .ToArray();
            var amount = (int)Math.Ceiling(condition.Value ?? 0);
            if (items.Length == 0 || amount <= 0)
            {
                continue;
            }

            entry.Objectives.Add(new PayloadObjective
            {
                Id = condition.Id,
                Kind = condition.ConditionType,
                Items = items,
                Amount = amount,
                Fir = condition.OnlyFoundInRaid == true
            });
        }
    }

    /// <summary>The quest opens only when another one fails.</summary>
    internal static bool HasToFail(QuestCondition condition) =>
        condition.Status is { Count: > 0 } wanted
        && wanted.All(status => status is QuestStatusEnum.Fail or QuestStatusEnum.MarkedAsFailed);

    internal static List<string> Targets(QuestCondition condition) =>
        condition.Target!.IsList ? condition.Target.List! : [condition.Target.Item!];

    private void AddCrafts(NeedsPayload payload)
    {
        foreach (var recipe in hideoutTable.Production.Recipes)
        {
            try
            {
                var craft = new PayloadCraft
                {
                    Product = KnownItem(recipe.EndProduct),
                    Area = (int)recipe.AreaType
                };
                var totals = new Dictionary<string, double>();
                foreach (var requirement in recipe.Requirements)
                {
                    if (requirement.Type == "Area")
                    {
                        craft.Level = requirement.RequiredLevel ?? 0;
                    }
                    else if (requirement.Type is "Item" or "Tool")
                    {
                        // Tools carry no count.
                        var id = KnownItem(requirement.TemplateId!.Value);
                        totals[id] = totals.GetValueOrDefault(id) + (requirement.Count ?? 1);
                    }
                }

                craft.Items = Items(totals);
                payload.Crafts.Add(craft);
            }
            catch (Exception ex)
            {
                Skipped("recipe", recipe?.Id, ex);
            }
        }
    }

    private void AddBarters(NeedsPayload payload, Dictionary<MongoId, string> traderNames)
    {
        foreach (var (traderId, assort) in Assorts())
        {
            foreach (var offer in OffersOf(traderId, assort))
            {
                try
                {
                    var items = PriceItems(offer.Price);
                    if (items.Count == 0)
                    {
                        continue;
                    }

                    payload.Barters.Add(new PayloadBarter
                    {
                        TraderId = traderId,
                        TraderName = traderNames.GetValueOrDefault(traderId) ?? traderId,
                        Level = offer.Level,
                        Product = ProductOf(offer),
                        Items = items
                    });
                }
                catch (Exception ex)
                {
                    Skipped($"offer of {traderId}", offer.Id, ex);
                }
            }
        }
    }

    /// <summary>
    /// What every trader sells, traders of other mods too. The server loads them in no fixed order, but a tooltip
    /// lists only the first few barters, so they are sorted. By id gives the order of SPT's Traders class.
    /// </summary>
    internal List<(MongoId TraderId, TraderAssort Assort)> Assorts()
    {
        var assorts = new List<(MongoId, TraderAssort)>();
        foreach (var (traderId, trader) in tradersTable.OrderBy(entry => entry.Key.ToString(), StringComparer.Ordinal))
        {
            try
            {
                // Fence's offers change, so they come from his service and not from the database.
                var assort = (traderId == Traders.FENCE ? fenceService.GetRawFenceAssorts() : null)
                             ?? trader?.Assort;
                if (assort != null)
                {
                    assorts.Add((traderId, assort));
                }
            }
            catch (Exception ex)
            {
                Skipped("trader", traderId, ex);
            }
        }

        return assorts;
    }

    /// <summary>One way of paying for one offer. Nobody has checked it yet, so parts may be missing.</summary>
    internal readonly record struct Offer(MongoId Id, MongoId? Item, int? LoyaltyLevel, List<BarterScheme> Price)
    {
        public int Level => LoyaltyLevel ?? throw new InvalidDataException("no loyalty level");
    }

    internal string ProductOf(Offer offer) =>
        KnownItem(offer.Item ?? throw new InvalidDataException("nothing is sold"));

    internal List<Offer> OffersOf(MongoId traderId, TraderAssort assort)
    {
        var offers = new List<Offer>();
        try
        {
            var products = new Dictionary<MongoId, MongoId>();
            // The lists are live, so copy them before reading.
            foreach (var item in assort.Items.ToArray())
            {
                try
                {
                    products.TryAdd(item.Id, item.Template);
                }
                catch (Exception ex)
                {
                    Skipped("assort item of", traderId, ex);
                }
            }

            foreach (var (offerId, alternatives) in assort.BarterScheme.ToArray())
            {
                try
                {
                    // Each way of paying is an offer of its own.
                    foreach (var price in alternatives?.ToArray() ?? throw new InvalidDataException("no price"))
                    {
                        offers.Add(new Offer(offerId, products.TryGetValue(offerId, out var product) ? product : default(MongoId?),
                            assort.LoyalLevelItems.TryGetValue(offerId, out var level) ? level : null, price));
                    }
                }
                catch (Exception ex)
                {
                    Skipped($"offer of {traderId}", offerId, ex);
                }
            }
        }
        catch (Exception ex)
        {
            Skipped("trader", traderId, ex);
        }

        return offers;
    }

    internal static bool IsMoney(MongoId id) => id == Money.ROUBLES || id == Money.DOLLARS || id == Money.EUROS;

    /// <summary>What an offer costs besides money.</summary>
    private List<PayloadItem> PriceItems(List<BarterScheme> price)
    {
        var totals = new Dictionary<string, double>();
        foreach (var part in price)
        {
            if (IsMoney(part.Template))
            {
                continue;
            }

            var id = KnownItem(part.Template);
            totals[id] = totals.GetValueOrDefault(id) + (part.Count ?? 0);
        }

        return Items(totals);
    }

    /// <summary>Whole amounts of the summed-up items. What adds up to nothing is left out.</summary>
    internal static List<PayloadItem> Items(Dictionary<string, double> totals) =>
        totals
            .Where(total => total.Value > 0)
            .Select(total => new PayloadItem { Id = total.Key, Amount = (int)Math.Ceiling(total.Value) })
            .ToList();

    internal string KnownItem(MongoId id) =>
        templateTable.Items.ContainsKey(id) ? id : throw new InvalidDataException($"unknown item {id}");

    private void Skipped(string what, string? id, Exception ex) =>
        logger.Warning($"MoreCheckmarks: skipped {what} {id}: {ex.Message}");
}
