using System;
using System.Collections.Generic;
using MoreCheckmarks.Rules;

namespace MoreCheckmarks
{
    /// <summary>
    /// Pure (game-independent) quest-prerequisite graph logic, extracted so it can be unit tested.
    /// </summary>
    public static class QuestPrerequisites
    {
        /// <summary>
        /// Returns the set of all transitive prerequisite quest ids for <paramref name="questId"/>.
        /// Does not include <paramref name="questId"/> itself. Terminates on cycles.
        /// </summary>
        public static HashSet<string> ComputeAll(string questId,
            Dictionary<string, HashSet<string>> directPrereqsByQuest)
        {
            return ComputeAll(questId,
                id => directPrereqsByQuest.TryGetValue(id, out var prereqs) ? prereqs : null);
        }

        /// <summary>
        /// The same walk, asking <paramref name="directPrereqsOf"/> for each quest's direct prerequisites.
        /// It returns null for a quest that has none.
        /// </summary>
        public static HashSet<string> ComputeAll(string questId,
            Func<string, IEnumerable<string>> directPrereqsOf)
        {
            var result = new HashSet<string>();
            var queue = new Queue<string>();

            var directPrereqs = directPrereqsOf(questId);
            if (directPrereqs != null)
            {
                foreach (var prereq in directPrereqs)
                    queue.Enqueue(prereq);
            }

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (result.Contains(current)) continue;

                result.Add(current);

                var prereqs = directPrereqsOf(current);
                if (prereqs != null)
                {
                    foreach (var prereq in prereqs)
                    {
                        if (!result.Contains(prereq))
                            queue.Enqueue(prereq);
                    }
                }
            }

            return result;
        }
    }
}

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
