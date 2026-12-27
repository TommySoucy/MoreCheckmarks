using System;
using System.Collections.Generic;

namespace MoreCheckmarks.Rules
{
    /// <summary>Turns quests, hideout levels, crafts and barters into a <see cref="NeedsIndex"/>.</summary>
    public static class NeedsBuilder
    {
        /// <summary>What one quest asks of one item.</summary>
        private sealed class QuestShare
        {
            public QuestInput Quest;
            public long Any;
            public long Fir;
        }

        public static NeedsIndex Build(IEnumerable<QuestInput> quests, IEnumerable<HideoutLevelInput> levels,
            IEnumerable<CraftInput> crafts, IEnumerable<BarterInput> barters, ISet<string> excludedQuestIds)
        {
            var index = new Dictionary<string, ItemUses>(StringComparer.Ordinal);
            AddQuests(index, quests, excludedQuestIds);
            AddLevels(index, levels);
            AddCrafts(index, crafts);
            AddBarters(index, barters);
            return new NeedsIndex(index);
        }

        private static void AddQuests(Dictionary<string, ItemUses> index, IEnumerable<QuestInput> quests,
            ISet<string> excluded)
        {
            var unfinished = new Dictionary<string, QuestInput>(StringComparer.Ordinal);
            foreach (var quest in quests)
            {
                if (quest?.Id != null && !excluded.Contains(quest.Id) && !unfinished.ContainsKey(quest.Id))
                    unfinished.Add(quest.Id, quest);
            }

            // Quests that exclude each other can only be sorted out once all of them are known.
            var shares = new Dictionary<string, List<QuestShare>>(StringComparer.Ordinal);
            foreach (var quest in unfinished.Values)
                AddObjectives(index, shares, quest);

            var steps = new Dictionary<string, int?>(StringComparer.Ordinal);
            foreach (var item in shares)
            {
                DropExclusive(item.Value);
                var needs = UsesOf(index, item.Key).Needs;
                foreach (var share in item.Value)
                {
                    var quest = share.Quest;
                    int? away = null;
                    if (quest.Time == NeedTime.Later && !steps.TryGetValue(quest.Id, out away))
                        steps.Add(quest.Id, away = QuestDistance.Compute(quest.Id, unfinished, excluded));

                    var label = LabelOf(quest);
                    AddNeed(needs, item.Key, share.Any, false, quest.Time, NeedSource.Quest, label, away, quest.Id, null);
                    AddNeed(needs, item.Key, share.Fir, true, quest.Time, NeedSource.Quest, label, away, quest.Id, null);
                }
            }
        }

        private static void AddObjectives(Dictionary<string, ItemUses> index,
            Dictionary<string, List<QuestShare>> shares, QuestInput quest)
        {
            if (quest.Objectives == null) return;

            foreach (var objective in quest.Objectives)
            {
                if (objective == null || objective.Finished) continue;

                var itemIds = DistinctIds(objective.ItemIds);
                if (itemIds.Length == 0) continue;

                long amount = objective.Amount;
                if (objective.Kind != ObjectiveKind.Find)
                    amount -= objective.Done;
                else if (HasSameHandover(quest.Objectives, itemIds, objective.Amount))
                    continue;

                if (amount <= 0) continue;

                if (itemIds.Length > 1)
                {
                    var flexible = new FlexibleNeed
                    {
                        ItemIds = itemIds,
                        Amount = amount,
                        Fir = objective.Fir,
                        Time = quest.Time,
                        Label = LabelOf(quest),
                        QuestId = quest.Id
                    };
                    foreach (var itemId in itemIds)
                        UsesOf(index, itemId).Flexible.Add(flexible);
                    continue;
                }

                if (!shares.TryGetValue(itemIds[0], out var ofItem))
                    shares.Add(itemIds[0], ofItem = new List<QuestShare>());

                // Quests are added one at a time, so this quest's share can only be the last one.
                if (ofItem.Count == 0 || ofItem[ofItem.Count - 1].Quest != quest)
                    ofItem.Add(new QuestShare { Quest = quest });

                var share = ofItem[ofItem.Count - 1];
                if (objective.Fir)
                    share.Fir += amount;
                else
                    share.Any += amount;
            }
        }

        private static string[] DistinctIds(string[] itemIds)
        {
            if (itemIds == null) return Array.Empty<string>();
            if (itemIds.Length == 1 && itemIds[0] != null) return itemIds;

            var distinct = new List<string>(itemIds.Length);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var itemId in itemIds)
            {
                if (itemId != null && seen.Add(itemId))
                    distinct.Add(itemId);
            }

            return distinct.ToArray();
        }

        private static bool HasSameHandover(List<ObjectiveInput> objectives, string[] itemIds, int amount)
        {
            foreach (var other in objectives)
            {
                if (other == null || other.Kind != ObjectiveKind.Handover || other.Amount != amount) continue;

                var otherIds = DistinctIds(other.ItemIds);
                if (otherIds.Length == itemIds.Length && new HashSet<string>(otherIds).SetEquals(itemIds))
                    return true;
            }

            return false;
        }

