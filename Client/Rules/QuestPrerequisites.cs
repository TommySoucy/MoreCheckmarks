using System;
using System.Collections.Generic;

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
