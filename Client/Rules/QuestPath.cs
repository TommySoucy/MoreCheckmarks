using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MoreCheckmarks.Rules
{
    /// <summary>What stands between the player and a quest or a hideout level.</summary>
    public static class QuestPath
    {
        /// <param name="Before">The unfinished quests before it, in an order in which they can be done.</param>
        /// <param name="Reasons">What else is in the way, of it or of a quest before it. Each once.</param>
        public readonly record struct Way(List<string> Before, List<string> Reasons)
        {
            public int Length => Before.Count + Reasons.Count;
        }

        public static Way To(string questId, PageWorld world)
        {
            var before = Before(questId, world.Quests);
            var reasons = new Reasons();
            AddReasons(reasons, questId, world);
            foreach (var id in before) AddReasons(reasons, id, world);
            return new Way(before, reasons.Told());
        }

        /// <summary>A quest missing from <paramref name="unfinished"/> is finished.</summary>
        public static List<string> Before(string questId, IReadOnlyDictionary<string, QuestInput> unfinished)
        {
            var before = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal) { questId };

            void Visit(string id)
            {
                if (!unfinished.TryGetValue(id, out var quest) || quest.Prerequisites == null) return;

                foreach (var prerequisite in quest.Prerequisites)
                {
                    if (quest.HaveToFail.Contains(prerequisite)) continue;
                    if (prerequisite == null || !unfinished.ContainsKey(prerequisite) || !seen.Add(prerequisite)) continue;

                    Visit(prerequisite);
                    before.Add(prerequisite);
                }
            }

            // Once it can be accepted, nothing is before it, whatever the server said earlier.
            if (unfinished.TryGetValue(questId, out var last) && last.Time == NeedTime.Later) Visit(questId);
            return before;
        }

        /// <summary>The quests before one, and that one at the end. Hidden steps in a row are one step.</summary>
        public static List<ChainStep> Chain(string questId, PageWorld world)
        {
            var steps = new List<ChainStep>();
            var hidden = false;
            var before = Before(questId, world.Quests);
            before.Add(questId);
            foreach (var id in before)
            {
                if (!world.Quests.TryGetValue(id, out var quest)) continue;

                var found = new Reasons();
                AddReasons(found, id, world);
                var reasons = found.Told();
                var title = TooltipText.Safe(NeedsBuilder.LabelOf(quest));
                var nameless = string.IsNullOrEmpty(quest.Name);
                if (nameless && hidden && steps[steps.Count - 1].Title == title)
                {
                    var last = steps[steps.Count - 1];
                    if (last.Note.Length == 0) last.Note = string.Join(", ", reasons);
                    continue;
                }

                hidden = nameless;
                steps.Add(new ChainStep
                {
                    Title = title,
                    Note = quest.Time == NeedTime.Now ? NowText(id, world) : string.Join(", ", reasons),
                    State = id == questId ? ChainState.Last :
                        quest.Time == NeedTime.Now ? ChainState.Ready : ChainState.Blocked
                });
            }

            return steps;
        }

        /// <summary>How far an accepted quest, or one that can be accepted, is.</summary>
        public static string NowText(string questId, PageWorld world) =>
            world.StatusOf(questId) is "Started" or "AvailableForFinish" ? Texts.Accepted : Texts.ReadyToAccept;

        /// <summary>Adds what blocks this quest itself, besides other quests.</summary>
        private static void AddReasons(Reasons reasons, string questId, PageWorld world)
        {
            if (!world.Quests.TryGetValue(questId, out var quest) || quest.Time == NeedTime.Now) return;

            var details = string.IsNullOrEmpty(quest.Name) ? null : world.Details?.Quest(questId);
            if (details != null)
            {
                foreach (var gate in details.Gates)
                {
                    if (gate != null && !IsMet(gate, world)) reasons.Add(gate, world);
                }

                // The game's data does not name this one.
                if (details.TraderId != null && world.Traders.TryGetValue(details.TraderId, out var trader) && !trader.Unlocked)
                    reasons.Add(new Gate { Kind = Gate.Unlock, Target = details.TraderId }, world);
            }
            else if (quest.OtherGate || quest.HaveToFail.Count > 0)
            {
                // Without the answer of the server, all that is known is that something blocks it.
                reasons.Add(quest.Story ? Texts.WaitsOnStory : Texts.NotOpenYet);
            }

            if (world.StatusOf(questId) == "AvailableAfter") reasons.Add(Texts.OpensLater);
            if (quest.Prerequisites != null && quest.Prerequisites.Exists(world.ExcludedQuests.Contains))
                reasons.Add(Texts.DeadEnd);
        }

        /// <summary>Each once, and of several levels of the same thing only the highest.</summary>
        private sealed class Reasons
        {
            private readonly Dictionary<(string Kind, string Target), (int Place, double Value)> _gates =
                new Dictionary<(string Kind, string Target), (int Place, double Value)>();

            public readonly List<string> Texts = new List<string>();

            /// <summary>"Not open yet" is only worth telling when nothing else is known.</summary>
            public List<string> Told()
            {
                if (Texts.Count > 1) Texts.Remove(Rules.Texts.NotOpenYet);
                return Texts;
            }

            public void Add(Gate gate, PageWorld world)
            {
                var key = (gate.Kind, gate.Target);
                var text = TextOf(gate, world);
                var value = ValueOf(gate, world);
                if (!_gates.TryGetValue(key, out var known))
                {
                    if (Texts.Contains(text)) return;

                    _gates.Add(key, (Texts.Count, value));
                    Texts.Add(text);
                }
                else if (value > known.Value)
                {
                    _gates[key] = (known.Place, value);
                    Texts[known.Place] = text;
                }
            }

            public void Add(string text)
            {
                if (!Texts.Contains(text)) Texts.Add(text);
            }
        }

        private static bool IsMet(Gate gate, PageWorld world)
        {
            TraderState trader = default;
            if (gate.Target != null) world.Traders.TryGetValue(gate.Target, out trader);
            switch (gate.Kind)
            {
                case Gate.PlayerLevel: return world.PlayerLevel >= gate.Value;
                case Gate.Loyalty: return trader.LoyaltyLevel >= gate.Value;
                case Gate.Standing: return trader.Standing >= gate.Value;
                case Gate.MoreQuests: return ValueOf(gate, world) <= 0;
                case Gate.Failed: return world.StatusOf(gate.Target) is "Fail" or "MarkedAsFailed";
                default: return false;
            }
        }

        /// <summary>The server answered some time ago, and quests that count may be done since.</summary>
        private static double ValueOf(Gate gate, PageWorld world) =>
            gate.Value - (gate.Counting?.Count(quest => world.StatusOf(quest) == "Success") ?? 0);

        public static string TextOf(Gate gate, PageWorld world)
        {
            var number = ValueOf(gate, world).ToString("0.##", CultureInfo.InvariantCulture);
            switch (gate.Kind)
            {
                case Gate.PlayerLevel: return string.Format(Texts.NeedsLevel, number);
                case Gate.Loyalty: return string.Format(Texts.NeedsLoyalty, Trader(gate, world), number);
                case Gate.Standing: return string.Format(Texts.NeedsStanding, Trader(gate, world), number);
                case Gate.Unlock: return string.Format(Texts.NeedsTrader, Trader(gate, world));
                case Gate.MoreQuests:
                    return string.Format(number == "1" ? Texts.NeedsOneQuest : Texts.NeedsQuests, Trader(gate, world), number);
                case Gate.Failed:
                    // One that is over, or has no name, is nothing to tell.
                    return world.Quests.TryGetValue(gate.Target ?? "", out var rival) && !string.IsNullOrEmpty(rival.Name)
                        ? string.Format(Texts.NeedsFail, TooltipText.Safe(rival.Name))
                        : Texts.NotOpenYet;
                case Gate.Area:
                    return string.Format(Texts.NeedsNumber, TooltipText.Safe(
                        int.TryParse(gate.Target, out var area) ? world.AreaName(area) ?? Texts.Hideout : Texts.Hideout), number);
                case Gate.Skill:
                    return string.Format(Texts.NeedsSkill,
                        TooltipText.Safe(world.SkillName(gate.Target) ?? gate.Target), number);
                case Gate.Story: return Texts.WaitsOnStory;
                default: return Texts.NotOpenYet;
            }
        }

        private static string Trader(Gate gate, PageWorld world) =>
            TooltipText.Safe(world.TraderName(gate.Target) ?? gate.Target);
    }
}