        /// <summary>Of quests that rule each other out, keeps the one that is Now, then needs the most.</summary>
        private static void DropExclusive(List<QuestShare> shares)
        {
            if (shares.Count < 2 || !shares.Exists(share => share.Quest.ExclusiveWith?.Count > 0)) return;

            shares.Sort((a, b) =>
            {
                var order = a.Quest.Time.CompareTo(b.Quest.Time);
                if (order == 0) order = (b.Any + b.Fir).CompareTo(a.Any + a.Fir);
                return order != 0 ? order : string.CompareOrdinal(a.Quest.Id, b.Quest.Id);
            });

            var kept = 0;
            for (var i = 0; i < shares.Count; i++)
            {
                var quest = shares[i].Quest;
                var excluded = false;
                for (var k = 0; k < kept && !excluded; k++)
                    excluded = Excludes(quest, shares[k].Quest) || Excludes(shares[k].Quest, quest);

                if (!excluded)
                    shares[kept++] = shares[i];
            }

            shares.RemoveRange(kept, shares.Count - kept);
        }

        private static bool Excludes(QuestInput quest, QuestInput other) =>
            quest.ExclusiveWith != null && quest.ExclusiveWith.Contains(other.Id);

        internal static string LabelOf(QuestInput quest)
        {
            if (!string.IsNullOrEmpty(quest.Name)) return quest.Name;
            return quest.Story ? Texts.MainStory : Texts.HiddenQuest;
        }

        private static void AddLevels(Dictionary<string, ItemUses> index, IEnumerable<HideoutLevelInput> levels)
        {
            foreach (var level in levels)
            {
                if (level?.Items == null) continue;

                var steps = level.Level - level.CurrentLevel;
                if (steps <= 0 || (steps == 1 && level.Upgrading)) continue;

                var time = steps == 1 && level.OtherRequirementsMet ? NeedTime.Now : NeedTime.Later;
                var label = level.Label + " " + level.Level;
                foreach (var item in level.Items)
                {
                    if (item?.ItemId == null) continue;

                    AddNeed(UsesOf(index, item.ItemId).Needs, item.ItemId, item.Amount, item.Fir, time,
                        NeedSource.Hideout, label, steps, null, level);
                }
            }
        }

        private static void AddCrafts(Dictionary<string, ItemUses> index, IEnumerable<CraftInput> crafts)
        {
            foreach (var craft in crafts)
            {
                if (craft?.Items == null) continue;

                foreach (var item in Totals(craft.Items))
                {
                    UsesOf(index, item.Key).Crafts.Add(new CraftUse
                    {
                        ProductLabel = craft.ProductLabel,
                        Amount = item.Value,
                        Available = craft.Available
                    });
                }
            }
        }

        private static void AddBarters(Dictionary<string, ItemUses> index, IEnumerable<BarterInput> barters)
        {
            foreach (var barter in barters)
            {
                if (barter?.Items == null) continue;

                foreach (var item in Totals(barter.Items))
                {
                    UsesOf(index, item.Key).Barters.Add(new BarterUse
                    {
                        TraderLabel = barter.TraderLabel,
                        Level = barter.Level,
                        Available = barter.Available
                    });
                }
            }
        }

        /// <summary>The amount of each item in one recipe or offer, which may list an item twice.</summary>
        private static Dictionary<string, int> Totals(List<ItemAmount> items)
        {
            var totals = new Dictionary<string, int>(items.Count, StringComparer.Ordinal);
            foreach (var item in items)
            {
                if (item?.ItemId == null || item.Amount <= 0) continue;

                totals.TryGetValue(item.ItemId, out var total);
                totals[item.ItemId] = total + item.Amount;
            }

            return totals;
        }

        /// <summary>Adds a need, or adds its amount to the one with the same label, time and FiR.</summary>
        private static void AddNeed(List<Need> needs, string itemId, long amount, bool fir, NeedTime time,
            NeedSource source, string label, int? steps, string questId, HideoutLevelInput level)
        {
            if (amount <= 0) return;

            foreach (var need in needs)
            {
                if (need.Time != time || need.Fir != fir || need.Label != label) continue;

                need.Amount += amount;
                if (steps != null && (need.Steps == null || steps < need.Steps))
                {
                    need.Steps = steps;
                    need.QuestId = questId;
                    need.HideoutLevel = level;
                }

                return;
            }

            needs.Add(new Need
            {
                ItemId = itemId,
                Amount = amount,
                Fir = fir,
                Time = time,
                Source = source,
                Label = label,
                Steps = steps,
                QuestId = questId,
                HideoutLevel = level
            });
        }

        private static ItemUses UsesOf(Dictionary<string, ItemUses> index, string itemId)
        {
            if (!index.TryGetValue(itemId, out var uses))
                index.Add(itemId, uses = new ItemUses());
            return uses;
        }
    }
}
