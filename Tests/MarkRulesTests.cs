using System.Collections.Generic;
using System.Linq;
using MoreCheckmarks.Rules;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public class MarkRulesTests
    {
        private static Need Quest(long amount = 5, NeedTime time = NeedTime.Now, bool fir = false) =>
            new Need { ItemId = "bolt", Amount = amount, Fir = fir, Time = time, Source = NeedSource.Quest };

        private static Need Hideout(long amount = 5, NeedTime time = NeedTime.Now, bool fir = false) =>
            new Need { ItemId = "bolt", Amount = amount, Fir = fir, Time = time, Source = NeedSource.Hideout };

        private static ItemUses Uses(params Need[] needs) => new ItemUses { Needs = needs.ToList() };

        private static FlexibleNeed BoltOrNut(NeedTime time = NeedTime.Now, bool fir = false) =>
            new FlexibleNeed { ItemIds = new[] { "bolt", "nut" }, Amount = 5, Time = time, Fir = fir };

        private static ItemUses Flexible(params FlexibleNeed[] needs) => new ItemUses { Flexible = needs.ToList() };

        private static Owned Stash(long fir, long notFir) => new Owned(fir, fir + notFir, 0, 0);

        private static Mark Solid(MarkColor color) => new Mark(true, true, color);

        private static Mark Outline(MarkColor color) => new Mark(true, false, color);

        private static Mark Resolve(ItemUses uses, RuleSettings settings = null, Owned owned = default,
            Owned nut = default, bool copyIsFir = false, bool wishlisted = false, bool gameSaysNeeded = false,
            string itemId = "bolt")
        {
            var others = new Dictionary<string, Owned> { { "nut", nut } };
            return MarkRules.Resolve(itemId, uses, owned, id => others[id], copyIsFir, wishlisted, gameSaysNeeded,
                settings ?? new RuleSettings());
        }

        [Fact]
        public void DefaultStyleTable()
        {
            var later = Uses(Quest(time: NeedTime.Later));

            Assert.Equal(Solid(MarkColor.Now), Resolve(Uses(Quest())));
            Assert.Equal(Outline(MarkColor.Later), Resolve(later));
            Assert.Equal(Outline(MarkColor.Enough), Resolve(Uses(Quest()), owned: Stash(0, 5)));
            Assert.Equal(Solid(MarkColor.Wishlist), Resolve(ItemUses.None, wishlisted: true));
            Assert.Equal(Outline(MarkColor.FoundInRaid), Resolve(ItemUses.None, copyIsFir: true));
            Assert.Equal(Mark.None, Resolve(ItemUses.None));
            Assert.False(Mark.None.Visible);
        }

        [Fact]
        public void FlexibleOutline()
        {
            var uses = Flexible(BoltOrNut());

            Assert.Equal(Outline(MarkColor.Now), Resolve(uses, owned: Stash(0, 2), nut: Stash(0, 2)));
            Assert.Equal(Mark.None, Resolve(uses, owned: Stash(0, 2), nut: Stash(0, 3)));
        }

        [Fact]
        public void FlexibleFirRefusesOtherCopy()
        {
            var uses = Flexible(BoltOrNut(fir: true));
            var ignore = new RuleSettings { Fir = FirMode.Ignore };

            Assert.Equal(Mark.None, Resolve(uses));
            Assert.Equal(Outline(MarkColor.Now), Resolve(uses, ignore));
            // Only found in raid copies count towards it, unless that setting is off.
            Assert.Equal(Outline(MarkColor.Now),
                Resolve(uses, owned: Stash(2, 9), nut: Stash(2, 9), copyIsFir: true));
            Assert.Equal(Outline(MarkColor.FoundInRaid),
                Resolve(uses, owned: Stash(2, 0), nut: Stash(3, 0), copyIsFir: true));
            Assert.Equal(Mark.None, Resolve(uses, ignore, owned: Stash(0, 2), nut: Stash(0, 3)));
        }

        [Fact]
        public void LaterFlexibleGivesNoMark()
        {
            Assert.Equal(Mark.None, Resolve(Flexible(BoltOrNut(NeedTime.Later))));
        }

        [Fact]
        public void ExactNowBeatsFlexible()
        {
            var uses = Uses(Quest());
            uses.Flexible.Add(BoltOrNut());

            Assert.Equal(Solid(MarkColor.Now), Resolve(uses));
            // Once the exact need is covered, a flexible need that still wants more shows again.
            uses.Flexible[0].Amount = 9;
            Assert.Equal(Outline(MarkColor.Now), Resolve(uses, owned: Stash(0, 5), nut: Stash(0, 0)));
        }

        [Fact]
        public void CraftsAndBartersOnlyWhenOn()
        {
            var uses = new ItemUses
            {
                Crafts = new List<CraftUse> { new CraftUse { Amount = 1 } },
                Barters = new List<BarterUse> { new BarterUse() }
            };

            Assert.Equal(Mark.None, Resolve(uses));
            var settings = new RuleSettings { Crafts = UseMode.CheckmarkAndTooltip };
            Assert.Equal(Outline(MarkColor.Craft), Resolve(uses, settings));
            settings.Barters = UseMode.CheckmarkAndTooltip;
            Assert.Equal(Outline(MarkColor.Barter), Resolve(uses, settings));

            settings.LookAhead = LookAhead.NowOnly;
            Assert.Equal(Mark.None, Resolve(uses, settings));
            uses.Crafts.Add(new CraftUse { Amount = 1, Available = true });
            Assert.Equal(Outline(MarkColor.Craft), Resolve(uses, settings));
            uses.Barters.Add(new BarterUse { Available = true });
            Assert.Equal(Outline(MarkColor.Barter), Resolve(uses, settings));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void NeedsBeatCraftsAndBarters(bool barter)
        {
            var settings = barter
                ? new RuleSettings { Barters = UseMode.CheckmarkAndTooltip }
                : new RuleSettings { Crafts = UseMode.CheckmarkAndTooltip };
            var covered = Uses(Quest());
            var later = Uses(Quest(time: NeedTime.Later));
            foreach (var uses in new[] { covered, later })
            {
                if (barter)
                    uses.Barters.Add(new BarterUse());
                else
                    uses.Crafts.Add(new CraftUse { Amount = 1 });
            }

            Assert.Equal(Outline(MarkColor.Enough), Resolve(covered, settings, owned: Stash(0, 5)));
            Assert.Equal(Outline(MarkColor.Later), Resolve(later, settings));
        }

        [Fact]
        public void WhyStyleColours()
        {
            var why = new RuleSettings { Style = MarkStyle.WhyThenWhen };

            Assert.Equal(Solid(MarkColor.Quest), Resolve(Uses(Quest()), why));
            Assert.Equal(Outline(MarkColor.Hideout), Resolve(Uses(Hideout(time: NeedTime.Later)), why));
            Assert.Equal(Outline(MarkColor.Enough), Resolve(Uses(Quest()), why, owned: Stash(0, 5)));
            Assert.Equal(Outline(MarkColor.Now), Resolve(Flexible(BoltOrNut()), why));
            Assert.Equal(Solid(MarkColor.Quest), Resolve(ItemUses.None, why, gameSaysNeeded: true));
        }

        [Theory]
        [InlineData(WhichWins.QuestsFirst, MarkColor.Quest)]
        [InlineData(WhichWins.HideoutFirst, MarkColor.Hideout)]
        [InlineData(WhichWins.WishlistFirst, MarkColor.Quest)]
        public void WhyStyleBothSources(WhichWins whichWins, MarkColor expected)
        {
            var why = new RuleSettings { Style = MarkStyle.WhyThenWhen, WhichWins = whichWins };

            Assert.Equal(Solid(expected), Resolve(Uses(Hideout(), Quest()), why));
        }

        [Fact]
        public void WhyStyleColourComesFromNeedsThisCopyCanFill()
        {
            var why = new RuleSettings { Style = MarkStyle.WhyThenWhen };

            // The quest wants found in raid copies, so only the hideout can take this one.
            Assert.Equal(Solid(MarkColor.Hideout), Resolve(Uses(Quest(fir: true), Hideout()), why));
            // Only the need of the winning time counts.
            Assert.Equal(Solid(MarkColor.Hideout), Resolve(Uses(Quest(time: NeedTime.Later), Hideout()), why));
            // A use without a checkmark gives no colour.
            why.Quests = UseMode.TooltipOnly;
            Assert.Equal(Solid(MarkColor.Hideout), Resolve(Uses(Quest(), Hideout()), why, gameSaysNeeded: true));
        }

        [Fact]
        public void WhyStyleLaterWithoutALaterNeedForThisCopy()
        {
            var why = new RuleSettings { Style = MarkStyle.WhyThenWhen };
            // The found in raid copies cover the hideout now, until the later quest sets them aside.
            var uses = Uses(Hideout(3), Quest(5, NeedTime.Later, fir: true));

            Assert.Equal(Outline(MarkColor.Hideout), Resolve(uses, why, owned: Stash(3, 0)));
        }

        [Fact]
        public void WishlistPlace()
        {
            var questsFirst = new RuleSettings();
            var wishlistFirst = new RuleSettings { WhichWins = WhichWins.WishlistFirst };
            var later = Uses(Quest(time: NeedTime.Later));

            Assert.Equal(Solid(MarkColor.Now), Resolve(Uses(Quest()), questsFirst, wishlisted: true));
            Assert.Equal(Solid(MarkColor.Wishlist), Resolve(Uses(Quest()), wishlistFirst, wishlisted: true));
            Assert.Equal(Solid(MarkColor.Wishlist), Resolve(later, questsFirst, wishlisted: true));
            Assert.Equal(Solid(MarkColor.Wishlist), Resolve(Flexible(BoltOrNut()), wishlistFirst, wishlisted: true));
            Assert.Equal(Outline(MarkColor.Now), Resolve(Flexible(BoltOrNut()), questsFirst, wishlisted: true));
        }

        [Fact]
        public void WishlistBeatsACoveredNeed()
        {
            Assert.Equal(Solid(MarkColor.Wishlist), Resolve(Uses(Quest()), owned: Stash(0, 5), wishlisted: true));
        }

        [Theory]
        [InlineData(UseMode.TooltipOnly)]
        [InlineData(UseMode.Off)]
        public void WishlistWithoutCheckmarkGivesNoMark(UseMode mode)
        {
            var settings = new RuleSettings { Wishlist = mode, WhichWins = WhichWins.WishlistFirst };

            Assert.Equal(Mark.None, Resolve(ItemUses.None, settings, wishlisted: true));
        }

        [Theory]
        [InlineData("5449016a4bdc2d6f028b456f")]
        [InlineData("5696686a4bdc2da3298b456a")]
        [InlineData("569668774bdc2da2298b4568")]
        public void MoneyNeverHasAMark(string itemId)
        {
            Assert.Equal(Mark.None, Resolve(Uses(Quest()), itemId: itemId, copyIsFir: true, wishlisted: true,
                gameSaysNeeded: true));
        }

        [Fact]
        public void GameSaysNeeded()
        {
            Assert.Equal(Solid(MarkColor.Now), Resolve(ItemUses.None, gameSaysNeeded: true));

            var settings = new RuleSettings { Quests = UseMode.TooltipOnly };
            Assert.Equal(Mark.None, Resolve(ItemUses.None, settings, gameSaysNeeded: true));
        }

        [Theory]
        [InlineData(WhichWins.QuestsFirst, MarkColor.Quest)]
        [InlineData(WhichWins.HideoutFirst, MarkColor.Hideout)]
        public void GameSaysNeededAlongsideTheHideout(WhichWins whichWins, MarkColor expected)
        {
            var why = new RuleSettings { Style = MarkStyle.WhyThenWhen, WhichWins = whichWins };

            Assert.Equal(Solid(expected), Resolve(Uses(Hideout()), why, gameSaysNeeded: true));
        }

        [Theory]
        [InlineData(UseMode.TooltipOnly)]
        [InlineData(UseMode.Off)]
        public void QuestsTooltipOnlyHidesFlexible(UseMode mode)
        {
            var settings = new RuleSettings { Quests = mode };

            Assert.Equal(Mark.None, Resolve(Flexible(BoltOrNut()), settings));
        }

        [Theory]
        [InlineData(NeedTime.Now, UseMode.CheckmarkAndTooltip, 4, true)]
        [InlineData(NeedTime.Now, UseMode.TooltipOnly, 4, true)]
        [InlineData(NeedTime.Now, UseMode.Off, 4, false)]
        [InlineData(NeedTime.Later, UseMode.CheckmarkAndTooltip, 4, false)]
        [InlineData(NeedTime.Now, UseMode.CheckmarkAndTooltip, 6, false)]
        public void TheTooltipKnowsWhenItWouldDo(NeedTime time, UseMode quests, long others, bool expected)
        {
            var uses = new ItemUses();
            uses.Flexible.Add(new FlexibleNeed { ItemIds = new[] { "wire", "nut" }, Amount = 10, Time = time });

            Assert.Equal(expected, MarkRules.WouldDoNow("wire", uses, new Owned(0, 4, 0, 0),
                id => new Owned(0, others, 0, 0), new RuleSettings { Quests = quests }));
        }
    }
}
