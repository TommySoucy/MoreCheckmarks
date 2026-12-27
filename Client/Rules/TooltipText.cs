using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace MoreCheckmarks.Rules
{
    /// <summary>Writes the tooltip of an item.</summary>
    public static class TooltipText
    {
        /// <summary>How many entries a section or list of the detailed text shows.</summary>
        private const int MaxEntries = 8;

        /// <summary>How many sources the clean text names.</summary>
        private const int MaxNamed = 2;

        internal const string FirColor = "#dd831a";

        /// <summary>The short tooltip. Null when there is nothing to say.</summary>
        public static string Clean(ItemUses uses, Owned owned, bool wishlisted, RuleSettings s) =>
            Write(uses, owned, wishlisted, s, false);

        /// <summary>The tooltip that lists every use. Null when there is nothing to say.</summary>
        public static string Detailed(ItemUses uses, Owned owned, bool wishlisted, RuleSettings s) =>
            Write(uses, owned, wishlisted, s, true);

        /// <summary>What the tooltip of a checkmark says: the game's own text when there is nothing to list.</summary>
        /// <param name="gameSaysNeeded">The game's own text names what it needs the item for, so it is kept.</param>
        public static string ForMark(string gameText, bool gameSaysNeeded, ItemUses uses, Owned owned,
            bool wishlisted, bool keyHeld, RuleSettings s)
        {
            var text = Write(uses, owned, wishlisted, s, keyHeld || s.Tooltip == TooltipMode.Detailed);
            if (text == null) return gameText;
            return gameSaysNeeded && !string.IsNullOrEmpty(gameText) ? gameText + "\n" + text : text;
        }

        /// <summary>What the tooltip of an item says: the game's own text, and every use while the key is held.</summary>
        public static string ForItem(string gameText, ItemUses uses, Owned owned, bool wishlisted, bool keyHeld,
            RuleSettings s)
        {
            var text = keyHeld ? Write(uses, owned, wishlisted, s, true) : null;
            return text == null ? gameText : gameText + "\n" + text;
        }

        private static string Write(ItemUses uses, Owned owned, bool wishlisted, RuleSettings s, bool detailed)
        {
            // Only the detailed text tells needs for found in raid apart from the others of the same source.
            var byFir = detailed && s.Fir == FirMode.FollowEachNeed;

            // These are new lists and needs, so they can be merged and sorted. The ones in the uses are shared.
            var now = NeedsOf(uses, NeedTime.Now, byFir, s);
            var later = NeedsOf(uses, NeedTime.Later, byFir, s);
            var flexible = FlexibleOf(uses, byFir, s);
            var crafts = CraftsOf(uses, s).Count();
            var barters = BartersOf(uses, s).Count();
            var onWishlist = wishlisted && s.Wishlist != UseMode.Off;

            if (now.Count == 0 && later.Count == 0 && flexible.Count == 0 && crafts == 0 &&
                barters == 0 && !onWishlist) return null;

            var text = new StringBuilder();
            AppendOwned(text, Texts.Stash, owned.StashTotal, owned.StashFir);
            if (owned.OnYouTotal > 0)
            {
                text.Append('\n');
                AppendOwned(text, Texts.OnYou, owned.OnYouTotal, owned.OnYouFir);
            }

            if (StateRules.AllCovered(uses, owned, s))
                text.Append('\n').Append(Texts.YouHaveEnough);

            var first = s.WhichWins == WhichWins.HideoutFirst ? NeedSource.Hideout : NeedSource.Quest;
            now.Sort((a, b) => Compare(a, b, first));

            if (detailed)
            {
                later.Sort((a, b) => Compare(a, b, NeedSource.Hideout));
                flexible.Sort(Compare);

                AppendNeeds(text, Texts.Now, now, s);
                AppendNeeds(text, Texts.Later, later, s);
                if (onWishlist) text.Append('\n').Append(Texts.OnWishlist);
                AppendFlexible(text, flexible, s);
                AppendOffers(text, Texts.Crafts, CraftsOf(uses, s), (product, amount) => product + " " + amount);
                AppendOffers(text, Texts.Barters, BartersOf(uses, s),
                    (trader, level) => string.Format(Texts.TraderLevel, trader, level));
            }
            else
            {
                AppendNowSummary(text, now);
                AppendLaterSummary(text, later);
                if (onWishlist) text.Append('\n').Append(Texts.OnWishlist);
                AppendAlso(text, crafts, barters, CountLabels(flexible));
            }

            return text.ToString();
        }

        /// <summary>The needs of one time, as one entry for each source.</summary>
        internal static List<Need> NeedsOf(ItemUses uses, NeedTime time, bool byFir, RuleSettings s)
        {
            var needs = new List<Need>();
            if (time == NeedTime.Later && s.LookAhead == LookAhead.NowOnly) return needs;

            foreach (var need in uses.Needs)
            {
                if (need.Time == time && StateRules.ModeOf(need.Source, s) != UseMode.Off)
                    Merge(needs, need, byFir);
            }

            return needs;
        }

        /// <summary>Adds a copy of a need, or adds its amount to the entry of the same source.</summary>
        private static void Merge(List<Need> needs, Need need, bool byFir)
        {
            foreach (var entry in needs)
            {
                if (entry.Source != need.Source || entry.Label != need.Label || (byFir && entry.Fir != need.Fir))
                    continue;

                entry.Amount += need.Amount;
                if (need.Steps != null && (entry.Steps == null || need.Steps < entry.Steps))
                {
                    entry.Steps = need.Steps;
                    entry.QuestId = need.QuestId;
                    entry.HideoutLevel = need.HideoutLevel;
                }

                return;
            }

            needs.Add(new Need
            {
                Amount = need.Amount,
                Fir = need.Fir,
                Time = need.Time,
                Source = need.Source,
                Label = need.Label,
                Steps = need.Steps,
                QuestId = need.QuestId,
                HideoutLevel = need.HideoutLevel
            });
        }

        /// <summary>The flexible needs, as one entry for each label.</summary>
        private static List<FlexibleNeed> FlexibleOf(ItemUses uses, bool byFir, RuleSettings s)
        {
            var needs = new List<FlexibleNeed>();
            if (s.Quests == UseMode.Off) return needs;

            foreach (var need in uses.Flexible)
            {
                if (need.Time == NeedTime.Now || s.LookAhead == LookAhead.NowAndLater)
                    Merge(needs, need, byFir);
            }

            return needs;
        }

        private static void Merge(List<FlexibleNeed> needs, FlexibleNeed need, bool byFir)
        {
            foreach (var entry in needs)
            {
                if (entry.Label != need.Label || (byFir && entry.Fir != need.Fir)) continue;

                entry.Amount += need.Amount;
                if (need.Time < entry.Time)
                    entry.Time = need.Time;
                return;
            }

            needs.Add(new FlexibleNeed
            {
                Amount = need.Amount,
                Fir = need.Fir,
                Time = need.Time,
                Label = need.Label
            });
        }

        private static int CountLabels(List<FlexibleNeed> needs)
        {
            var labels = new HashSet<string>(StringComparer.Ordinal);
            foreach (var need in needs)
                labels.Add(need.Label);
            return labels.Count;
        }

        /// <summary>The product and amount of each recipe to show.</summary>
        private static IEnumerable<(string Name, int Number)> CraftsOf(ItemUses uses, RuleSettings s)
        {
            if (s.Crafts == UseMode.Off) yield break;

            foreach (var craft in uses.Crafts)
            {
                if (craft.Available || s.LookAhead == LookAhead.NowAndLater)
                    yield return (craft.ProductLabel, craft.Amount);
            }
        }

        /// <summary>The trader and loyalty level of each barter to show.</summary>
        private static IEnumerable<(string Name, int Number)> BartersOf(ItemUses uses, RuleSettings s)
        {
            if (s.Barters == UseMode.Off) yield break;

            foreach (var barter in uses.Barters)
            {
                if (barter.Available || s.LookAhead == LookAhead.NowAndLater)
                    yield return (barter.TraderLabel, barter.Level);
            }
        }

        /// <summary>By source, then how close, then the highest amount, then label.</summary>
        private static int Compare(Need a, Need b, NeedSource first)
        {
            if (a.Source != b.Source) return a.Source == first ? -1 : 1;

            var order = (a.Steps ?? int.MaxValue).CompareTo(b.Steps ?? int.MaxValue);
            if (order == 0) order = b.Amount.CompareTo(a.Amount);
            if (order == 0) order = string.CompareOrdinal(a.Label, b.Label);
            return order != 0 ? order : b.Fir.CompareTo(a.Fir);
        }

        /// <summary>Now before Later, then the highest amount, then label.</summary>
        private static int Compare(FlexibleNeed a, FlexibleNeed b)
        {
            var order = a.Time.CompareTo(b.Time);
            if (order == 0) order = b.Amount.CompareTo(a.Amount);
            if (order == 0) order = string.CompareOrdinal(a.Label, b.Label);
            return order != 0 ? order : b.Fir.CompareTo(a.Fir);
        }

        internal static void AppendOwned(StringBuilder text, string label, long total, long fir)
        {
            text.Append(label).Append(' ').Append(total);
            if (fir > 0)
                text.Append("  ").AppendFormat(Texts.OwnedFoundInRaid, Orange(fir));
        }

        /// <summary>A name from the game or a mod, which must not be read as a tag.</summary>
        internal static string Safe(string name) => name?.Replace('<', '\u2039');

        private static string Orange(long amount) => "<color=" + FirColor + ">" + amount + "</color>";

        private static StringBuilder AppendHeading(StringBuilder text, string heading) =>
            text.Append("\n<b>").Append(heading).Append("</b>");

        private static long Total(List<Need> needs)
        {
            long total = 0;
            foreach (var need in needs)
                total += need.Amount;
            return total;
        }

        /// <summary>The total, and the first sources by name.</summary>
        private static void AppendNowSummary(StringBuilder text, List<Need> needs)
        {
            if (needs.Count == 0) return;

            AppendHeading(text, Texts.Now).Append(' ').Append(Total(needs)).Append("   ");
            for (var i = 0; i < needs.Count && i < MaxNamed; i++)
            {
                if (i > 0) text.Append(", ");
                text.Append(Safe(needs[i].Label));
            }

            if (needs.Count > MaxNamed)
                text.Append(", ").AppendFormat(Texts.More, needs.Count - MaxNamed);
        }

        /// <summary>The total, and how many sources there are.</summary>
        private static void AppendLaterSummary(StringBuilder text, List<Need> needs)
        {
            if (needs.Count == 0) return;

            var upgrades = 0;
            foreach (var need in needs)
            {
                if (need.Source == NeedSource.Hideout)
                    upgrades++;
            }

            AppendHeading(text, Texts.Later).Append(' ').Append(Total(needs)).Append("   ");
            var separator = AppendCount(text, "", upgrades, Texts.OneUpgrade, Texts.Upgrades);
            AppendCount(text, separator, needs.Count - upgrades, Texts.OneQuest, Texts.Quests);
        }

        private static void AppendAlso(StringBuilder text, int crafts, int barters, int flexible)
        {
            if (crafts == 0 && barters == 0 && flexible == 0) return;

            AppendHeading(text, Texts.Also).Append(": ");
            var separator = AppendCount(text, "", crafts, Texts.OneCraft, Texts.CraftCount);
            separator = AppendCount(text, separator, barters, Texts.OneBarter, Texts.BarterCount);
            AppendCount(text, separator, flexible, Texts.OneFlexibleQuest, Texts.FlexibleQuests);
        }

        /// <summary>Adds "N things" unless there are none, and returns what goes before the next one.</summary>
        private static string AppendCount(StringBuilder text, string separator, int count, string one, string many)
        {
            if (count == 0) return separator;

            text.Append(separator);
            if (count == 1)
                text.Append(one);
            else
                text.AppendFormat(many, count);
            return ", ";
        }

        private static void AppendNeeds(StringBuilder text, string heading, List<Need> needs, RuleSettings s)
        {
            if (needs.Count == 0) return;

            AppendHeading(text, heading).Append(' ').Append(Total(needs));
            for (var i = 0; i < needs.Count && i < MaxEntries; i++)
            {
                var need = needs[i];
                AppendNeed(text, need.Label, need.Amount, need.Fir, s);
                if (need.Source == NeedSource.Quest && need.Steps >= 1)
                    AppendCount(text, ", ", need.Steps.Value, Texts.OneQuestAway, Texts.QuestsAway);
            }

            AppendMoreLine(text, needs.Count);
        }

        private static void AppendFlexible(StringBuilder text, List<FlexibleNeed> needs, RuleSettings s)
        {
            if (needs.Count == 0) return;

            AppendHeading(text, Texts.AnyOfSeveral);
            for (var i = 0; i < needs.Count && i < MaxEntries; i++)
                AppendNeed(text, needs[i].Label, needs[i].Amount, needs[i].Fir, s);

            AppendMoreLine(text, needs.Count);
        }

        private static void AppendNeed(StringBuilder text, string label, long amount, bool fir, RuleSettings s)
        {
            text.Append("\n  ").Append(Safe(label)).Append(": ");
            if (fir && s.Fir == FirMode.FollowEachNeed)
                text.AppendFormat(Texts.NeededFoundInRaid, Orange(amount));
            else
                text.Append(amount);
        }

        private static void AppendMoreLine(StringBuilder text, int count)
        {
            if (count > MaxEntries)
                text.Append("\n  ").AppendFormat(Texts.More, count - MaxEntries);
        }

        /// <summary>
        /// Lists crafts or barters, with equal ones as one entry. Those without a name are only counted.
        /// </summary>
        private static void AppendOffers(StringBuilder text, string heading,
            IEnumerable<(string Name, int Number)> offers, Func<string, int, string> format)
        {
            var entries = new List<(string Name, int Number)>();
            var counts = new Dictionary<(string Name, int Number), int>();
            var hidden = 0;
            foreach (var offer in offers)
            {
                hidden++;
                if (string.IsNullOrEmpty(offer.Name)) continue;

                if (!counts.TryGetValue(offer, out var count))
                    entries.Add(offer);
                counts[offer] = count + 1;
            }

            if (hidden == 0) return;

            AppendHeading(text, heading).Append(": ");
            var separator = "";
            for (var i = 0; i < entries.Count && i < MaxEntries; i++)
            {
                var count = counts[entries[i]];
                hidden -= count;
                text.Append(separator).Append(format(Safe(entries[i].Name), entries[i].Number));
                if (count > 1) text.Append(' ').AppendFormat(Texts.Times, count);
                separator = ", ";
            }

            if (hidden > 0)
                text.Append(separator).AppendFormat(Texts.More, hidden);
        }
    }
}
