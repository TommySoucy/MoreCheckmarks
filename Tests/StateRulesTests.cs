using System.Linq;
using MoreCheckmarks.Rules;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public class StateRulesTests
    {
        private static Need Quest(long amount, bool fir = false, NeedTime time = NeedTime.Now) =>
            new Need { ItemId = "bolt", Amount = amount, Fir = fir, Time = time, Source = NeedSource.Quest };

        private static Need Hideout(long amount, bool fir = false, NeedTime time = NeedTime.Now) =>
            new Need { ItemId = "bolt", Amount = amount, Fir = fir, Time = time, Source = NeedSource.Hideout };

        private static ItemUses Uses(params Need[] needs) => new ItemUses { Needs = needs.ToList() };

        private static Owned Stash(long fir, long notFir) => new Owned(fir, fir + notFir, 0, 0);

        private static ItemState State(ItemUses uses, Owned owned, bool copyIsFir, RuleSettings settings = null) =>
            StateRules.ForCopy(uses, owned, copyIsFir, settings ?? new RuleSettings());

        private static bool Covered(ItemUses uses, Owned owned, RuleSettings settings = null) =>
            StateRules.AllCovered(uses, owned, settings ?? new RuleSettings());

        [Fact]
        public void DefaultsAreTheSpecDefaults()
        {
            var s = new RuleSettings();

            Assert.Equal(MarkStyle.WhenYouNeedIt, s.Style);
            Assert.Equal(TooltipMode.Clean, s.Tooltip);
            Assert.Equal(LookAhead.NowAndLater, s.LookAhead);
            Assert.Equal(FirMode.FollowEachNeed, s.Fir);
            Assert.Equal(WhichWins.QuestsFirst, s.WhichWins);
            Assert.Equal(UseMode.CheckmarkAndTooltip, s.Quests);
            Assert.Equal(UseMode.CheckmarkAndTooltip, s.Hideout);
            Assert.Equal(UseMode.CheckmarkAndTooltip, s.Wishlist);
            Assert.Equal(UseMode.TooltipOnly, s.Crafts);
            Assert.Equal(UseMode.TooltipOnly, s.Barters);
        }

        [Fact]
        public void OwnedAddsStashAndCarried()
        {
            var owned = new Owned(1, 3, 2, 7);

            Assert.Equal(3, owned.Fir);
            Assert.Equal(10, owned.Total);
            Assert.Equal(ItemState.Enough, State(Uses(Quest(10)), owned, false));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void NowThenLaterThenEnough(bool copyIsFir)
        {
            var now = Uses(Quest(5));
            var both = Uses(Quest(5), Quest(3, time: NeedTime.Later));

            Assert.Equal(ItemState.Now, State(now, Stash(4, 0), copyIsFir));
            Assert.Equal(ItemState.Later, State(both, Stash(5, 0), copyIsFir));
            Assert.Equal(ItemState.Enough, State(both, Stash(5, 3), copyIsFir));
        }

        [Fact]
        public void NoUsesIsNone()
        {
            Assert.Equal(ItemState.None, State(ItemUses.None, Stash(0, 0), true));
            Assert.False(Covered(ItemUses.None, Stash(9, 9)));
        }

        [Theory]
        [InlineData(true, ItemState.Now)]
        [InlineData(false, ItemState.None)]
        public void FirNeedOnlyTakesFirCopies(bool copyIsFir, ItemState expected)
        {
            Assert.Equal(expected, State(Uses(Quest(5, fir: true)), Stash(0, 9), copyIsFir));
        }

        [Theory]
        [InlineData(0, ItemState.Now)]
        [InlineData(3, ItemState.Enough)]
        public void FirCopiesAreSetAsideFirst(long notFir, ItemState expected)
        {
            var uses = Uses(Quest(5, fir: true), Hideout(3));

            Assert.Equal(expected, State(uses, Stash(5, notFir), false));
            Assert.Equal(notFir == 3, Covered(uses, Stash(5, notFir)));
        }

        [Fact]
        public void LeftoverFirCopiesCoverOtherNeeds()
        {
            Assert.Equal(ItemState.Enough, State(Uses(Quest(5, fir: true), Hideout(3)), Stash(8, 0), false));
        }

        [Fact]
        public void IgnoringFirCountsEveryCopy()
        {
            var settings = new RuleSettings { Fir = FirMode.Ignore };

            Assert.Equal(ItemState.Enough, State(Uses(Quest(5, fir: true)), Stash(0, 5), false, settings));
            Assert.Equal(ItemState.Now, State(Uses(Quest(5, fir: true)), Stash(0, 4), false, settings));
            Assert.True(Covered(Uses(Quest(5, fir: true)), Stash(0, 5), settings));
        }

        [Fact]
        public void NowOnlyForgetsLaterNeeds()
        {
            var settings = new RuleSettings { LookAhead = LookAhead.NowOnly };
            var later = Uses(Quest(5, time: NeedTime.Later));

            Assert.Equal(ItemState.None, State(later, Stash(0, 0), false, settings));
            Assert.False(Covered(later, Stash(9, 9), settings));
            Assert.Equal(ItemState.Enough,
                State(Uses(Quest(5), Quest(3, time: NeedTime.Later)), Stash(0, 5), false, settings));
        }

        [Theory]
        [InlineData(UseMode.TooltipOnly)]
        [InlineData(UseMode.Off)]
        public void UseWithoutCheckmarkGivesNoState(UseMode mode)
        {
            var settings = new RuleSettings { Quests = mode };

            Assert.Equal(ItemState.None, State(Uses(Quest(5)), Stash(0, 0), false, settings));
            Assert.False(Covered(Uses(Quest(5)), Stash(0, 0), settings));
        }

        [Fact]
        public void TooltipOnlyStillCountsForAllCovered()
        {
            var settings = new RuleSettings { Hideout = UseMode.TooltipOnly };
            var uses = Uses(Quest(2), Hideout(3));

            Assert.Equal(ItemState.Enough, State(uses, Stash(0, 2), false, settings));
            Assert.False(Covered(uses, Stash(0, 2), settings));
            Assert.True(Covered(uses, Stash(0, 5), settings));

            settings.Hideout = UseMode.Off;
            Assert.True(Covered(uses, Stash(0, 2), settings));
        }

        [Fact]
        public void AllCoveredIgnoresFlexibleNeeds()
        {
            var flexible = new FlexibleNeed { ItemIds = new[] { "bolt", "nut" }, Amount = 5, Time = NeedTime.Now };
            var uses = Uses(Quest(2));
            uses.Flexible.Add(flexible);

            Assert.True(Covered(uses, Stash(0, 2)));
            uses.Needs.Clear();
            Assert.False(Covered(uses, Stash(0, 9)));
        }

        [Fact]
        public void LargeAmountsDoNotOverflow()
        {
            var uses = Uses(Quest(int.MaxValue), Hideout(int.MaxValue));

            Assert.Equal(ItemState.Now, State(uses, Stash(0, int.MaxValue), false));
            Assert.False(Covered(uses, Stash(0, int.MaxValue)));
        }
    
        // ---- What is missing and what is extra

        private static NeedTotals Totals(ItemUses uses, Owned owned, RuleSettings settings = null) =>
            StateRules.Totals(uses, owned, settings ?? new RuleSettings());

        [Theory]
        [InlineData(2, 6, 61, 0)]
        [InlineData(8, 0, 55, 0)]
        [InlineData(63, 0, 0, 0)]
        [InlineData(65, 0, 0, 2)]
        public void MissingThenExtra(long owned, long nowMissing, long allMissing, long extra)
        {
            var uses = Uses(Quest(8), Hideout(55, time: NeedTime.Later));

            Assert.Equal(new NeedTotals(8, nowMissing, 63, allMissing, 0, 0, extra), Totals(uses, Stash(1, owned - 1)));
        }

        [Fact]
        public void MissingFoundInRaidIsCountedApart()
        {
            var fir = Uses(Quest(5, true));
            var mixed = Uses(Quest(3, true), Hideout(2), Hideout(4, true, NeedTime.Later));

            Assert.Equal(new NeedTotals(5, 5, 5, 5, 5, 5, 0), Totals(fir, Stash(0, 10)));
            Assert.Equal(new NeedTotals(5, 5, 9, 9, 3, 7, 0), Totals(mixed, default));
            Assert.Equal(new NeedTotals(5, 0, 5, 0, 0, 0, 5),
                Totals(fir, Stash(0, 10), new RuleSettings { Fir = FirMode.Ignore }));
        }

        [Fact]
        public void ExtraIsWhatNoNeedTakes()
        {
            Assert.Equal(2, Totals(Uses(Quest(5, true)), Stash(5, 2)).Extra);
            Assert.Equal(0, Totals(new ItemUses(), Stash(2, 2)).Extra);

            var later = Uses(Quest(8), Hideout(55, time: NeedTime.Later));
            Assert.Equal(2, Totals(later, Stash(0, 10), new RuleSettings { LookAhead = LookAhead.NowOnly }).Extra);
            Assert.Equal(0, Totals(later, Stash(0, 10)).Extra);
        }
    }
}
