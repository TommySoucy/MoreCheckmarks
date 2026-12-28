using System;

namespace MoreCheckmarks.Rules
{
    /// <summary>Picks the checkmark of an item.</summary>
    public static class MarkRules
    {
        internal const string Roubles = "5449016a4bdc2d6f028b456f";
        internal const string Dollars = "5696686a4bdc2da3298b456a";
        internal const string Euros = "569668774bdc2da2298b4568";

        /// <param name="ownedOf">The owned counts of another item that a flexible need accepts.</param>
        /// <param name="gameSaysNeeded">The game itself marks this copy for an accepted quest.</param>
        public static Mark Resolve(string itemId, ItemUses uses, Owned owned, Func<string, Owned> ownedOf,
            bool copyIsFir, bool wishlisted, bool gameSaysNeeded, RuleSettings s)
        {
            // Money would always have a checkmark.
            if (itemId == Roubles || itemId == Dollars || itemId == Euros) return Mark.None;

            var onWishlist = wishlisted && s.Wishlist == UseMode.CheckmarkAndTooltip;
            var wishlist = new Mark(true, true, MarkColor.Wishlist);
            if (onWishlist && s.WhichWins == WhichWins.WishlistFirst) return wishlist;

            var state = gameSaysNeeded && s.Quests == UseMode.CheckmarkAndTooltip
                ? ItemState.Now
                : StateRules.ForCopy(uses, owned, copyIsFir, s);

            if (state == ItemState.Now)
                return new Mark(true, true, ColorOf(NeedTime.Now, uses, copyIsFir, gameSaysNeeded, s));
            if (WouldDoForFlexible(itemId, uses, owned, ownedOf, copyIsFir, s))
                return new Mark(true, false, MarkColor.Now);
            if (onWishlist) return wishlist;
            if (state == ItemState.Later)
                return new Mark(true, false, ColorOf(NeedTime.Later, uses, copyIsFir, gameSaysNeeded, s));
            if (state == ItemState.Enough) return new Mark(true, false, MarkColor.Enough);
            if (HasBarter(uses, s)) return new Mark(true, false, MarkColor.Barter);
            if (HasCraft(uses, s)) return new Mark(true, false, MarkColor.Craft);
            return copyIsFir ? new Mark(true, false, MarkColor.FoundInRaid) : Mark.None;
        }

        /// <summary>The colour of an item that is needed now or later.</summary>
        private static MarkColor ColorOf(NeedTime time, ItemUses uses, bool copyIsFir, bool gameSaysNeeded,
            RuleSettings s)
        {
            if (s.Style == MarkStyle.WhenYouNeedIt)
                return time == NeedTime.Now ? MarkColor.Now : MarkColor.Later;

            FindSources(time, uses, copyIsFir, s, out var quest, out var hideout);
            if (time == NeedTime.Now)
                quest |= gameSaysNeeded && s.Quests == UseMode.CheckmarkAndTooltip;
            else if (!quest && !hideout)
                // Later needs for found in raid can set aside the copies that covered a Now need. This copy
                // then has no Later need of its own, and the Now need is what it is kept for.
                FindSources(NeedTime.Now, uses, copyIsFir, s, out quest, out hideout);

            if (quest && hideout)
                return s.WhichWins == WhichWins.HideoutFirst ? MarkColor.Hideout : MarkColor.Quest;
            return hideout ? MarkColor.Hideout : MarkColor.Quest;
        }

        /// <summary>Which sources have a need of this time that the copy can fill.</summary>
        private static void FindSources(NeedTime time, ItemUses uses, bool copyIsFir, RuleSettings s,
            out bool quest, out bool hideout)
        {
            quest = false;
            hideout = false;

            foreach (var need in uses.Needs)
            {
                if (need.Time != time || !StateRules.CanFill(need.Fir, copyIsFir, s) ||
                    StateRules.ModeOf(need.Source, s) != UseMode.CheckmarkAndTooltip) continue;

                if (need.Source == NeedSource.Quest)
                    quest = true;
                else
                    hideout = true;
            }
        }

        private static bool WouldDoForFlexible(string itemId, ItemUses uses, Owned owned,
            Func<string, Owned> ownedOf, bool copyIsFir, RuleSettings s)
        {
            if (s.Quests != UseMode.CheckmarkAndTooltip) return false;

            foreach (var need in uses.Flexible)
            {
                if (need.Time != NeedTime.Now || !StateRules.CanFill(need.Fir, copyIsFir, s)) continue;

                if (!IsCovered(need, itemId, owned, ownedOf, s)) return true;
            }

            return false;
        }

        /// <summary>Whether a current quest that takes any of several items still wants some, for the tooltip.</summary>
        public static bool WouldDoNow(string itemId, ItemUses uses, Owned owned, Func<string, Owned> ownedOf,
            RuleSettings s)
        {
            if (s.Quests == UseMode.Off) return false;

            foreach (var need in uses.Flexible)
            {
                if (need.Time == NeedTime.Now && !IsCovered(need, itemId, owned, ownedOf, s)) return true;
            }

            return false;
        }

        /// <summary>Whether the accepted items are enough together.</summary>
        internal static bool IsCovered(FlexibleNeed need, string itemId, Owned owned, Func<string, Owned> ownedOf,
            RuleSettings s)
        {
            var firOnly = need.Fir && s.Fir == FirMode.FollowEachNeed;
            long have = 0;
            foreach (var accepted in need.ItemIds)
            {
                var counts = accepted == itemId ? owned : ownedOf(accepted);
                have += firOnly ? counts.Fir : counts.Total;
                if (have >= need.Amount) return true;
            }

            return false;
        }

        private static bool HasBarter(ItemUses uses, RuleSettings s)
        {
            if (s.Barters != UseMode.CheckmarkAndTooltip) return false;

            foreach (var barter in uses.Barters)
            {
                if (barter.Available || s.LookAhead == LookAhead.NowAndLater) return true;
            }

            return false;
        }

        private static bool HasCraft(ItemUses uses, RuleSettings s)
        {
            if (s.Crafts != UseMode.CheckmarkAndTooltip) return false;

            foreach (var craft in uses.Crafts)
            {
                if (craft.Available || s.LookAhead == LookAhead.NowAndLater) return true;
            }

            return false;
        }
    }
}
