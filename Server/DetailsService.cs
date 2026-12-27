using MoreCheckmarks.Rules;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Helpers.Commerce;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Quest;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace MoreCheckmarks;

/// <summary>
/// Collects what an item page shows besides the needs: whole recipes, offers with their price, quest rewards
/// and what blocks a quest. Only reads the database.
/// </summary>
[Injectable(InjectionType.Singleton)]
public class DetailsService(
    ISptLogger<DetailsService> logger,
    NeedsService needsService,
    ProfileHelper profileHelper,
    QuestHelper questHelper,
    RewardHelper rewardHelper,
    SharedAssortUnlockHelper sharedAssortUnlockHelper,
    TradersTable tradersTable,
    HideoutTable hideoutTable,
    TemplateTable templateTable,
    QuestConfig questConfig)
{
    private const string Started = "Started";
    private const string Success = "Success";

    public DetailsPayload Build(MongoId sessionId)
    {
        var payload = new DetailsPayload();
        var profile = profileHelper.GetPmcProfile(sessionId);
        var needs = needsService.Build(sessionId);
        if (profile == null || !needs.Ready) return payload;

        // The needs already leave out finished quests and those that never count.
        var named = needs.Quests.Where(quest => quest.HasName).Select(quest => quest.Id).ToHashSet();
        var quests = questHelper.GetQuestsFromDb();
        foreach (var quest in quests.Where(quest => named.Contains(quest.Id)))
        {
            try
            {
                payload.Quests.Add(DetailsOf(quest, profile));
                AddRewards(payload, quest, profile);
            }
            catch (Exception ex)
            {
                Skipped("details of quest", quest.Id, ex);
            }
        }

        AddCrafts(payload, profile, Unlocks(quests), named);
        AddOffers(payload, profile, named);
        AddDogtags(payload);
        payload.Ready = true;
        return payload;
    }

    private DetailsQuest DetailsOf(Quest quest, PmcData profile)
    {
        var details = new DetailsQuest { Id = quest.Id, TraderId = quest.TraderId };
        foreach (var condition in quest.Conditions.AvailableForStart ?? [])
        {
            switch (condition.ConditionType)
            {
                case "PrestigeLevel":
                    break;
                case "Quest":
                    // The others are sent with the needs.
                    if (NeedsService.HasToFail(condition))
                        details.Gates.AddRange(NeedsService.Targets(condition).Select(target => new Gate { Kind = Gate.Failed, Target = target }));
                    break;
                case "GlobalVariableValue":
                    if (VariableGate(condition, quest, profile) is { } gate) details.Gates.Add(gate);
                    break;
                case "Level":
                    details.Gates.Add(new Gate { Kind = Gate.PlayerLevel, Value = Reached(condition) });
                    break;
                case "TraderLoyalty":
                case "TraderStanding":
                    details.Gates.Add(new Gate
                    {
                        Kind = condition.ConditionType == "TraderLoyalty" ? Gate.Loyalty : Gate.Standing,
                        Target = NeedsService.Targets(condition)[0],
                        Value = Reached(condition)
                    });
                    break;
                default:
                    details.Gates.Add(Unknown(quest));
                    break;
            }
        }

        // Conditions that the game's data does not have. SPT holds these quests back itself.
        if (questConfig.HiddenVariableGates.TryGetValue(quest.Id, out var hidden))
        {
            if (hidden.Level is { } level) details.Gates.Add(new Gate { Kind = Gate.PlayerLevel, Value = level });
            if (hidden is { Trader: { } trader, Loyalty: { } loyalty })
                details.Gates.Add(new Gate { Kind = Gate.Loyalty, Target = trader, Value = loyalty });
        }

        return details;
    }

    private static Gate Unknown(Quest quest) => new() { Kind = quest.IsStoryQuest == true ? Gate.Story : Gate.Other };

    /// <summary>
    /// Most quests of traders open after so many others of the same trader. The game adds up a group of variables
    /// for that, one for each completed quest (QuestVariableHelper). Null when the number is reached.
    /// </summary>
    private Gate? VariableGate(QuestCondition condition, Quest quest, PmcData profile)
    {
        var target = NeedsService.Targets(condition)[0];
        var variables = profile.Variables;
        int ValueOf(MongoId id) => variables != null && variables.TryGetValue(id, out var value) ? value : 0;

        var members = templateTable.VariableGroups.FirstOrDefault(entry => entry.Id == target)?.Variables;
        var missing = (condition.Value ?? 0) - (members?.Sum(ValueOf) ?? ValueOf(target));
        if (condition.CompareMethod == ">=" ? missing <= 0 : missing == 0) return null;

        if (condition.CompareMethod != ">=" || !templateTable.QuestVariables.TryGetValue(target, out var group) || group.Quests.Count == 0)
            return Unknown(quest);

        return new Gate
        {
            Kind = Gate.MoreQuests, Target = quest.TraderId, Value = missing,
            Counting = group.Quests.Where(pair => ValueOf(pair.Value) == 0).Select(pair => pair.Key.ToString()).ToList()
        };
    }

    /// <summary>The number that has to be reached. "More than 9" is 10, for levels.</summary>
    private static double Reached(QuestCondition condition) =>
        (condition.Value ?? 0) + (condition.CompareMethod == ">" && condition.ConditionType != "TraderStanding" ? 1 : 0);

    private void AddRewards(DetailsPayload payload, Quest quest, PmcData profile)
    {
        var bonus = MoneyBonus(profile);
        foreach (var moment in new[] { Started, Success })
        {
            if (quest.Rewards == null || !quest.Rewards.TryGetValue(moment, out var rewards)) continue;

            var totals = new Dictionary<string, double>();
            foreach (var reward in rewards ?? [])
            {
                if (reward.Type != RewardType.Item || reward.Items == null || reward.Unknown == true || reward.IsHidden == true
                    || !rewardHelper.RewardIsForGameEdition(reward, profile.Info?.GameVersion ?? "")) continue;

                // Parts of a weapon or of armour are items of their own, with a parent in the same reward.
                var ids = reward.Items.Select(item => item.Id.ToString()).ToHashSet();
                foreach (var item in reward.Items)
                {
                    if (item.ParentId != null && ids.Contains(item.ParentId)) continue;

                    var id = needsService.KnownItem(item.Template);
                    var amount = item.Upd?.StackObjectsCount ?? 1;
                    totals[id] = totals.GetValueOrDefault(id) +
                                 (NeedsService.IsMoney(item.Template) ? Math.Round(amount * bonus) : amount);
                }
            }

            foreach (var item in NeedsService.Items(totals))
            {
                payload.Rewards.Add(new DetailsReward
                {
                    QuestId = quest.Id, ItemId = item.Id, Amount = item.Amount, OnStart = moment == Started
                });
            }
        }
    }

    /// <summary>What the hideout adds to money from quests. As the server works it out (QuestRewardHelper).</summary>
    private static double MoneyBonus(PmcData profile)
    {
        var percent = profile.Bonuses?.Where(bonus => bonus.Type == BonusType.QuestMoneyReward).Sum(bonus => bonus.Value ?? 0) ?? 0;
        var skill = profile.GetSkillFromProfile(SkillTypes.HideoutManagement)?.Progress ?? 0;
        return percent <= 0 ? 1 : 1 + percent / 100 * (1 + skill / 10000);
    }

    /// <summary>The quest that unlocks each recipe, from all quests, also those that never count.</summary>
    private Dictionary<MongoId, (MongoId Quest, bool OnStart)> Unlocks(List<Quest> quests)
    {
        var unlocks = new Dictionary<MongoId, (MongoId, bool)>();
        foreach (var quest in quests)
        {
            foreach (var moment in new[] { Started, Success })
            {
                if (quest.Rewards == null || !quest.Rewards.TryGetValue(moment, out var rewards)) continue;

                foreach (var reward in rewards ?? [])
                {
                    if (reward.Type != RewardType.ProductionScheme) continue;

                    try
                    {
                        var recipes = rewardHelper.GetRewardProductionMatch(reward, quest.Id);
                        if (recipes.Count == 1) unlocks.TryAdd(recipes[0].Id, (quest.Id, moment == Started));
                    }
                    catch (Exception ex)
                    {
                        Skipped("recipe of quest", quest.Id, ex);
                    }
                }
            }
        }

        return unlocks;
    }

    private void AddCrafts(DetailsPayload payload, PmcData profile,
        Dictionary<MongoId, (MongoId Quest, bool OnStart)> unlocks, HashSet<string> named)
    {
        var unlocked = profile.UnlockedInfo?.UnlockedProductionRecipe ?? [];
        foreach (var recipe in hideoutTable.Production.Recipes)
        {
            try
            {
                var version = profile.Info?.GameVersion ?? "";
                if (recipe.Requirements.Any(r => r.Type == "GameVersion" && r.GameVersions?.Contains(version) == false)) continue;

                // Some recipes ask for a quest without being marked as locked.
                var asked = recipe.Requirements.FirstOrDefault(requirement => requirement.Type == "QuestComplete");
                var craft = new DetailsCraft
                {
                    Product = needsService.KnownItem(recipe.EndProduct),
                    Amount = recipe.Count,
                    Area = (int)recipe.AreaType,
                    Seconds = recipe.ProductionTime,
                    Locked = (recipe.Locked || asked != null) && !unlocked.Contains(recipe.Id)
                };
                if (craft.Locked && unlocks.TryGetValue(recipe.Id, out var unlock) && named.Contains(unlock.Quest))
                {
                    craft.QuestId = unlock.Quest;
                    craft.OnStart = unlock.OnStart;
                }
                else if (craft.Locked && asked?.QuestId is { } quest && named.Contains(quest))
                {
                    craft.QuestId = quest;
                }

                foreach (var requirement in recipe.Requirements)
                {
                    if (requirement.Type == "Area")
                    {
                        craft.Level = requirement.RequiredLevel ?? 0;
                    }
                    else if (requirement.Type is "Item" or "Tool")
                    {
                        Add(craft.Items, needsService.KnownItem(requirement.TemplateId!.Value), requirement.Count ?? 1,
                            requirement.Type == "Tool");
                    }
                    else if (requirement.Type == "Resource")
                    {
                        var id = needsService.KnownItem(requirement.TemplateId!.Value);
                        var full = templateTable.Items[id].Properties?.MaxResource is > 0 and var most ? most : 100;
                        craft.Items.Add(new DetailsItem
                        {
                            Id = id, Amount = 1, Percent = (int)Math.Ceiling(100d * (requirement.Resource ?? 0) / full)
                        });
                    }
                }

                payload.Crafts.Add(craft);
            }
            catch (Exception ex)
            {
                Skipped("recipe", recipe?.Id, ex);
            }
        }
    }

    private static void Add(List<DetailsItem> items, string id, int amount, bool tool)
    {
        var same = items.Find(item => item.Id == id && item.Tool == tool && item.Percent == 0);
        if (same != null)
            same.Amount += amount;
        else
            items.Add(new DetailsItem { Id = id, Amount = amount, Tool = tool });
    }

    private void AddOffers(DetailsPayload payload, PmcData profile, HashSet<string> named)
    {
        foreach (var (traderId, assort) in needsService.Assorts())
        {
            var links = traderId == Traders.FENCE ? null : tradersTable[traderId]?.QuestAssort;
            var children = assort.Items.ToArray().Where(item => item?.ParentId != null).ToLookup(item => item.ParentId!);
            int PartsOf(string id, int depth = 0) =>
                depth > 20 ? 0 : children[id].Sum(item => (item.SlotId == "cartridges" ? 0 : 1) + PartsOf(item.Id, depth + 1));

            foreach (var offer in needsService.OffersOf(traderId, assort))
            {
                try
                {
                    var barter = offer.Price.Any(part => !NeedsService.IsMoney(part.Template));
                    // Fence sells something else every few minutes.
                    if (!barter && traderId == Traders.FENCE) continue;

                    var details = new DetailsOffer
                    {
                        TraderId = traderId, Level = offer.Level, Product = needsService.ProductOf(offer),
                        Parts = PartsOf(offer.Id)
                    };
                    foreach (var parts in offer.Price.GroupBy(part => (part.Template, part.Side, part.Level)))
                    {
                        var totals = new Dictionary<string, double>
                        {
                            [needsService.KnownItem(parts.Key.Template)] = parts.Sum(part => part.Count ?? 0)
                        };
                        details.Price.AddRange(NeedsService.Items(totals).Select(item => new DetailsItem
                        {
                            Id = item.Id, Amount = item.Amount, Side = parts.Key.Side?.ToString(), FromLevel = parts.Key.Level ?? 0
                        }));
                    }

                    if (details.Price.Count == 0) continue;

                    Lock(details, offer.Id, links, profile, named);
                    payload.Offers.Add(details);
                }
                catch (Exception ex)
                {
                    Skipped($"offer of {traderId}", offer.Id, ex);
                }
            }
        }
    }

    private void AddDogtags(DetailsPayload payload)
    {
        foreach (var (id, item) in templateTable.Items)
        {
            if (item.Properties?.DogTagQualities != true) continue;

            // Nothing else in the data tells the side.
            var side = item.Name?.Contains("bear", StringComparison.OrdinalIgnoreCase) == true ? "Bear" :
                item.Name?.Contains("usec", StringComparison.OrdinalIgnoreCase) == true ? "Usec" : null;
            if (side != null) payload.Dogtags[id] = side;
        }
    }

    /// <summary>As the server decides it itself when it leaves out what is locked (AssortHelper).</summary>
    private void Lock(DetailsOffer details, MongoId offerId, Dictionary<string, Dictionary<MongoId, MongoId>>? links,
        PmcData profile, HashSet<string> named)
    {
        if (links == null) return;

        if (links.TryGetValue("achievement", out var achievements) && achievements.TryGetValue(offerId, out var achievement))
        {
            details.Locked = profile.Achievements?.ContainsKey(achievement) != true;
            return;
        }

        foreach (var (moment, statuses) in Moments)
        {
            if (!links.TryGetValue(moment, out var quests) || !quests.TryGetValue(offerId, out var quest)) continue;

            details.Locked = !statuses.Contains(profile.GetQuestStatus(quest))
                             && !sharedAssortUnlockHelper.GetSharingQuests(quest)
                                 .Any(other => statuses.Contains(profile.GetQuestStatus(other)))
                             && !sharedAssortUnlockHelper.GetOfferUnlocks(offerId)
                                 .Any(other => other.Statuses.Contains(profile.GetQuestStatus(other.QuestId)));
            // Failing a quest is nothing to tell anyone to do.
            if (details.Locked && moment != "fail" && named.Contains(quest))
            {
                details.QuestId = quest;
                details.OnStart = moment == "started";
            }

            return;
        }
    }

    private static readonly (string Moment, QuestStatusEnum[] Statuses)[] Moments =
    [
        ("started", [QuestStatusEnum.Started, QuestStatusEnum.AvailableForFinish, QuestStatusEnum.Success]),
        ("success", [QuestStatusEnum.Success]),
        ("fail", [QuestStatusEnum.Fail])
    ];

    private void Skipped(string what, string? id, Exception ex) =>
        logger.Warning($"MoreCheckmarks: skipped {what} {id}: {ex.Message}");
}
