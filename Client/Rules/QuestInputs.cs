using System;
using System.Collections.Generic;
using System.Linq;

namespace MoreCheckmarks.Rules
{
    /// <summary>A quest as the game has it, in plain values.</summary>
    public sealed class KnownQuest
    {
        public string Id;

        /// <summary>The game's own word for it, a name of EQuestStatus.</summary>
        public string Status;

        /// <summary>A daily or weekly quest.</summary>
        public bool Repeatable;

        /// <summary>Who gives it. Null when that does not matter, because it is accepted or no need.</summary>
        public string TraderId;

        /// <summary>Null when the game has no name for it.</summary>
        public string Name;

        public bool Story;

        /// <summary>Null when the quest is not a need, so nobody has to read them.</summary>
        public List<ObjectiveInput> Objectives;
    }

    /// <summary>What the server said about quests. Made once per answer.</summary>
    public sealed class ServerQuests
    {
        public static readonly ServerQuests None =
            new ServerQuests(new PayloadQuest[0], new string[0], _ => null, _ => false);

        public readonly Dictionary<string, PayloadQuest> ById = new Dictionary<string, PayloadQuest>(StringComparer.Ordinal);

        /// <summary>The same quests as they count when the game does not know them.</summary>
        public readonly List<QuestInput> Later = new List<QuestInput>();

        public readonly HashSet<string> Excluded;

        private readonly Func<string, string> _nameOf;
        private readonly List<QuestInput> _nameless = new List<QuestInput>();

        public ServerQuests(IEnumerable<PayloadQuest> quests, IEnumerable<string> excluded,
            Func<string, string> nameOf, Func<string, bool> isUsable)
        {
            _nameOf = nameOf;
            Excluded = new HashSet<string>(excluded.Where(id => id != null), StringComparer.Ordinal);
            foreach (var quest in quests)
            {
                if (quest?.Id == null || !ById.TryAdd(quest.Id, quest)) continue;

                var objectives = new List<ObjectiveInput>();
                foreach (var objective in quest.Objectives)
                {
                    if (objective == null || !(QuestInputs.KindOf(objective.Kind) is ObjectiveKind kind)) continue;

                    var input = QuestInputs.Objective(objective.Id, kind, objective.Items, objective.Amount, 0,
                        false, objective.Fir, isUsable);
                    if (input != null) objectives.Add(input);
                }

                var later = QuestInputs.Input(quest.Id, null, quest.Story, NeedTime.Later, objectives, quest);
                Later.Add(later);
                if (quest.HasName) _nameless.Add(later);
            }
        }

        /// <summary>Asks for the names that are still missing. The game may load its texts later.</summary>
        internal void FindNames() => _nameless.RemoveAll(quest => (quest.Name = _nameOf(quest.Id)) != null);
    }

    /// <summary>Puts the quests of the game and of the server together.</summary>
    public static class QuestInputs
    {
        /// <summary>
        /// BTR Driver and Lightkeeper. The player meets them in the raid, so they give their quests although they
        /// stay locked for good.
        /// </summary>
        private static readonly HashSet<string> TradersInRaid = new HashSet<string>(StringComparer.Ordinal)
        {
            "656f0f98d80a697f855d34b1", "638f541a29ffd1183d187f57"
        };

        public static bool IsAccepted(string status) => status is "Started" or "AvailableForFinish";

        /// <summary>When a quest with this status counts. Null when it is not a need.</summary>
        public static NeedTime? TimeOf(string status, bool repeatable)
        {
            switch (status)
            {
                case "Started":
                case "AvailableForFinish":
                    return NeedTime.Now;
                case "Success":
                case "Fail":
                case "MarkedAsFailed":
                case "Expired":
                    return null;
            }

            // Daily and weekly quests count only once they are accepted.
            if (repeatable) return null;

            return status == "AvailableForStart" || status == "FailRestartable" ? NeedTime.Now : NeedTime.Later;
        }

