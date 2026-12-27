using System;
using System.Collections.Generic;

namespace MoreCheckmarks.Rules
{
    /// <summary>Everything the rules of the item page look at.</summary>
    public sealed class PageWorld
    {
        public NeedsIndex Index;

        /// <summary>The quests that are not finished and can count, by id.</summary>
        public IReadOnlyDictionary<string, QuestInput> Quests;

        public ISet<string> ExcludedQuests;

        /// <summary>Null while the server has not answered.</summary>
        public PageDetails Details;

        public bool DetailsFailed;
        public IReadOnlyDictionary<int, int> AreaLevels;
        public IReadOnlyDictionary<string, TraderState> Traders;
        public int PlayerLevel;
        public RuleSettings Settings;

        /// <summary>The game's word for the state of a quest, a name of EQuestStatus. Null when it has none.</summary>
        public Func<string, string> StatusOf;

        public Func<string, Owned> OwnedOf;
        public Func<string, bool> IsUsable;
        public Func<string, bool> IsExamined;

        // Each gives null when there is no name.
        public Func<string, string> ItemName;
        public Func<string, string> TraderName;
        public Func<string, string> SkillName;
        public Func<int, string> AreaName;

        /// <summary>The kind of an item in the handbook, such as "Gear".</summary>
        public Func<string, string> ItemType;
    }

    /// <summary>The answer of the details route, looked up by item. Made once per answer.</summary>
    public sealed class PageDetails
    {
        private static readonly List<DetailsCraft> NoCrafts = new List<DetailsCraft>();
        private static readonly List<DetailsOffer> NoOffers = new List<DetailsOffer>();
        private static readonly List<DetailsReward> NoRewards = new List<DetailsReward>();

        private readonly Dictionary<string, List<DetailsCraft>> _craftsWith = New<DetailsCraft>();
        private readonly Dictionary<string, List<DetailsCraft>> _craftsOf = New<DetailsCraft>();
        private readonly Dictionary<string, List<DetailsOffer>> _bartersWith = New<DetailsOffer>();
        private readonly Dictionary<string, List<DetailsOffer>> _offersOf = New<DetailsOffer>();
        private readonly Dictionary<string, List<DetailsReward>> _rewardsOf = New<DetailsReward>();
        private readonly Dictionary<string, DetailsQuest> _quests =
            new Dictionary<string, DetailsQuest>(StringComparer.Ordinal);

        public PageDetails(DetailsPayload payload)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var craft in payload.Crafts)
            {
                if (craft?.Product == null) continue;

                Add(_craftsOf, craft.Product, craft);
                seen.Clear();
                foreach (var item in craft.Items)
                {
                    if (item?.Id != null && seen.Add(item.Id)) Add(_craftsWith, item.Id, craft);
                }
            }

            foreach (var offer in payload.Offers)
            {
                if (offer?.Product == null || offer.TraderId == null) continue;

                Add(_offersOf, offer.Product, offer);
                seen.Clear();
                foreach (var item in offer.Price)
                {
                    // As in the tooltip, what is only paid with money is no barter, and money is not bartered.
                    if (item?.Id == null || IsMoney(item.Id)) continue;

                    if (seen.Add(item.Id) && IsSide(item, payload.Dogtags.GetValueOrDefault(item.Id, item.Side)))
                        Add(_bartersWith, item.Id, offer);
                    if (item.Side == null) continue;

                    foreach (var dogtag in payload.Dogtags)
                    {
                        if (IsSide(item, dogtag.Value) && seen.Add(dogtag.Key)) Add(_bartersWith, dogtag.Key, offer);
                    }
                }
            }

            foreach (var reward in payload.Rewards)
            {
                if (reward?.ItemId != null && reward.QuestId != null) Add(_rewardsOf, reward.ItemId, reward);
            }

            foreach (var quest in payload.Quests)
            {
                if (quest?.Id != null) _quests.TryAdd(quest.Id, quest);
            }
        }

        private static bool IsSide(DetailsItem item, string side) => item.Side is null or "Any" || item.Side == side;

        public List<DetailsCraft> CraftsWith(string itemId) => _craftsWith.GetValueOrDefault(itemId, NoCrafts);
        public List<DetailsCraft> CraftsOf(string itemId) => _craftsOf.GetValueOrDefault(itemId, NoCrafts);
        public List<DetailsOffer> BartersWith(string itemId) => _bartersWith.GetValueOrDefault(itemId, NoOffers);
        public List<DetailsOffer> OffersOf(string itemId) => _offersOf.GetValueOrDefault(itemId, NoOffers);
        public List<DetailsReward> RewardsOf(string itemId) => _rewardsOf.GetValueOrDefault(itemId, NoRewards);

        /// <summary>Null for quests without a name, and for finished ones.</summary>
        public DetailsQuest Quest(string questId) => questId == null ? null : _quests.GetValueOrDefault(questId);

        public static bool IsMoney(string itemId) =>
            itemId is MarkRules.Roubles or MarkRules.Dollars or MarkRules.Euros;

        public static bool IsBarter(DetailsOffer offer) => offer.Price.Exists(item => !IsMoney(item?.Id));

        private static Dictionary<string, List<T>> New<T>() => new Dictionary<string, List<T>>(StringComparer.Ordinal);

        private static void Add<T>(Dictionary<string, List<T>> lists, string key, T value)
        {
            if (!lists.TryGetValue(key, out var list)) lists.Add(key, list = new List<T>());
            list.Add(value);
        }
    }
}
