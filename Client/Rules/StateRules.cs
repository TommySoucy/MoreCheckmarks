using System;

namespace MoreCheckmarks.Rules
{
    /// <param name="All">Now and later together.</param>
    /// <param name="NowMissingFir">How many of the missing ones have to be found in raid.</param>
    /// <param name="Extra">How many are left when every need has its copies. 0 when there are no needs.</param>
    public readonly record struct NeedTotals(long Now, long NowMissing, long All, long AllMissing,
        long NowMissingFir, long AllMissingFir, long Extra);

    /// <summary>Compares what an item is needed for with what the player owns.</summary>
    public static class StateRules
    {
        private struct Amounts
        {
            public long Fir;
            public long Any;

            public long Total => Fir + Any;

            /// <summary>How many are still missing. Copies found in raid are set aside for the needs that ask for them.</summary>
            public long MissingWith(Owned owned) => MissingFirWith(owned) +
                                                    Math.Max(0, Any - (owned.Total - Math.Min(owned.Fir, Fir)));

            public long MissingFirWith(Owned owned) => Math.Max(0, Fir - owned.Fir);

            public bool CoveredBy(Owned owned) => owned.Fir >= Fir && owned.Total - Fir >= Any;

            /// <summary>For a copy that is not found in raid, which can only fill the needs for any copy.</summary>
            public bool AnyCoveredBy(Owned owned)
            {
                var leftoverFir = owned.Fir > Fir ? owned.Fir - Fir : 0;
                return leftoverFir + (owned.Total - owned.Fir) >= Any;
            }
        }

        /// <summary>The state of one copy, from the uses that are set to give a checkmark.</summary>
        public static ItemState ForCopy(ItemUses uses, Owned owned, bool copyIsFir, RuleSettings s)
        {
            Sum(uses, s, false, out var now, out var all);

            if (s.Fir == FirMode.FollowEachNeed && !copyIsFir)
            {
                if (all.Any == 0) return ItemState.None;
                if (!now.AnyCoveredBy(owned)) return ItemState.Now;
                return all.AnyCoveredBy(owned) ? ItemState.Enough : ItemState.Later;
            }

            if (all.Fir == 0 && all.Any == 0) return ItemState.None;
            if (!now.CoveredBy(owned)) return ItemState.Now;
            return all.CoveredBy(owned) ? ItemState.Enough : ItemState.Later;
        }

        /// <summary>Whether there are needs, from uses that are not off, and all of them are covered.</summary>
        public static bool AllCovered(ItemUses uses, Owned owned, RuleSettings s)
        {
            Sum(uses, s, true, out _, out var all);
            return (all.Fir > 0 || all.Any > 0) && all.CoveredBy(owned);
        }

        /// <summary>The amounts that are needed and missing, from uses that are not off.</summary>
        public static NeedTotals Totals(ItemUses uses, Owned owned, RuleSettings s)
        {
            Sum(uses, s, true, out var now, out var all);
            var missing = all.MissingWith(owned);
            var extra = all.Total > 0 && missing == 0 ? owned.Total - all.Total : 0;
            return new NeedTotals(now.Total, now.MissingWith(owned), all.Total, missing,
                now.MissingFirWith(owned), all.MissingFirWith(owned), extra);
        }

        internal static UseMode ModeOf(NeedSource source, RuleSettings s) =>
            source == NeedSource.Quest ? s.Quests : s.Hideout;

        /// <summary>Whether a copy counts towards a need that may ask for found in raid.</summary>
        internal static bool CanFill(bool needsFir, bool copyIsFir, RuleSettings s) =>
            !needsFir || copyIsFir || s.Fir == FirMode.Ignore;

        /// <summary>Adds up the Now needs, and the Now and Later needs together.</summary>
        private static void Sum(ItemUses uses, RuleSettings s, bool withTooltipOnly, out Amounts now,
            out Amounts all)
        {
            now = default;
            all = default;

            foreach (var need in uses.Needs)
            {
                var mode = ModeOf(need.Source, s);
                if (mode == UseMode.Off || (mode == UseMode.TooltipOnly && !withTooltipOnly)) continue;
                if (need.Time == NeedTime.Later && s.LookAhead == LookAhead.NowOnly) continue;

                var fir = need.Fir && s.Fir == FirMode.FollowEachNeed ? need.Amount : 0;
                var any = need.Amount - fir;
                all.Fir += fir;
                all.Any += any;
                if (need.Time != NeedTime.Now) continue;

                now.Fir += fir;
                now.Any += any;
            }
        }
    }
}
