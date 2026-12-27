using System.Collections.Generic;
using MoreCheckmarks.Rules;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public class NeedsPayloadTests
    {
        [Fact]
        public void RoundTrip()
        {
            var payload = new NeedsPayload
            {
                Quests = new List<PayloadQuest>
                {
                    new PayloadQuest
                    {
                        Id = "quest",
                        Story = true,
                        HasName = true,
                        Prerequisites = new List<string> { "before" },
                        OtherGate = true,
                        ExclusiveWith = new List<string> { "rival" },
                        Objectives = new List<PayloadObjective>
                        {
                            new PayloadObjective
                            {
                                Id = "objective", Kind = "HandoverItem", Items = new[] { "bolts", "nuts" },
                                Amount = 5, Fir = true
                            }
                        }
                    }
                },
                Crafts = new List<PayloadCraft>
                {
                    new PayloadCraft
                    {
                        Product = "case", Area = 10, Level = 2,
                        Items = new List<PayloadItem> { new PayloadItem { Id = "bolts", Amount = 4 } }
                    }
                },
                Barters = new List<PayloadBarter>
                {
                    new PayloadBarter
                    {
                        TraderId = "trader", TraderName = "Prapor", Level = 3, Product = "rifle",
                        Items = new List<PayloadItem> { new PayloadItem { Id = "salewa", Amount = 2 } }
                    }
                },
                ExcludedQuestIds = new List<string> { "hidden" },
                Ready = true
            };

            var copy = NeedsPayload.FromJson(NeedsPayload.ToJson(payload));

            var quest = Assert.Single(copy.Quests);
            Assert.Equal("quest", quest.Id);
            Assert.True(quest.Story);
            Assert.True(quest.HasName);
            Assert.Equal(new[] { "before" }, quest.Prerequisites);
            Assert.True(quest.OtherGate);
            Assert.Equal(new[] { "rival" }, quest.ExclusiveWith);

            var objective = Assert.Single(quest.Objectives);
            Assert.Equal("objective", objective.Id);
            Assert.Equal("HandoverItem", objective.Kind);
            Assert.Equal(new[] { "bolts", "nuts" }, objective.Items);
            Assert.Equal(5, objective.Amount);
            Assert.True(objective.Fir);

            var craft = Assert.Single(copy.Crafts);
            Assert.Equal("case", craft.Product);
            Assert.Equal(10, craft.Area);
            Assert.Equal(2, craft.Level);
            var ingredient = Assert.Single(craft.Items);
            Assert.Equal("bolts", ingredient.Id);
            Assert.Equal(4, ingredient.Amount);

            var barter = Assert.Single(copy.Barters);
            Assert.Equal("trader", barter.TraderId);
            Assert.Equal("Prapor", barter.TraderName);
            Assert.Equal(3, barter.Level);
            Assert.Equal("rifle", barter.Product);
            var price = Assert.Single(barter.Items);
            Assert.Equal("salewa", price.Id);
            Assert.Equal(2, price.Amount);

            Assert.Equal(new[] { "hidden" }, copy.ExcludedQuestIds);
            Assert.True(copy.Ready);
        }

        [Fact]
        public void MissingListsBecomeEmpty()
        {
            var payload = NeedsPayload.FromJson("{}");

            Assert.False(payload.Ready);
            Assert.Empty(payload.Quests);
            Assert.Empty(payload.Crafts);
            Assert.Empty(payload.Barters);
            Assert.Empty(payload.ExcludedQuestIds);
        }

        [Fact]
        public void NullListsBecomeEmpty()
        {
            var payload = NeedsPayload.FromJson(
                "{\"quests\":[{\"prerequisites\":null,\"exclusiveWith\":null,\"objectives\":[{\"items\":null}]}," +
                "{\"objectives\":null}],\"crafts\":[{\"items\":null}],\"barters\":[{\"items\":null}]," +
                "\"excludedQuestIds\":null}");

            Assert.Empty(payload.Quests[0].Prerequisites);
            Assert.Empty(payload.Quests[0].ExclusiveWith);
            Assert.Empty(Assert.Single(payload.Quests[0].Objectives).Items);
            Assert.Empty(payload.Quests[1].Objectives);
            Assert.Empty(Assert.Single(payload.Crafts).Items);
            Assert.Empty(Assert.Single(payload.Barters).Items);
            Assert.Empty(payload.ExcludedQuestIds);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("null")]
        [InlineData("not json")]
        public void UnreadableJsonThrows(string json)
        {
            Assert.ThrowsAny<System.Exception>(() => NeedsPayload.FromJson(json));
        }
    }
}
