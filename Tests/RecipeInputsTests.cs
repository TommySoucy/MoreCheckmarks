using System.Collections.Generic;
using System.Linq;
using MoreCheckmarks.Rules;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public class RecipeInputsTests
    {
        private static List<PayloadItem> Items(params string[] ids) =>
            ids.Select(id => new PayloadItem { Id = id, Amount = 2 }).ToList();

        private static List<CraftInput> Crafts(PayloadCraft craft, params (int area, int level)[] levels) =>
            RecipeInputs.Crafts(new[] { craft }, levels.ToDictionary(l => l.area, l => l.level),
                id => id == "nameless" ? null : "Name of " + id, id => id != "unknown");

        private static PayloadCraft Craft(int level, string product = "case", params string[] items) => new PayloadCraft
        {
            Product = product,
            Area = 10,
            Level = level,
            Items = Items(items.Length == 0 ? new[] { "bolt" } : items)
        };

        [Theory]
        [InlineData(2, 1, false)]
        [InlineData(2, 2, true)]
        [InlineData(2, 3, true)]
        [InlineData(0, 1, true)]
        [InlineData(0, 0, false)] // an area that is not built makes nothing
        public void CraftNeedsTheAreaLevel(int needed, int current, bool expected)
        {
            var craft = Assert.Single(Crafts(Craft(needed), (10, current)));
            Assert.Equal(expected, craft.Available);
            Assert.Equal("Name of case", craft.ProductLabel);
        }

        [Fact]
        public void CraftOfAnUnknownAreaIsNotAvailable()
        {
            Assert.False(Assert.Single(Crafts(Craft(1), (2, 3))).Available);
        }

        [Fact]
        public void CraftsWithoutItemsOrNameAreDropped()
        {
            Assert.Empty(Crafts(Craft(1, "case", "unknown"), (10, 1)));
            Assert.Empty(Crafts(Craft(1, "nameless"), (10, 1)));
            Assert.Equal("bolt", Assert.Single(Assert.Single(Crafts(Craft(1, "case", "unknown", "bolt"))).Items).ItemId);
        }

        private static List<BarterInput> Barters(string gameName, TraderState? trader, params string[] items) =>
            RecipeInputs.Barters(
                new[] { new PayloadBarter { TraderId = "t", TraderName = "Prapor", Level = 2, Items = Items(items) } },
                trader == null
                    ? new Dictionary<string, TraderState>()
                    : new Dictionary<string, TraderState> { ["t"] = trader.Value },
                id => gameName, id => id != "unknown");

        [Theory]
        [InlineData(1, true, false, false)]
        [InlineData(2, true, false, true)]
        [InlineData(3, true, false, true)]
        [InlineData(2, false, false, false)] // not unlocked yet
        [InlineData(2, true, true, false)] // switched off
        public void BarterNeedsAnOpenTraderAndTheLoyaltyLevel(int loyalty, bool unlocked, bool disabled, bool expected)
        {
            var barter = Assert.Single(Barters("Prapor (fr)", new TraderState(loyalty, unlocked, disabled), "bolt"));
            Assert.Equal((expected, 2, "Prapor (fr)"), (barter.Available, barter.Level, barter.TraderLabel));
        }

        [Fact]
        public void BarterOfAnUnknownTraderIsNotAvailable()
        {
            Assert.False(Assert.Single(Barters("Prapor", null, "bolt")).Available);
        }

        [Fact]
        public void TraderWithoutAGameNameKeepsTheNameOfTheServer()
        {
            Assert.Equal("Prapor", Assert.Single(Barters(null, null, "bolt")).TraderLabel);
        }

        [Fact]
        public void BartersWithoutItemsAreDropped()
        {
            Assert.Empty(Barters("Prapor", null, "unknown"));
        }

        [Theory]
        [InlineData("Constructing", true)]
        [InlineData("ReadyToInstallConstruct", true)]
        [InlineData("Upgrading", true)]
        [InlineData("ReadyToInstallUpgrade", true)]
        [InlineData("AutoUpgrading", true)]
        [InlineData("LockedToConstruct", false)]
        [InlineData("ReadyToConstruct", false)]
        [InlineData("LockedToUpgrade", false)]
        [InlineData("ReadyToUpgrade", false)]
        [InlineData("NoFutureUpgrades", false)]
        [InlineData("NotSet", false)]
        public void ItemsAreSpentWhileALevelIsBuilt(string status, bool expected)
        {
            Assert.Equal(expected, RecipeInputs.IsBeingBuilt(status));
        }
    }
}
