using System;
using System.Collections.Generic;

namespace MoreCheckmarks.Rules
{
    /// <summary>
    /// Pure (game-independent) quest-prerequisite graph logic, extracted so it can be unit tested.
    /// </summary>
    public static class QuestPrerequisites
    {
        /// <summary>
        /// Returns the set of all transitive prerequisite quest ids for <paramref name="questId"/>.
        /// Includes <paramref name="questId"/> itself only when it is part of a cycle. Terminates on cycles.
        /// </summary>
        /// <param name="directPrereqsOf">The direct prerequisites of a quest, null when it has none.</param>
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
