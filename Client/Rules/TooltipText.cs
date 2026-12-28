using System;
using System.Collections.Generic;
using System.Globalization;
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

        private const string DimColor = "#949DA0";
        private const string Small = "<size=88%>";
        private const string EndSize = "</size>";
        private const string EndColor = "</color>";

        /// <summary>An empty line of half the height.</summary>
        private const string Gap = "<size=50%> </size>";

        /// <summary>The short tooltip. Null when there is nothing to say.</summary>
        /// <param name="wouldDo">A current quest that takes any of several items is still open for this one.</param>
        public static string Clean(ItemUses uses, Owned owned, bool wishlisted, bool wouldDo, RuleSettings s) =>
            Write(uses, owned, wishlisted, wouldDo, s, false);

        /// <summary>The tooltip that lists every use. Null when there is nothing to say.</summary>
        public static string Detailed(ItemUses uses, Owned owned, bool wishlisted, RuleSettings s) =>
            Write(uses, owned, wishlisted, false, s, true);

        /// <summary>What the tooltip of a checkmark says: the game's own text when there is nothing to list.</summary>
        /// <param name="gameSaysNeeded">The game's own text names what it needs the item for, so it is kept.</param>
        /// <param name="wouldDo">As for the short tooltip.</param>
        public static string ForMark(string gameText, bool gameSaysNeeded, ItemUses uses, Owned owned,
            bool wishlisted, bool wouldDo, bool keyHeld, RuleSettings s)
        {
            var text = Write(uses, owned, wishlisted, wouldDo, s, keyHeld || s.Tooltip == TooltipMode.Detailed);
            if (text == null) return gameText;
            return gameSaysNeeded && !string.IsNullOrEmpty(gameText) ? gameText + "\n" + text : text;
        }

        /// <summary>
        /// What the tooltip of an item says: the game's own text and how many are missing or extra, or every use
        /// while the key is held. Without the key this runs for every item under the mouse, so it makes no lists.
        /// </summary>
        public static string ForItem(string gameText, string itemId, ItemUses uses, Owned owned, bool wishlisted,
            bool keyHeld, RuleSettings s)
        {
            if (keyHeld)
            {
                var all = Write(uses, owned, wishlisted, false, s, true);
                return all == null ? gameText : gameText + "\n" + all;
            }

            // Money would always have a number.
            if (uses.Needs.Count == 0 || PageDetails.IsMoney(itemId)) return gameText;

            var totals = StateRules.Totals(uses, owned, s);
            if (totals.All == 0) return gameText;

            var text = new StringBuilder(gameText).Append('\n');
            AppendHeadline(text, totals, s, false);
            return text.ToString();
        }

        private static string Write(ItemUses uses, Owned owned, bool wishlisted, bool wouldDo, RuleSettings s,
            bool detailed)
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

            var first = s.WhichWins == WhichWins.HideoutFirst ? NeedSource.Hideout : NeedSource.Quest;
            var totals = StateRules.Totals(uses, owned, s);
            var text = new StringBuilder();
            if (detailed)
            {
                now.Sort((a, b) => Compare(a, b, first));
                later.Sort((a, b) => Compare(a, b, NeedSource.Hideout));
                flexible.Sort(Compare);

                AppendHeadline(text, totals, s, true);
                AppendOwnedLines(text, owned, totals.All > 0);
                AppendNeeds(text, Texts.Now, now, s);
                AppendNeeds(text, Texts.Later, later, s);
                if (onWishlist) NewLine(NewLine(text).Append(Gap)).Append(Texts.OnWishlist);
                AppendFlexible(text, flexible, s);
                if (crafts > 0 || barters > 0) NewLine(text).Append(Gap);
                AppendOffers(text, Texts.Crafts, CraftsOf(uses, s), (product, amount) => product + " " + amount);
                AppendOffers(text, Texts.Barters, BartersOf(uses, s),
                    (trader, level) => string.Format(Texts.TraderLevel, trader, level));
            }
            else if (totals.All > 0)
            {
                AppendHeadline(text, totals, s, true);
                AppendReasons(text, uses, totals, first, wouldDo, s);
                NewLine(text).Append(Gap);
                AppendMoreLater(text, uses, totals, s);
                if (onWishlist) NewLine(text).Append(Texts.OnWishlist);
                AppendOwnedLines(text, owned, true);
                if (crafts > 0 || barters > 0 || flexible.Count > 0)
                {
                    BeginSmall(NewLine(text));
                    AppendCounts(text, crafts, barters, CountLabels(flexible));
                    EndSmall(text);
                }
            }
            else
            {
                AppendOwnedLines(text, owned, false);
                if (onWishlist) NewLine(text).Append(Texts.OnWishlist);
                if (crafts > 0 || barters > 0 || flexible.Count > 0)
                {
                    NewLine(text).Append("<b>").Append(Texts.Also).Append("</b>: ");
                    AppendCounts(text, crafts, barters, CountLabels(flexible));
                }
            }

            return text.ToString();
        }

        /// <summary>
        /// How many are missing or extra. Nothing when no quest and no hideout level needs the item.
        /// </summary>
        /// <param name="big">False for the line under the name of an item.</param>
        private static void AppendHeadline(StringBuilder text, NeedTotals totals, RuleSettings s, bool big)
        {
            if (totals.All == 0) return;

            string words, color;
            long missing = 0, fir = 0;
            if (totals.NowMissing > 0)
            {
                (missing, fir) = (totals.NowMissing, totals.NowMissingFir);
                (words, color) = (string.Format(Texts.Missing, Full(missing)), s.NowColor);
            }
            else if (totals.AllMissing > 0)
            {
                (missing, fir) = (totals.AllMissing, totals.AllMissingFir);
                (words, color) = (string.Format(Texts.MissingLater, Full(missing)), s.LaterColor);
            }
            else
            {
                words = totals.Extra > 0 ? string.Format(Texts.Extra, Full(totals.Extra)) : Texts.YouHaveEnough;
                color = s.EnoughColor;
            }

            text.Append("<b>").Append(big ? "<size=150%>" : "").Append("<color=").Append(color).Append('>')
                .Append(words).Append(EndColor).Append(big ? EndSize : "").Append("</b>");
            if (fir > 0)
                text.Append(", ").Append(Orange(Whole(fir == missing
                    ? Texts.FoundInRaid
                    : string.Format(Texts.SomeFoundInRaid, Full(fir)))));
        }

        /// <summary>Below the big line of the short tooltip: what it is about.</summary>
        private static void AppendReasons(StringBuilder text, ItemUses uses, NeedTotals totals, NeedSource first,
            bool wouldDo, RuleSettings s)
        {
            if (totals.NowMissing > 0)
            {
                var needs = MissingOf(uses, NeedTime.Now, totals.NowMissing, totals.NowMissingFir, s);
                needs.Sort((a, b) => Compare(a, b, first));
                AppendNames(NewLine(text), needs);
            }
            else if (totals.AllMissing > 0)
                AppendSources(NewLine(text), MissingOf(uses, NeedTime.Later, totals.AllMissing, totals.AllMissingFir, s));
            else if (wouldDo)
                NewLine(text).Append(Texts.WouldDoNow); // or the player sells what that quest takes
            else if (totals.Extra > 0)
                NewLine(text).Append(s.LookAhead == LookAhead.NowOnly ? Texts.EnoughNow : Texts.EnoughForAll);
        }

        /// <summary>What is missing later on top of what is missing now.</summary>
        private static void AppendMoreLater(StringBuilder text, ItemUses uses, NeedTotals totals, RuleSettings s)
        {
            var more = totals.AllMissing - totals.NowMissing;
            if (totals.NowMissing == 0 || more == 0) return;

            var needs = MissingOf(uses, NeedTime.Later, more, totals.AllMissingFir - totals.NowMissingFir, s);
            NewLine(text).Append("<color=").Append(s.LaterColor).Append('>')
                .AppendFormat(Texts.MoreLater, Full(more)).Append(EndColor).Append(' ')
                .Append(Dim(string.Format(Texts.ForUses, AppendSources(new StringBuilder(), needs))));
        }

        /// <summary>
        /// The needs that copies are missing for, as one entry for each source. When all of the missing ones have to
        /// be found in raid, or none, the needs of the other kind have what they ask for.
        /// </summary>
        private static List<Need> MissingOf(ItemUses uses, NeedTime time, long missing, long fir, RuleSettings s)
        {
            if (s.Fir == FirMode.FollowEachNeed && (fir == 0 || fir == missing))
            {
                var needs = NeedsOf(uses, time, false, s, fir > 0);
                // Later needs can take the found in raid copies that covered a need of now. None of them is it then.
                if (needs.Count > 0) return needs;
            }

            return NeedsOf(uses, time, false, s);
        }

        /// <summary>The needs of one time, as one entry for each source.</summary>
        /// <param name="onlyFir">Only those for found in raid, or only the others. Null for all.</param>
        internal static List<Need> NeedsOf(ItemUses uses, NeedTime time, bool byFir, RuleSettings s,
            bool? onlyFir = null)
        {
            var needs = new List<Need>();
            if (time == NeedTime.Later && s.LookAhead == LookAhead.NowOnly) return needs;

            foreach (var need in uses.Needs)
            {
                if (need.Time == time && StateRules.ModeOf(need.Source, s) != UseMode.Off &&
                    (onlyFir == null || need.Fir == onlyFir))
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

        private static void AppendOwnedLines(StringBuilder text, Owned owned, bool small)
        {
            AppendOwnedLine(text, Texts.Stash, owned.StashTotal, owned.StashFir, small);
            if (owned.OnYouTotal > 0) AppendOwnedLine(text, Texts.OnYou, owned.OnYouTotal, owned.OnYouFir, small);
        }

        private static void AppendOwnedLine(StringBuilder text, string label, long total, long fir, bool small)
        {
            if (text.Length > 0) NewLine(text);
            if (small) BeginSmall(text);
            AppendOwned(text, label, total, fir);
            if (small) EndSmall(text);
        }

        internal static void AppendOwned(StringBuilder text, string label, long total, long fir)
        {
            text.Append(label).Append(' ').Append(Full(total));
            if (fir > 0)
                text.Append("  ").AppendFormat(Texts.OwnedFoundInRaid, Orange(Full(fir)));
        }

        /// <summary>A name from the game or a mod, which must not be read as a tag.</summary>
        internal static string Safe(string name) => name?.Replace('<', '\u2039');

        private static string Orange(string words) => "<color=" + FirColor + ">" + words + EndColor;

        private static string Dim(string words) => "<color=" + DimColor + ">" + words + EndColor;

        /// <summary>Words that stay on one line.</summary>
        private static string Whole(string words) => "<nobr>" + words + "</nobr>";

        private static string Full(long number) => number.ToString("N0", CultureInfo.InvariantCulture);

        private static StringBuilder NewLine(StringBuilder text) => text.Append('\n');

        private static StringBuilder BeginSmall(StringBuilder text) =>
            text.Append(Small).Append("<color=").Append(DimColor).Append('>');

        private static void EndSmall(StringBuilder text) => text.Append(EndColor).Append(EndSize);

        /// <summary>
        /// A line with a number at the right edge. The number is a line of its own, drawn at the same height. The
        /// margin keeps a long name out of its way, and makes the tooltip wide enough for both.
        /// </summary>
        private static void AppendRow(StringBuilder text, string left, string right, bool bold = false)
        {
            var margin = Math.Max(3, 2 + right.Length / 2);
            NewLine(text).Append("<margin-right=").Append(margin).Append("em>").Append(bold ? "<b>" : "").Append(left)
                .Append(bold ? "</b>" : "").Append("</margin><line-height=0>\n<align=right>").Append(bold ? "<b>" : "")
                .Append(right).Append(bold ? "</b>" : "").Append("</align></line-height>");
        }

        private static long Total(List<Need> needs)
        {
            long total = 0;
            foreach (var need in needs)
                total += need.Amount;
            return total;
        }

        /// <summary>The first sources by name.</summary>
        private static void AppendNames(StringBuilder text, List<Need> needs)
        {
            for (var i = 0; i < needs.Count && i < MaxNamed; i++)
            {
                if (i > 0) text.Append(", ");
                text.Append(Safe(needs[i].Label));
            }

            if (needs.Count > MaxNamed)
                text.Append(", ").Append(Whole(string.Format(Texts.More, needs.Count - MaxNamed)));
        }

        /// <summary>How many sources there are.</summary>
        private static StringBuilder AppendSources(StringBuilder text, List<Need> needs)
        {
            var upgrades = 0;
            foreach (var need in needs)
            {
                if (need.Source == NeedSource.Hideout)
                    upgrades++;
            }

            var separator = AppendCount(text, "", upgrades, Texts.OneUpgrade, Texts.Upgrades);
            AppendCount(text, separator, needs.Count - upgrades, Texts.OneQuest, Texts.Quests);
            return text;
        }

        private static void AppendCounts(StringBuilder text, int crafts, int barters, int flexible)
        {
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

            NewLine(text).Append(Gap);
            AppendRow(text, heading, Full(Total(needs)), true);
            for (var i = 0; i < needs.Count && i < MaxEntries; i++)
            {
                var need = needs[i];
                var steps = new StringBuilder();
                if (need.Source == NeedSource.Quest && need.Steps >= 1)
                    AppendCount(steps, "", need.Steps.Value, Texts.OneQuestAway, Texts.QuestsAway);
                AppendNeed(text, need.Label, need.Amount, need.Fir, steps.ToString(), s);
            }

            AppendMoreLine(text, needs.Count);
        }

        private static void AppendFlexible(StringBuilder text, List<FlexibleNeed> needs, RuleSettings s)
        {
            if (needs.Count == 0) return;

            NewLine(NewLine(text).Append(Gap)).Append("<b>").Append(Texts.AnyOfSeveral).Append("</b>");
            for (var i = 0; i < needs.Count && i < MaxEntries; i++)
                AppendNeed(text, needs[i].Label, needs[i].Amount, needs[i].Fir, "", s);

            AppendMoreLine(text, needs.Count);
        }

        private static void AppendNeed(StringBuilder text, string label, long amount, bool fir, string steps,
            RuleSettings s)
        {
            var left = Safe(label);
            if (fir && s.Fir == FirMode.FollowEachNeed) left += ", " + Orange(Whole(Texts.FoundInRaid));
            if (steps.Length > 0) left += ", " + Dim(Whole(steps));
            AppendRow(text, left, Full(amount));
        }

        private static void AppendMoreLine(StringBuilder text, int count)
        {
            if (count > MaxEntries)
                NewLine(text).Append(Dim(string.Format(Texts.More, count - MaxEntries)));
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

            NewLine(text).Append(Small).Append("<b>").Append(heading).Append("</b> ")
                .Append("<color=").Append(DimColor).Append('>');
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
            EndSmall(text);
        }
    }
}
