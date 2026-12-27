using MoreCheckmarks.Rules;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public class OwnedCountsTests
    {
        private static OwnedCounts AtMenu()
        {
            var counts = new OwnedCounts();
            counts.Begin();
            counts.AddStash("bolt", 10, false);
            counts.AddStash("bolt", 2, true);
            counts.AddOnYou("bolt", 3, true);
            counts.CommitMenu();
            return counts;
        }

        [Fact]
        public void MenuCountsStashAndEquipment()
        {
            Assert.Equal(new Owned(2, 12, 3, 3), AtMenu().For("bolt"));
            Assert.Equal(default, AtMenu().For("nut"));
            Assert.Equal(default, AtMenu().For(null));
        }

        [Fact]
        public void NextMenuCountReplacesTheLast()
        {
            var counts = AtMenu();
            counts.Begin();
            counts.AddStash("bolt", 1, false);
            counts.CommitMenu();
            Assert.Equal(new Owned(0, 1, 0, 0), counts.For("bolt"));
        }

        [Fact]
        public void CountThatIsNotCommittedChangesNothing()
        {
            var counts = AtMenu();
            counts.Begin();
            counts.AddStash("bolt", 1, false);
            Assert.Equal(12, counts.For("bolt").StashTotal);
        }

        [Fact]
        public void RaidKeepsTheStashAndCountsWhatYouCarry()
        {
            var counts = AtMenu();
            counts.Begin();
            counts.AddOnYou("bolt", 5, false);
            counts.CommitRaid(false);
            Assert.Equal(new Owned(2, 12, 0, 5), counts.For("bolt"));

            counts.Begin();
            counts.CommitRaid(false);
            Assert.Equal(new Owned(2, 12, 0, 0), counts.For("bolt"));
        }

        [Fact]
        public void ScavRaidKeepsTheGearOfThePmcAtHome()
        {
            var counts = AtMenu();
            for (var i = 0; i < 2; i++)
            {
                counts.Begin();
                counts.AddOnYou("bolt", 1, true);
                counts.CommitRaid(true);
                Assert.Equal(new Owned(5, 15, 1, 1), counts.For("bolt"));
            }
        }

        [Fact]
        public void MenuAfterARaidForgetsTheRaid()
        {
            var counts = AtMenu();
            counts.Begin();
            counts.AddOnYou("nut", 5, false);
            counts.CommitRaid(true);
            counts.Begin();
            counts.AddOnYou("bolt", 4, false);
            counts.CommitMenu();
            Assert.Equal(new Owned(0, 0, 0, 4), counts.For("bolt"));
            Assert.Equal(default, counts.For("nut"));
        }

        [Fact]
        public void ItemWithoutAnIdDoesNotStopTheCount()
        {
            var counts = new OwnedCounts();
            counts.Begin();
            counts.AddStash(null, 1, false);
            counts.AddStash("bolt", 1, false);
            counts.CommitMenu();
            Assert.Equal(1, counts.For("bolt").Total);
        }

        [Fact]
        public void ClearForgetsEverything()
        {
            var counts = AtMenu();
            counts.Clear();
            Assert.Equal(default, counts.For("bolt"));
        }
    }
}
