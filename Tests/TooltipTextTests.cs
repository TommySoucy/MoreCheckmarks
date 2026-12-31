using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MoreCheckmarks.Rules;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public class TooltipTextTests
    {
        private static Need Quest(string label, long amount, NeedTime time = NeedTime.Now, bool fir = false,
            int? steps = null) =>
            new Need
            {
                ItemId = "bolt", Label = label, Amount = amount, Time = time, Fir = fir, Steps = steps,
                Source = NeedSource.Quest
            };

        private static Need Hideout(string label, long amount, NeedTime time = NeedTime.Now, int steps = 1) =>
            new Need
            {
                ItemId = "bolt", Label = label, Amount = amount, Time = time, Steps = steps,
                Source = NeedSource.Hideout
            };

        private static FlexibleNeed Flexible(string label, long amount, NeedTime time = NeedTime.Now,
            bool fir = false) =>
            new FlexibleNeed
            {
                ItemIds = new[] { "bolt", "nut" }, Label = label, Amount = amount, Time = time, Fir = fir
            };

        private static CraftUse Craft(string product, int amount, bool available = false) =>
            new CraftUse { ProductLabel = product, Amount = amount, Available = available };

        private static BarterUse Barter(string trader, int level, bool available = false) =>
            new BarterUse { TraderLabel = trader, Level = level, Available = available };

        private static ItemUses Uses(params Need[] needs) => new ItemUses { Needs = needs.ToList() };

        /// <summary>Without the tags. A number at the right edge comes after " = ", and a gap is an empty line.</summary>
        private static string Plain(string text) => text == null
            ? null
            : Regex.Replace(text.Replace("<line-height=0>\n", " = ").Replace("<size=50%> </size>", ""), "<[^>]*>", "");

        private static string Lines(params string[] lines) => string.Join("\n", lines);

        private static string Clean(ItemUses uses, Owned owned = default, bool wishlisted = false,
            RuleSettings s = null, bool wouldDo = false) =>
            Plain(TooltipText.Clean(uses, owned, wishlisted, wouldDo, s ?? new RuleSettings()));

        private static string Detailed(ItemUses uses, Owned owned = default, bool wishlisted = false,
            RuleSettings s = null) =>
            Plain(TooltipText.Detailed(uses, owned, wishlisted, s ?? new RuleSettings()));

        private static readonly Owned BoltsOwned = new Owned(4, 5, 1, 3);

        private static ItemUses Bolts() => new ItemUses
        {
            Needs = new List<Need>
            {
                Hideout("Gym 1", 5, NeedTime.Later),
                Hideout("Water Collector 1", 5),
                Hideout("Stash 4", 10, NeedTime.Later),
                Hideout("Weapon Rack 1", 15, NeedTime.Later),
                Hideout("Workbench 2", 10),
                Hideout("Gear Rack 1", 15, NeedTime.Later)
            },
            Flexible = new List<FlexibleNeed> { Flexible("Main story", 5, fir: true) },
            Crafts = new List<CraftUse>
            {
                Craft("Magazine case", 4), Craft("Grenade case", 5), Craft("Item case", 2),
                Craft("Ammo case", 1), Craft("Documents case", 3)
            },
            Barters = new List<BarterUse> { Barter("Prapor", 1), Barter("Ragman", 4) }
        };

        [Fact]
        public void CleanShowsTheSpecExample()
        {
            Assert.Equal(Lines(
                "7 missing",
                "Workbench 2, Water Collector 1",
                "",
                "45 more later for 4 upgrades",
                "STASH 5  (4 found in raid)",
                "ON YOU 3  (1 found in raid)",
                "5 crafts, 2 barters, 1 flexible quest"), Clean(Bolts(), BoltsOwned));
        }

        [Theory]
        [InlineData(2, "6 missing", "Water Collector 1, Workbench 1, +1 more")]
        [InlineData(8, "55 missing for later", "2 upgrades, 1 quest")]
        [InlineData(63, "You have enough", null)]
        [InlineData(65, "2 extra", "Enough for now and later")]
        public void TheBigLineFollowsWhatYouOwn(long owned, string big, string below)
        {
            var uses = Uses(Hideout("Water Collector 1", 5), Hideout("Workbench 1", 2), Hideout("Shooting Range 1", 1),
                Hideout("Gear Rack 1", 30, NeedTime.Later), Hideout("Gym 1", 15, NeedTime.Later),
                Quest("Shortage", 10, NeedTime.Later));

            var clean = Clean(uses, new Owned(1, owned, 0, 0)).Split('\n');
            var detailed = Detailed(uses, new Owned(1, owned, 0, 0)).Split('\n');

            Assert.Equal(big, clean[0]);
            Assert.Equal(below ?? "", clean[1]);
            Assert.Equal(big, detailed[0]);
            Assert.StartsWith("STASH", detailed[1]);
            Assert.Contains("Now = 8", detailed);
            Assert.Contains("Later = 55", detailed);
            Assert.Equal(owned == 2, clean.Contains("55 more later for 2 upgrades, 1 quest"));
        }

        [Fact]
        public void TheBigLineSaysWhatMustBeFoundInRaid()
        {
            var owned = new Owned(0, 10, 0, 0);
            var ignore = new RuleSettings { Fir = FirMode.Ignore };
            var fir = Uses(Quest("Shortage", 5, fir: true));
            var later = Uses(Quest("Shortage", 5, NeedTime.Later, true));
            var mixed = Uses(Quest("Shortage", 3, fir: true), Quest("Other", 12));

            Assert.StartsWith("5 missing, found in raid\nShortage\n", Clean(fir, owned));
            Assert.StartsWith("5 missing for later, found in raid\n1 quest\n", Clean(later, owned));
            Assert.StartsWith("5 missing, 3 must be found in raid\n", Clean(mixed, owned));
            Assert.StartsWith("5 extra\n", Clean(fir, owned, s: ignore));
        }

        [Fact]
        public void OnlyWhatIsStillShortIsNamed()
        {
            var now = Uses(Quest("Big quest", 12), Quest("Second quest", 10), Quest("Shortage", 3, fir: true));
            var later = Uses(Hideout("Now 1", 2), Hideout("Gym 1", 9, NeedTime.Later),
                Quest("Shortage", 4, NeedTime.Later, true));

            Assert.StartsWith("3 missing, found in raid\nShortage\n", Clean(now, new Owned(0, 22, 0, 0)));
            Assert.StartsWith("1 missing\nBig quest, Second quest\n", Clean(now, new Owned(3, 24, 0, 0)));
            Assert.StartsWith("4 missing, 3 must be found in raid\nBig quest, Second quest, +1 more\n",
                Clean(now, new Owned(0, 21, 0, 0)));
            Assert.StartsWith("4 missing for later, found in raid\n1 quest\n", Clean(later, new Owned(0, 11, 0, 0)));
            Assert.Contains("\n13 more later for 1 upgrade, 1 quest\n", Clean(later));
            // The quest has its four, and they are not there for the upgrades.
            Assert.StartsWith("11 missing for later\n1 upgrade\n", Clean(later, new Owned(4, 4, 0, 0)));

            later.Needs[0] = Quest("Now quest", 3, fir: true);
            Assert.Contains("\n4 more later for 1 quest\n", Clean(later, new Owned(0, 9, 0, 0)));
        }

        [Fact]
        public void ANeedOfNowThatLaterTakesTheCopiesOfStillHasAReason()
        {
            var uses = Uses(Hideout("Now 1", 2), Quest("Shortage", 2, NeedTime.Later, true));

            Assert.StartsWith("2 missing for later\n1 quest\n", Clean(uses, new Owned(2, 2, 0, 0)));
        }

        [Fact]
        public void AQuestForAnyOfSeveralIsNotForgottenWhenThereIsEnough()
        {
            var uses = Uses(Quest("A", 2));

            Assert.StartsWith("2 extra\n" + Texts.WouldDoNow + "\n", Clean(uses, new Owned(0, 4, 0, 0), wouldDo: true));
            Assert.StartsWith("You have enough\n" + Texts.WouldDoNow + "\n",
                Clean(uses, new Owned(0, 2, 0, 0), wouldDo: true));
            Assert.StartsWith("1 missing\nA\n", Clean(uses, new Owned(0, 1, 0, 0), wouldDo: true));
        }

        [Fact]
        public void LaterHasItsOwnColour()
        {
            var settings = new RuleSettings { LaterColor = "#0A0B0C" };
            var uses = Uses(Quest("A", 1), Quest("B", 1), Quest("C", 1), Quest("D", 5, NeedTime.Later));

            Assert.StartsWith("<b><size=150%><color=#0A0B0C>5 missing for later</color></size></b>\n",
                TooltipText.Clean(uses, new Owned(0, 3, 0, 0), false, false, settings));
            var clean = TooltipText.Clean(uses, default, false, false, settings);
            Assert.Contains("\n<color=#0A0B0C>5 more later</color> <color=#949DA0>for 1 quest</color>\n", clean);
            Assert.Contains("A, B, <nobr>+1 more</nobr>\n", clean);
        }

        [Fact]
        public void LaterIsLeftOutWhenItIsCovered()
        {
            // The ten that are not found in raid are of no use now, but do for later.
            var uses = Uses(Quest("Shortage", 5, fir: true), Hideout("Gym 1", 9, NeedTime.Later));

            Assert.Equal("5 missing, found in raid\nShortage\n\nSTASH 10", Clean(uses, new Owned(0, 10, 0, 0)));
        }

        [Fact]
        public void BigAmountsAreGroupedAndKeepLongNamesAway()
        {
            var uses = Uses(Hideout("Bitcoin Farm 1", 1250000));

            Assert.StartsWith("1,250,000 missing\n", Clean(uses));
            Assert.Contains("<margin-right=6em>Bitcoin Farm 1</margin>", TooltipText.Detailed(uses, default, false,
                new RuleSettings()));
        }

        [Fact]
        public void TheTagsAreTheOnesTriedInTheGame()
        {
            var uses = Uses(Quest("Shortage", 3, fir: true));
            uses.Crafts.Add(Craft("Item case", 2));
            var owned = new Owned(1, 2, 0, 0);
            var settings = new RuleSettings { NowColor = "#123456" };
            const string big = "<b><size=150%><color=#123456>2 missing</color></size></b>" +
                               ", <color=#dd831a><nobr>found in raid</nobr></color>";
            const string stash = "<size=88%><color=#949DA0>STASH 2  (<color=#dd831a>1</color> found in raid)" +
                                 "</color></size>";

            Assert.Equal(Lines(big, "Shortage", "<size=50%> </size>", stash,
                "<size=88%><color=#949DA0>1 craft</color></size>"), TooltipText.Clean(uses, owned, false, false, settings));
            Assert.Equal(Lines(big, stash, "<size=50%> </size>",
                "<margin-right=3em><b>Now</b></margin><line-height=0>",
                "<align=right><b>3</b></align></line-height>",
                "<margin-right=3em>Shortage, <color=#dd831a><nobr>found in raid</nobr></color></margin><line-height=0>",
                "<align=right>3</align></line-height>",
                "<size=50%> </size>",
                "<size=88%><b>Crafts</b> <color=#949DA0>Item case 2</color></size>"),
                TooltipText.Detailed(uses, owned, false, settings));
        }

        [Fact]
        public void CleanNeverExceedsSevenLines()
        {
            var uses = new ItemUses();
            for (var i = 0; i < 30; i++)
            {
                uses.Needs.Add(Quest("Quest " + i, 1));
                uses.Needs.Add(Hideout("Upgrade " + i, 1, NeedTime.Later));
                uses.Flexible.Add(Flexible("Choice " + i, 1));
                uses.Crafts.Add(Craft("Craft " + i, 1));
                uses.Barters.Add(Barter("Trader " + i, 1));
            }

            Assert.Equal(Lines(
                "28 missing",
                "Quest 0, Quest 1, +28 more",
                "",
                "30 more later for 30 upgrades",
                "On wishlist",
                "STASH 1  (1 found in raid)",
                "ON YOU 1  (1 found in raid)",
                "30 crafts, 30 barters, 30 flexible quests"), Clean(uses, new Owned(1, 1, 1, 1), true));
        }

        [Fact]
        public void CleanCountsUpgradesAndQuestsForLater()
        {
            var uses = Uses(Quest("A", 1, NeedTime.Later), Hideout("B 1", 2, NeedTime.Later),
                Quest("C", 3, NeedTime.Later));
            uses.Barters.Add(Barter("Prapor", 1));
            uses.Flexible.Add(Flexible("D", 1));
            uses.Flexible.Add(Flexible("E", 1, NeedTime.Later));

            Assert.Equal(Lines(
                "6 missing for later",
                "1 upgrade, 2 quests",
                "",
                "STASH 0",
                "1 barter, 2 flexible quests"), Clean(uses));
        }

        [Fact]
        public void CleanOmitsEmptyParts()
        {
            Assert.Equal("5 missing\nWorkbench 2\n\nSTASH 0", Clean(Uses(Hideout("Workbench 2", 5))));
        }

        [Fact]
        public void OnlyFlexible()
        {
            var uses = new ItemUses { Flexible = new List<FlexibleNeed> { Flexible("Main story", 5) } };

            Assert.Equal("STASH 0\nAlso: 1 flexible quest", Clean(uses));
            Assert.Equal("STASH 0\n\nAny of several items\nMain story = 5", Detailed(uses));
        }

        [Fact]
        public void DetailedShowsTheSpecExample()
        {
            Assert.Equal(Lines(
                "7 missing",
                "STASH 5  (4 found in raid)",
                "ON YOU 3  (1 found in raid)",
                "",
                "Now = 15",
                "Workbench 2 = 10",
                "Water Collector 1 = 5",
                "",
                "Later = 45",
                "Gear Rack 1 = 15",
                "Weapon Rack 1 = 15",
                "Stash 4 = 10",
                "Gym 1 = 5",
                "",
                "Any of several items",
                "Main story, found in raid = 5",
                "",
                "Crafts Magazine case 4, Grenade case 5, Item case 2, Ammo case 1, Documents case 3",
                "Barters Prapor LL1, Ragman LL4"), Detailed(Bolts(), BoltsOwned));
        }

        [Fact]
        public void DetailedShowsEveryKindOfLine()
        {
            var uses = Uses(Quest("Delivery from the Past", 5, fir: true), Hideout("Workbench 2", 10),
                Quest("Shortage", 3, NeedTime.Later, steps: 2), Hideout("Gear Rack 1", 15, NeedTime.Later));
            uses.Flexible.Add(Flexible("Main story", 5, fir: true));
            uses.Crafts.Add(Craft("Magazine case", 4));
            uses.Crafts.Add(Craft("Grenade case", 5));
            uses.Barters.Add(Barter("Prapor", 1));
            uses.Barters.Add(Barter("Ragman", 4));
            uses.Barters.Add(Barter("Ragman", 4));
            uses.Barters.Add(Barter("Ragman", 4));
            var settings = new RuleSettings { WhichWins = WhichWins.HideoutFirst };

            Assert.Equal(Lines(
                "15 missing, 5 must be found in raid",
                "STASH 0",
                "",
                "Now = 15",
                "Workbench 2 = 10",
                "Delivery from the Past, found in raid = 5",
                "",
                "Later = 18",
                "Gear Rack 1 = 15",
                "Shortage, 2 quests away = 3",
                "",
                "Any of several items",
                "Main story, found in raid = 5",
                "",
                "Crafts Magazine case 4, Grenade case 5",
                "Barters Prapor LL1, Ragman LL4 x3"), Detailed(uses, s: settings));
        }

        [Theory]
        [InlineData(WhichWins.QuestsFirst, "Quest big", "Quest small")]
        [InlineData(WhichWins.WishlistFirst, "Quest big", "Quest small")]
        [InlineData(WhichWins.HideoutFirst, "Hideout A", "Hideout B")]
        public void NowOrder(WhichWins whichWins, string first, string second)
        {
            var uses = Uses(Hideout("Hideout B", 7), Quest("Quest small", 1), Hideout("Hideout A", 7),
                Quest("Quest big", 2));
            var settings = new RuleSettings { WhichWins = whichWins };

            var detailed = Detailed(uses, s: settings).Split('\n');

            Assert.Equal(new[] { first, second }, new[] { detailed[4], detailed[5] }.Select(LabelOf));
            Assert.StartsWith("17 missing\n" + first + ", " + second + ", +2 more\n", Clean(uses, s: settings));
            // The lists are shared, so they keep their order.
            Assert.Equal("Hideout B", uses.Needs[0].Label);
        }

        private static string LabelOf(string line) => line.Substring(0, line.IndexOf(" = "));

        [Fact]
        public void LaterUpgradesComeBeforeQuests()
        {
            var uses = Uses(Quest("Near quest", 9, NeedTime.Later, steps: 0),
                Hideout("Far 3", 9, NeedTime.Later, 3), Hideout("Near 2", 1, NeedTime.Later, 2),
                Hideout("Near 1", 4, NeedTime.Later, 2));
            var settings = new RuleSettings { WhichWins = WhichWins.HideoutFirst };

            Assert.Equal(Lines(
                "23 missing for later",
                "STASH 0",
                "",
                "Later = 23",
                "Near 1 = 4",
                "Near 2 = 1",
                "Far 3 = 9",
                "Near quest = 9"), Detailed(uses, s: settings));
        }

        [Fact]
        public void LaterQuestOrder()
        {
            var uses = Uses(Quest("Three", 1, NeedTime.Later, steps: 3), Quest("Unknown", 1, NeedTime.Later),
                Quest("One", 1, NeedTime.Later, fir: true, steps: 1));

            Assert.Equal(Lines(
                "3 missing for later, 1 must be found in raid",
                "STASH 0",
                "",
                "Later = 3",
                "One, found in raid, 1 quest away = 1",
                "Three, 3 quests away = 1",
                "Unknown = 1"), Detailed(uses));
        }

        [Fact]
        public void IgnoringFirDropsItFromNeedLines()
        {
            var uses = Uses(Quest("Shortage", 3, fir: true));
            uses.Flexible.Add(Flexible("Main story", 5, fir: true));
            var settings = new RuleSettings { Fir = FirMode.Ignore };

            Assert.Equal(Lines(
                "2 missing",
                "STASH 1  (1 found in raid)",
                "",
                "Now = 3",
                "Shortage = 3",
                "",
                "Any of several items",
                "Main story = 5"), Detailed(uses, new Owned(1, 1, 0, 0), s: settings));
        }

        [Fact]
        public void DetailedPutsWishlistBeforeTheOtherUses()
        {
            var uses = Uses(Hideout("Workbench 2", 5));
            uses.Crafts.Add(Craft("Item case", 2));

            Assert.Equal(Lines(
                "5 missing",
                "STASH 0",
                "",
                "Now = 5",
                "Workbench 2 = 5",
                "",
                "On wishlist",
                "",
                "Crafts Item case 2"), Detailed(uses, wishlisted: true));
        }

        [Fact]
        public void DetailedStopsAtEight()
        {
            var barters = new ItemUses
            {
                Barters = Enumerable.Range(0, 270).Select(i => Barter("Trader " + i, 1)).ToList()
            };
            var shown = string.Join(", ", Enumerable.Range(0, 8).Select(i => "Trader " + i + " LL1"));

            Assert.Equal("STASH 0\n\nBarters " + shown + ", +262 more", Detailed(barters));

            var needs = Uses(Enumerable.Range(10, 12).Select(i => Quest("Quest " + i, 1)).ToArray());
            var lines = Detailed(needs).Split('\n');

            Assert.Equal(13, lines.Length);
            Assert.Equal("Now = 12", lines[3]);
            Assert.Equal("Quest 17 = 1", lines[11]);
            Assert.Equal("+4 more", lines[12]);
        }

        [Fact]
        public void EverySectionStopsAtEight()
        {
            var uses = new ItemUses();
            for (var i = 10; i < 19; i++)
            {
                uses.Needs.Add(Quest("Later " + i, 1, NeedTime.Later));
                uses.Flexible.Add(Flexible("Choice " + i, 1));
                uses.Crafts.Add(Craft("Craft " + i, 1));
            }

            var lines = Detailed(uses).Split('\n');

            Assert.Equal(new[] { "Later 17 = 1", "+1 more", "", "Any of several items" },
                lines.Skip(11).Take(4));
            Assert.Equal(new[] { "Choice 17 = 1", "+1 more", "" }, lines.Skip(22).Take(3));
            Assert.EndsWith("Craft 17 1, +1 more", lines[25]);
            Assert.Equal(26, lines.Length);
        }

        [Fact]
        public void EqualBartersMergeBeforeTheLimit()
        {
            var uses = new ItemUses();
            // Nine different offers, the first and the last of them three times each.
            for (var level = 1; level <= 9; level++)
                uses.Barters.Add(Barter("Prapor", level));
            foreach (var level in new[] { 1, 1, 9, 9 })
                uses.Barters.Add(Barter("Prapor", level));

            Assert.Equal(
                "STASH 0\n\nBarters Prapor LL1 x3, Prapor LL2, Prapor LL3, Prapor LL4, Prapor LL5, Prapor LL6, " +
                "Prapor LL7, Prapor LL8, +3 more", Detailed(uses));
            Assert.Equal("STASH 0\nAlso: 13 barters", Clean(uses));
        }

        [Fact]
        public void ASourceWithAndWithoutFirIsNamedOnce()
        {
            var uses = Uses(Quest("Shortage", 3, fir: true), Quest("Shortage", 2), Quest("Other", 4));
            var ignore = new RuleSettings { Fir = FirMode.Ignore };

            // Its amounts together put it first.
            Assert.Equal("9 missing, 3 must be found in raid\nShortage, Other\n\nSTASH 0", Clean(uses));
            Assert.Equal(Lines(
                "9 missing, 3 must be found in raid",
                "STASH 0",
                "",
                "Now = 9",
                "Other = 4",
                "Shortage, found in raid = 3",
                "Shortage = 2"), Detailed(uses));
            Assert.Equal("9 missing\nSTASH 0\n\nNow = 9\nShortage = 5\nOther = 4", Detailed(uses, s: ignore));
            // The lists are shared, so their amounts stay.
            Assert.Equal(new long[] { 3, 2, 4 }, uses.Needs.Select(need => need.Amount));
        }

        [Fact]
        public void MoreCountsDifferentSources()
        {
            var uses = Uses(Quest("A", 3, fir: true), Quest("A", 2), Quest("B", 2), Quest("C", 1, fir: true),
                Quest("C", 1));

            Assert.Equal("9 missing, 4 must be found in raid\nA, B, +1 more\n\nSTASH 0", Clean(uses));
        }

        [Fact]
        public void LaterCountsDifferentSources()
        {
            var uses = Uses(Hideout("Gym 1", 1, NeedTime.Later), Hideout("Gym 1", 2, NeedTime.Later),
                Hideout("Stash 2", 3, NeedTime.Later), Quest("Shortage", 1, NeedTime.Later, fir: true),
                Quest("Shortage", 1, NeedTime.Later));

            Assert.Equal("8 missing for later, 1 must be found in raid\n2 upgrades, 1 quest\n\nSTASH 0", Clean(uses));
        }

        [Fact]
        public void FlexibleNeedsOfOneQuestAreOneLine()
        {
            var uses = new ItemUses
            {
                Flexible = new List<FlexibleNeed>
                {
                    Flexible("Main story", 5, fir: true), Flexible("Main story", 3, fir: true)
                }
            };

            Assert.Equal("STASH 0\nAlso: 1 flexible quest", Clean(uses));
            Assert.Equal("STASH 0\n\nAny of several items\nMain story, found in raid = 8", Detailed(uses));
            // The list is shared, so its amounts stay.
            Assert.Equal(new long[] { 5, 3 }, uses.Flexible.Select(need => need.Amount));
        }

        [Fact]
        public void FlexibleLinesStayApartOnlyByFir()
        {
            var uses = new ItemUses
            {
                Flexible = new List<FlexibleNeed>
                {
                    Flexible("Main story", 5, fir: true), Flexible("Main story", 2),
                    Flexible("Main story", 1, NeedTime.Later)
                }
            };
            var ignore = new RuleSettings { Fir = FirMode.Ignore };

            Assert.Equal("STASH 0\nAlso: 1 flexible quest", Clean(uses));
            Assert.Equal(Lines(
                "STASH 0",
                "",
                "Any of several items",
                "Main story, found in raid = 5",
                "Main story = 3"), Detailed(uses));
            Assert.Equal("STASH 0\n\nAny of several items\nMain story = 8", Detailed(uses, s: ignore));
        }

        [Fact]
        public void AMergedFlexibleLineSortsByItsEarliestTime()
        {
            var uses = new ItemUses
            {
                Flexible = new List<FlexibleNeed>
                {
                    Flexible("A", 1, NeedTime.Later), Flexible("B", 5), Flexible("C", 9, NeedTime.Later),
                    Flexible("A", 1)
                }
            };

            Assert.Equal("STASH 0\n\nAny of several items\nB = 5\nA = 2\nC = 9", Detailed(uses));
        }

        [Fact]
        public void EqualCraftsMergeBeforeTheLimit()
        {
            var uses = new ItemUses();
            uses.Crafts.Add(Craft("Magazine case", 4));
            uses.Crafts.Add(Craft("Magazine case", 5));
            uses.Crafts.Add(Craft("Magazine case", 4));
            for (var i = 3; i <= 9; i++)
                uses.Crafts.Add(Craft("Case " + i, 1));
            uses.Crafts.Add(Craft("Case 9", 1));

            Assert.Equal(
                "STASH 0\n\nCrafts Magazine case 4 x2, Magazine case 5, Case 3 1, Case 4 1, Case 5 1, Case 6 1, " +
                "Case 7 1, Case 8 1, +2 more", Detailed(uses));
            Assert.Equal("STASH 0\nAlso: 11 crafts", Clean(uses));
        }

        [Fact]
        public void UnnamedCraftsAndBartersAreOnlyCounted()
        {
            var uses = new ItemUses();
            uses.Crafts.Add(Craft(null, 1));
            uses.Crafts.Add(Craft("Item case", 2));
            uses.Crafts.Add(Craft("", 3));
            uses.Barters.Add(Barter("", 1));
            uses.Barters.Add(Barter(null, 2));

            Assert.Equal("STASH 0\n\nCrafts Item case 2, +2 more\nBarters +2 more", Detailed(uses));
            Assert.Equal("STASH 0\nAlso: 3 crafts, 2 barters", Clean(uses));
        }

        [Fact]
        public void NamesCannotOpenATag()
        {
            var uses = Uses(Quest("<i>Mod", 1), Hideout("<Later", 1, NeedTime.Later));
            uses.Flexible.Add(Flexible("<Any", 1));
            uses.Crafts.Add(Craft("<Case", 2));
            uses.Barters.Add(Barter("<Trader", 1));

            var clean = TooltipText.Clean(uses, default, false, false, new RuleSettings());
            var detailed = TooltipText.Detailed(uses, default, false, new RuleSettings());

            Assert.Contains("\u2039i>Mod", clean);
            foreach (var name in new[] { "i>Mod", "Later", "Any", "Case", "Trader" })
            {
                Assert.Contains("\u2039" + name, detailed);
                Assert.DoesNotContain("<" + name, detailed);
            }
        }

        [Fact]
        public void NowOnlyHidesLater()
        {
            var uses = Uses(Hideout("Workbench 2", 5), Hideout("Gym 1", 9, NeedTime.Later));
            uses.Flexible.Add(Flexible("Now choice", 1));
            uses.Flexible.Add(Flexible("Later choice", 1, NeedTime.Later));
            uses.Crafts.Add(Craft("Reachable", 1, true));
            uses.Crafts.Add(Craft("Locked", 1));
            uses.Barters.Add(Barter("Prapor", 1, true));
            uses.Barters.Add(Barter("Ragman", 4));
            var settings = new RuleSettings { LookAhead = LookAhead.NowOnly };
            var owned = new Owned(0, 7, 0, 0);

            Assert.Equal(Lines(
                "2 extra",
                "Enough for now",
                "",
                "STASH 7",
                "1 craft, 1 barter, 1 flexible quest"), Clean(uses, owned, s: settings));
            Assert.Equal(Lines(
                "2 extra",
                "STASH 7",
                "",
                "Now = 5",
                "Workbench 2 = 5",
                "",
                "Any of several items",
                "Now choice = 1",
                "",
                "Crafts Reachable 1",
                "Barters Prapor LL1"), Detailed(uses, owned, s: settings));
        }

        [Theory]
        [InlineData("Quests", "Quest one")]
        [InlineData("Hideout", "Workbench 2")]
        [InlineData("Wishlist", "On wishlist")]
        [InlineData("Crafts", "Item case")]
        [InlineData("Barters", "Prapor")]
        public void OffHidesAUse(string use, string word)
        {
            var uses = Uses(Quest("Quest one", 1), Hideout("Workbench 2", 1));
            uses.Flexible.Add(Flexible("Quest one of several", 1));
            uses.Crafts.Add(Craft("Item case", 1));
            uses.Barters.Add(Barter("Prapor", 1));
            var settings = new RuleSettings();
            Assert.Contains(word, Detailed(uses, wishlisted: true, s: settings));

            typeof(RuleSettings).GetField(use).SetValue(settings, UseMode.Off);

            Assert.DoesNotContain(word, Detailed(uses, wishlisted: true, s: settings));
            Assert.DoesNotContain(word, Clean(uses, wishlisted: true, s: settings));
            var counted = use == "Quests" ? "flexible"
                : use == "Crafts" ? "craft"
                : use == "Barters" ? "barter"
                : null;
            if (counted != null)
                Assert.DoesNotContain(counted, Clean(uses, wishlisted: true, s: settings));
        }

        [Fact]
        public void NothingToSay()
        {
            var settings = new RuleSettings();

            Assert.Null(TooltipText.Clean(ItemUses.None, new Owned(0, 3, 0, 0), false, false, settings));
            Assert.Null(TooltipText.Detailed(ItemUses.None, new Owned(0, 3, 0, 0), false, settings));
            Assert.Equal("STASH 0\nOn wishlist", Clean(ItemUses.None, wishlisted: true));
            Assert.Equal("STASH 0\n\nOn wishlist", Detailed(ItemUses.None, wishlisted: true));

            settings.Wishlist = UseMode.Off;
            settings.Crafts = UseMode.Off;
            var crafts = new ItemUses { Crafts = new List<CraftUse> { Craft("Item case", 1) } };
            Assert.Null(TooltipText.Clean(crafts, default, true, false, settings));
        }

        [Fact]
        public void TheGamesOwnWordsCanBePutIn()
        {
            var stash = Texts.Stash;
            var onYou = Texts.OnYou;
            try
            {
                Texts.Stash = "LAGER";
                Texts.OnYou = "DABEI";

                Assert.Equal("LAGER 1\nDABEI 2\nOn wishlist",
                    Clean(ItemUses.None, new Owned(0, 1, 0, 2), true));
            }
            finally
            {
                Texts.Stash = stash;
                Texts.OnYou = onYou;
            }
        }

        // ---- What the two tooltips of the game say

        private static string OnMark(string gameText, bool gameSaysNeeded, bool keyHeld, ItemUses uses,
            RuleSettings s = null) =>
            Plain(TooltipText.ForMark(gameText, gameSaysNeeded, uses, default, false, false, keyHeld,
                s ?? new RuleSettings()));

        private static string OnItem(string gameText, bool keyHeld, ItemUses uses, RuleSettings s = null) =>
            Plain(TooltipText.ForItem(gameText, "bolt", uses, default, false, keyHeld, s ?? new RuleSettings()));

        [Fact]
        public void TheCheckmarkTooltipIsCleanAndDetailedWithTheKey()
        {
            var uses = Uses(Quest("Quest one", 2));

            Assert.Equal("2 missing\nQuest one\n\nSTASH 0", OnMark("Item found in raid", false, false, uses));
            Assert.Equal("2 missing\nSTASH 0\n\nNow = 2\nQuest one = 2", OnMark("Item found in raid", false, true, uses));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TheCheckmarkTooltipIsAlwaysDetailedWhenSet(bool keyHeld)
        {
            var settings = new RuleSettings { Tooltip = TooltipMode.Detailed };

            Assert.Equal("2 missing\nSTASH 0\n\nNow = 2\nQuest one = 2",
                OnMark(null, false, keyHeld, Uses(Quest("Quest one", 2)), settings));
        }

        [Theory]
        [InlineData("Item found in raid", false)]
        [InlineData("Item found in raid", true)]
        [InlineData(null, false)]
        [InlineData(null, true)]
        public void TheCheckmarkTooltipOfAnItemWithoutUsesIsTheGamesOwn(string gameText, bool keyHeld)
        {
            Assert.Equal(gameText, OnMark(gameText, false, keyHeld, ItemUses.None));
        }

        [Fact]
        public void WhatTheGameNeedsAnItemForIsNotLost()
        {
            var barter = new ItemUses { Barters = new List<BarterUse> { Barter("Prapor", 1) } };

            Assert.Equal("Fits Gunsmith\nSTASH 0\nAlso: 1 barter", OnMark("Fits Gunsmith", true, false, barter));
            Assert.Equal("Fits Gunsmith\nSTASH 0\n\nBarters Prapor LL1", OnMark("Fits Gunsmith", true, true, barter));
            Assert.Equal("STASH 0\nAlso: 1 barter", OnMark(null, true, false, barter));
        }

        [Theory]
        [InlineData(TooltipMode.Clean)]
        [InlineData(TooltipMode.Detailed)]
        public void TheItemTooltipGetsTheUsesOnlyWithTheKey(TooltipMode mode)
        {
            var uses = Uses(Quest("Quest one", 2));
            var settings = new RuleSettings { Tooltip = mode };

            Assert.Equal("Bolts\n2 missing", OnItem("Bolts", false, uses, settings));
            Assert.Equal("Bolts\n2 missing\nSTASH 0\n\nNow = 2\nQuest one = 2", OnItem("Bolts", true, uses, settings));
            Assert.Equal("Bolts", OnItem("Bolts", true, ItemUses.None, settings));
        }

        [Fact]
        public void TheNumberStandsUnderTheName()
        {
            var uses = Uses(Quest("Quest one", 5, fir: true));
            var settings = new RuleSettings { EnoughColor = "#010203" };
            string With(Owned owned) => TooltipText.ForItem("Bolts", "bolt", uses, owned, true, false, settings);

            Assert.Equal("Bolts\n<b><color=#FFB52E>5 missing</color></b>, <color=#dd831a><nobr>found in raid</nobr></color>",
                With(new Owned(0, 9, 0, 0)));
            Assert.Equal("Bolts\n<b><color=#010203>2 extra</color></b>", With(new Owned(5, 5, 0, 2)));
        }

        [Fact]
        public void WithoutAQuestOrHideoutNeedThereIsOnlyTheName()
        {
            var uses = new ItemUses();
            uses.Flexible.Add(Flexible("Main story", 5));
            uses.Crafts.Add(Craft("Item case", 1));
            uses.Barters.Add(Barter("Prapor", 1));
            var name = new string("Bolts".ToCharArray());

            Assert.Same(name, TooltipText.ForItem(name, "bolt", uses, default, true, false, new RuleSettings()));
            Assert.Same(name, TooltipText.ForItem(name, "bolt", Uses(Quest("Quest one", 1)), default, false, false,
                new RuleSettings { Quests = UseMode.Off }));
            Assert.Same(name, TooltipText.ForItem(name, "bolt", Uses(Quest("Quest one", 1, NeedTime.Later)), default,
                false, false, new RuleSettings { LookAhead = LookAhead.NowOnly }));
        }

        [Theory]
        [InlineData(MarkRules.Roubles)]
        [InlineData(MarkRules.Dollars)]
        [InlineData(MarkRules.Euros)]
        public void MoneyHasNoNumberUnderItsName(string money)
        {
            var uses = Uses(Hideout("Bitcoin Farm 1", 1250000));
            string With(bool key) =>
                Plain(TooltipText.ForItem("Money", money, uses, default, false, key, new RuleSettings()));

            Assert.Equal("Money", With(false));
            Assert.StartsWith("Money\n1,250,000 missing\nSTASH 0\n", With(true));
            Assert.Contains("\nSTASH 1,000,000\n", Detailed(uses, new Owned(0, 1000000, 0, 0)));
        }
    }
}
