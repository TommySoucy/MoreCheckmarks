using System.Collections.Generic;

namespace MoreCheckmarks.Rules
{
    public static class QuestDistance
    {
        /// <summary>
        /// The number of unfinished quests that stand before <paramref name="questId"/>, all the way down.
        /// A quest missing from <paramref name="unfinished"/> is finished. Null when the number would mislead:
        /// something else blocks the quest or one before it, or one of them is excluded.
        /// </summary>
        public static int? Compute(string questId, IReadOnlyDictionary<string, QuestInput> unfinished,
            ISet<string> excluded)
        {
            if (unfinished.TryGetValue(questId, out var quest) && quest.OtherGate) return null;

            var before = QuestPrerequisites.ComputeAll(questId,
                id => id != null && unfinished.TryGetValue(id, out var other) ? other.Prerequisites : null);
            before.Remove(questId);

            var count = 0;
            foreach (var id in before)
            {
                if (excluded.Contains(id)) return null;
                if (id == null || !unfinished.TryGetValue(id, out var prerequisite)) continue;
                if (prerequisite.OtherGate) return null;
                count++;
            }

            return count;
        }
    }
}
