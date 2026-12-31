#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace MoreCheckmarks;

/// <summary>Which quests a player can never get, although they are in the data of SPT.</summary>
public static class QuestReach
{
    /// <param name="neverOffered">Quests that SPT does not offer to this player.</param>
    /// <param name="waiting">
    /// For each quest that is still locked, the quests it waits for. One entry per condition, and any quest of an
    /// entry is enough for it.
    /// </param>
    /// <returns>Those never offered, and every quest that can only follow one of them.</returns>
    public static HashSet<string> OutOfReach(IEnumerable<string> neverOffered,
        IReadOnlyDictionary<string, List<string[]>> waiting)
    {
        var lost = new HashSet<string>(neverOffered);
        int before;
        do
        {
            before = lost.Count;
            foreach (var (id, needs) in waiting)
            {
                if (needs.Any(targets => targets.Length > 0 && targets.All(lost.Contains))) lost.Add(id);
            }
        } while (lost.Count > before);

        return lost;
    }
}
