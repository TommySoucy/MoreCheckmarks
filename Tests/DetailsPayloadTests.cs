using System.Collections.Generic;
using System.Text.Json;
using MoreCheckmarks.Rules;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public class DetailsPayloadTests
    {
        [Fact]
        public void Everything_arrives_as_it_was_sent()
        {
            var sent = new DetailsPayload
            {
                Ready = true,
                Crafts =
                {
                    new DetailsCraft
                    {
                        Product = "p", Amount = 2, Area = 10, Level = 3, Seconds = 90, Locked = true, QuestId = "q",
                        Items = { new DetailsItem { Id = "i", Amount = 4 }, new DetailsItem { Id = "t", Amount = 1, Tool = true }, new DetailsItem { Id = "f", Amount = 1, Percent = 66 } }
                    }
                },
                Offers =
                {
                    new DetailsOffer
                    {
                        TraderId = "x", Level = 2, Product = "p", Locked = true, QuestId = "q", OnStart = true,
                        Price = { new DetailsItem { Id = "m", Amount = 1500 }, new DetailsItem { Id = "d", Amount = 3, Side = "Any", FromLevel = 15 } }
                    }
                },
                Rewards = { new DetailsReward { QuestId = "q", ItemId = "i", Amount = 3, OnStart = true } },
                Quests =
                {
                    new DetailsQuest
                    {
                        Id = "q", TraderId = "x", Gates = { new Gate { Kind = Gate.Standing, Target = "x", Value = .5 }, new Gate { Kind = Gate.MoreQuests, Target = "x", Value = 2, Counting = new List<string> { "r" } } }
                    }
                },
                Dogtags = { ["d"] = "Usec" }
            };

            var got = DetailsPayload.FromJson(DetailsPayload.ToJson(sent));

            Assert.True(got.Ready);
            Assert.Equal(JsonSerializer.Serialize(sent), JsonSerializer.Serialize(got));
            Assert.True(got.Crafts[0].Locked);
            Assert.True(got.Crafts[0].Items[1].Tool);
            Assert.True(got.Offers[0].OnStart);
            Assert.Equal(.5, got.Quests[0].Gates[0].Value);
            Assert.Equal("Usec", got.Dogtags["d"]);
            Assert.Equal((66, "Any", 15, "r"), (got.Crafts[0].Items[2].Percent, got.Offers[0].Price[1].Side,
                got.Offers[0].Price[1].FromLevel, got.Quests[0].Gates[1].Counting[0]));
        }

        [Fact]
        public void No_list_is_null()
        {
            var got = DetailsPayload.FromJson(
                "{\"crafts\":[{\"items\":null}],\"offers\":[{\"price\":null}],\"rewards\":null,\"quests\":[{\"gates\":null}],\"dogtags\":null}");

            Assert.False(got.Ready);
            Assert.Empty(got.Crafts[0].Items);
            Assert.Empty(got.Dogtags);
            Assert.Empty(got.Offers[0].Price);
            Assert.Empty(got.Rewards);
            Assert.Empty(got.Quests[0].Gates);
        }

        [Fact]
        public void Null_is_no_payload() => Assert.Throws<JsonException>(() => DetailsPayload.FromJson("null"));
    }
}
