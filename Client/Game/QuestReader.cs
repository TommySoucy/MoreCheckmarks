using System;
using System.Collections.Generic;
using EFT.Quests;
using MoreCheckmarks.Rules;

namespace MoreCheckmarks.Game
{
    /// <summary>Turns the quests of the game into plain values. Decides nothing.</summary>
    internal static class QuestReader
    {
        /// <summary>Adds every quest of the game to <paramref name="known"/>, replacing older ones.</summary>
        public static void Read(QuestController controller, Dictionary<string, KnownQuest> known)
        {
            var quests = controller.Quests;
            for (var i = 0; i < quests.Count; i++)
            {
                string id = null;
                try
                {
                    var quest = quests[i];
                    id = quest?.Id;
                    if (id != null) known[id] = Read(quest, id);
                }
                catch (Exception e)
                {
                    Tracker.LogOnce($"Could not read quest {id}", e);
                }
            }
        }

        internal static KnownQuest Read(Quest quest, string id)
        {
            var template = quest.Template;
            var known = new KnownQuest
            {
                Id = id,
                Status = quest.QuestStatus.ToString(),
                Repeatable = template.TryCast<RepeatableQuestTemplate>() != null
            };
            if (QuestInputs.TimeOf(known.Status, known.Repeatable) == null) return known;

            known.Name = GameItems.Localized(template.NameLocaleKey);
            known.Story = template.IsMainQuest;
            if (!QuestInputs.IsAccepted(known.Status)) known.TraderId = template.TraderId;
            known.Objectives = new List<ObjectiveInput>();
            if (template.Conditions.TryGetValue(EQuestStatus.AvailableForFinish, out var conditions))
                AddObjectives(quest, conditions, known.Objectives, new HashSet<string>(StringComparer.Ordinal));
            return known;
        }

        private static void AddObjectives(Quest quest, Diz.Binding.BindableList<Condition> conditions,
            List<ObjectiveInput> objectives, HashSet<string> seen)
        {
            for (var i = 0; i < conditions.Count; i++)
            {
                var condition = conditions[i];
                if (condition == null || !seen.Add(condition.id.ToString())) continue;

                if (KindOf(condition) is ObjectiveKind kind)
                {
                    var objective = QuestInputs.Objective(condition.id.ToString(), kind,
                        condition.TryCast<ConditionMultipleTargets>()?.target, condition.value,
                        Progress(quest, condition, kind), quest.CompletedConditions.Contains(condition),
                        condition.TryCast<ConditionItem>()?.onlyFoundInRaid ?? false, GameItems.IsUsable);
                    if (objective != null) objectives.Add(objective);
                }

                // Objectives that belong to another one are not in the main list.
                if (condition.ChildConditions != null)
                    AddObjectives(quest, condition.ChildConditions, objectives, seen);
            }
        }

        /// <summary>Null for every objective that is not about items.</summary>
        public static ObjectiveKind? KindOf(Condition condition)
        {
            if (condition.TryCast<ConditionHandoverItem>() != null) return ObjectiveKind.Handover;
            if (condition.TryCast<ConditionFindItem>() != null) return ObjectiveKind.Find;
            if (condition.TryCast<ConditionLeaveItemAtLocation>() != null) return ObjectiveKind.Leave;
            if (condition.TryCast<ConditionPlaceBeacon>() != null) return ObjectiveKind.Beacon;
            return null;
        }

        private static double Progress(Quest quest, Condition condition, ObjectiveKind kind)
        {
            // The game's number holds the items that are owned, and it goes through all of them to get it.
            if (kind == ObjectiveKind.Find) return 0;

            return quest.ProgressCheckers.TryGetValue(condition, out var checker) ? checker.CurrentValue : 0;
        }
    }
}