        public static ObjectiveKind? KindOf(string kind)
        {
            switch (kind)
            {
                case "HandoverItem": return ObjectiveKind.Handover;
                case "FindItem": return ObjectiveKind.Find;
                case "LeaveItemAtLocation": return ObjectiveKind.Leave;
                case "PlaceBeacon": return ObjectiveKind.Beacon;
                default: return null;
            }
        }

        /// <summary>Null when the objective asks for nothing that can count.</summary>
        public static ObjectiveInput Objective(string id, ObjectiveKind kind, IEnumerable<string> itemIds,
            double amount, double done, bool finished, bool fir, Func<string, bool> isUsable)
        {
            var usable = itemIds?.Where(item => item != null && isUsable(item)).ToArray();
            if (usable == null || usable.Length == 0 || !(amount > 0)) return null;

            return new ObjectiveInput
            {
                Id = id,
                Kind = kind,
                ItemIds = usable,
                Amount = Whole(Math.Ceiling(amount)),
                Done = Whole(Math.Floor(done)),
                Finished = finished,
                Fir = fir
            };
        }

        private static int Whole(double number) => number >= int.MaxValue ? int.MaxValue : (int)number;

        /// <summary>
        /// The game decides about every quest it knows, also that it is not a need any more. All others come
        /// from the server and are Later.
        /// </summary>
        /// <param name="traders">Every trader the player knows, by id.</param>
        public static List<QuestInput> Merge(IReadOnlyCollection<KnownQuest> known, ServerQuests server,
            IReadOnlyDictionary<string, TraderState> traders)
        {
            server.FindNames();
            var quests = new List<QuestInput>(server.Later.Count + known.Count);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var quest in known)
            {
                if (quest?.Id == null || !ids.Add(quest.Id)) continue;
                if (!(TimeOf(quest.Status, quest.Repeatable) is NeedTime time)) continue;

                server.ById.TryGetValue(quest.Id, out var sent);
                var story = sent?.Story ?? quest.Story;
                var waits = time == NeedTime.Now && !story && WaitsForTrader(quest, traders);
                var input = Input(quest.Id, sent == null || sent.HasName ? quest.Name : null, story,
                    waits ? NeedTime.Later : time, quest.Objectives, sent);
                input.OtherGate |= waits;
                quests.Add(input);
            }

            foreach (var quest in server.Later)
            {
                if (!ids.Contains(quest.Id)) quests.Add(quest);
            }

            return quests;
        }

        /// <summary>
        /// The game calls a quest available as soon as its own conditions are met, also when nobody can accept it
        /// because its trader is still locked. Not for story quests: dialogues hand those out.
        /// </summary>
        private static bool WaitsForTrader(KnownQuest quest, IReadOnlyDictionary<string, TraderState> traders) =>
            !IsAccepted(quest.Status) && quest.TraderId != null && !TradersInRaid.Contains(quest.TraderId) &&
            traders.TryGetValue(quest.TraderId, out var trader) && !trader.Unlocked;

        /// <summary>
        /// Quests that never count: those of the server, and those that can never be completed any more. The
        /// latter would otherwise pass as done where the distance to a later quest is worked out.
        /// </summary>
        public static HashSet<string> Excluded(IEnumerable<KnownQuest> known, ServerQuests server)
        {
            var excluded = new HashSet<string>(server.Excluded, StringComparer.Ordinal);
            foreach (var quest in known)
            {
                if (quest?.Id != null && quest.Status is ("Fail" or "MarkedAsFailed" or "Expired"))
                    excluded.Add(quest.Id);
            }

            return excluded;
        }

        internal static QuestInput Input(string id, string name, bool story, NeedTime time,
            List<ObjectiveInput> objectives, PayloadQuest sent) => new QuestInput
        {
            Id = id,
            Name = name,
            Story = story,
            Time = time,
            Objectives = objectives ?? new List<ObjectiveInput>(),
            Prerequisites = sent?.Prerequisites ?? new List<string>(),
            OtherGate = sent?.OtherGate ?? false,
            HaveToFail = sent?.HaveToFail ?? new List<string>(),
            ExclusiveWith = sent?.ExclusiveWith ?? new List<string>()
        };
    }
}
