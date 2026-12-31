using System.Collections.Generic;
using System.Linq;
using MoreCheckmarks.Rules;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public class QuestInputsTests
    {
        private static KnownQuest Known(string id, string status, string name = "Known name") => new KnownQuest
        {
            Id = id,
            Status = status,
            Name = name,
            Objectives = new List<ObjectiveInput>
            {
                new ObjectiveInput { Id = "o", Kind = ObjectiveKind.Handover, ItemIds = new[] { "bolt" }, Amount = 5 }
            }
        };

        private static PayloadQuest Sent(string id, bool hasName = true, bool story = false) => new PayloadQuest
        {
            Id = id,
            HasName = hasName,
            Story = story,
            Prerequisites = new List<string> { "before" },
            OtherGate = true,
            ExclusiveWith = new List<string> { "rival" },
            Objectives = new List<PayloadObjective>
            {
                new PayloadObjective { Id = "o", Kind = "HandoverItem", Items = new[] { "bolt" }, Amount = 7, Fir = true }
            }
        };

        private static ServerQuests Server(params PayloadQuest[] quests) =>
            new ServerQuests(quests, new string[0], id => "Name of " + id, id => id != "unknown");

        private static readonly Dictionary<string, TraderState> NoTraders = new Dictionary<string, TraderState>();

        private static Dictionary<string, TraderState> Trader(string id, bool unlocked) =>
            new Dictionary<string, TraderState> { [id] = new TraderState(1, unlocked, false) };

        private static QuestInput FromTrader(string status, string traderId, bool unlocked, bool story = false)
        {
            var known = Known("a", status);
            known.TraderId = traderId;
            known.Story = story;
            return Assert.Single(QuestInputs.Merge(new[] { known }, ServerQuests.None, Trader(traderId, unlocked)));
        }

        private static ObjectiveInput Objective(IEnumerable<string> items, double amount = 1, double done = 0) =>
            QuestInputs.Objective("o", ObjectiveKind.Handover, items, amount, done, false, false,
                id => id != "unknown");

        [Theory]
        [InlineData("Started", NeedTime.Now)]
        [InlineData("AvailableForFinish", NeedTime.Now)]
        [InlineData("AvailableForStart", NeedTime.Now)]
        [InlineData("FailRestartable", NeedTime.Now)]
        [InlineData("Locked", NeedTime.Later)]
        [InlineData("AvailableAfter", NeedTime.Later)]
        [InlineData("AutoStart", NeedTime.Later)]
        [InlineData("Success", null)]
        [InlineData("Fail", null)]
        [InlineData("MarkedAsFailed", null)]
        [InlineData("Expired", null)]
        public void StatusDecidesTheTime(string status, NeedTime? expected)
        {
            Assert.Equal(expected, QuestInputs.TimeOf(status, false));
        }

        [Theory]
        [InlineData("Started", NeedTime.Now)]
        [InlineData("AvailableForFinish", NeedTime.Now)]
        [InlineData("AvailableForStart", null)]
        [InlineData("FailRestartable", null)]
        [InlineData("Locked", null)]
        [InlineData("AvailableAfter", null)]
        [InlineData("Expired", null)]
        public void DailyQuestsCountOnlyOnceAccepted(string status, NeedTime? expected)
        {
            Assert.Equal(expected, QuestInputs.TimeOf(status, true));
        }

        [Theory]
        [InlineData("AvailableForStart", false, NeedTime.Later)]
        [InlineData("FailRestartable", false, NeedTime.Later)]
        [InlineData("AvailableForStart", true, NeedTime.Now)]
        [InlineData("Started", false, NeedTime.Now)]
        [InlineData("AvailableForFinish", false, NeedTime.Now)]
        public void QuestOfALockedTraderIsLaterUntilItIsAccepted(string status, bool unlocked, NeedTime expected)
        {
            var quest = FromTrader(status, "jaeger", unlocked);

            Assert.Equal(expected, quest.Time);
            Assert.Equal(expected == NeedTime.Later, quest.OtherGate); // or it would be "0 quests away"
        }

        [Theory]
        [InlineData("656f0f98d80a697f855d34b1")]
        [InlineData("638f541a29ffd1183d187f57")]
        public void TradersInTheRaidStayLockedButGiveTheirQuests(string traderId)
        {
            Assert.Equal(NeedTime.Now, FromTrader("AvailableForStart", traderId, false).Time);
        }

        [Fact]
        public void StoryQuestsDoNotWaitForTheirTrader()
        {
            Assert.Equal(NeedTime.Now, FromTrader("AvailableForStart", "jaeger", false, true).Time);
        }

        [Fact]
        public void QuestOfAnUnknownTraderKeepsItsTime()
        {
            var known = Known("a", "AvailableForStart");
            known.TraderId = "nobody";
            Assert.Equal(NeedTime.Now, QuestInputs.Merge(new[] { known }, ServerQuests.None, NoTraders).Single().Time);
        }

        [Fact]
        public void KnownQuestTakesTheRestFromTheServer()
        {
            var quest = Assert.Single(QuestInputs.Merge(new[] { Known("a", "Started") }, Server(Sent("a", story: true)), NoTraders));

            Assert.Equal(NeedTime.Now, quest.Time);
            Assert.Equal("Known name", quest.Name);
            Assert.Equal(5, Assert.Single(quest.Objectives).Amount);
            Assert.True(quest.Story);
            Assert.True(quest.OtherGate);
            Assert.Equal(new[] { "before" }, quest.Prerequisites);
            Assert.Equal(new[] { "rival" }, quest.ExclusiveWith);
        }

        [Fact]
        public void KnownQuestStandsOnItsOwnWithoutTheServer()
        {
            var known = Known("a", "Started");
            known.Story = true;
            var quest = Assert.Single(QuestInputs.Merge(new[] { known }, ServerQuests.None, NoTraders));

            Assert.Equal("Known name", quest.Name);
            Assert.True(quest.Story);
            Assert.False(quest.OtherGate);
            Assert.Empty(quest.Prerequisites);
            Assert.Empty(quest.ExclusiveWith);
        }

        [Fact]
        public void NameIsHiddenWhenTheServerSaysThereIsNone()
        {
            Assert.Null(QuestInputs.Merge(new[] { Known("a", "Started") }, Server(Sent("a", false)), NoTraders).Single().Name);
            Assert.Null(QuestInputs.Merge(new KnownQuest[0], Server(Sent("a", false)), NoTraders).Single().Name);
        }

        [Fact]
        public void MissingNameIsAskedForAgainUntilItIsThere()
        {
            string name = null;
            var asked = 0;
            var server = new ServerQuests(new[] { Sent("a"), Sent("hidden", false) }, new string[0],
                id =>
                {
                    asked++;
                    return name;
                }, id => true);

            string NameOfA() => QuestInputs.Merge(new KnownQuest[0], server, NoTraders).Single(q => q.Id == "a").Name;

            Assert.Null(NameOfA());
            name = "At last";
            Assert.Equal("At last", NameOfA());
            var before = asked;
            Assert.Equal("At last", NameOfA());
            Assert.Equal(before, asked);
            Assert.Null(QuestInputs.Merge(new KnownQuest[0], server, NoTraders).Single(q => q.Id == "hidden").Name);
        }

        [Fact]
        public void UnknownQuestsComeFromTheServerAsLater()
        {
            var quest = Assert.Single(QuestInputs.Merge(new KnownQuest[0], Server(Sent("b")), NoTraders));

            Assert.Equal(NeedTime.Later, quest.Time);
            Assert.Equal("Name of b", quest.Name);
            var objective = Assert.Single(quest.Objectives);
            Assert.Equal((7, 0, true, false), (objective.Amount, objective.Done, objective.Fir, objective.Finished));
        }

        [Theory]
        [InlineData("Success")]
        [InlineData("Fail")]
        [InlineData("Expired")]
        public void FinishedQuestDoesNotComeBackFromTheServer(string status)
        {
            Assert.Empty(QuestInputs.Merge(new[] { Known("a", status) }, Server(Sent("a")), NoTraders));
        }

        [Fact]
        public void QuestsThatFailedAreExcludedSoThatNoDistanceCountsThemAsDone()
        {
            var server = new ServerQuests(new PayloadQuest[0], new[] { "event" }, id => id, id => true);
            var excluded = QuestInputs.Excluded(
                new[] { Known("done", "Success"), Known("failed", "Fail"), Known("late", "Expired"),
                    Known("marked", "MarkedAsFailed"), Known("again", "FailRestartable") }, server);

            Assert.Equal(new[] { "event", "failed", "late", "marked" }, excluded.OrderBy(id => id));
        }

        [Fact]
        public void OtherObjectiveKindsAreIgnored()
        {
            var sent = Sent("a");
            sent.Objectives.Add(new PayloadObjective { Id = "x", Kind = "SellItemToTrader", Items = new[] { "bolt" }, Amount = 1 });
            sent.Objectives.Add(new PayloadObjective { Id = "y", Kind = "PlaceBeacon", Items = new[] { "bolt" }, Amount = 1 });

            var kinds = QuestInputs.Merge(new KnownQuest[0], Server(sent), NoTraders).Single().Objectives.Select(o => o.Kind);
            Assert.Equal(new[] { ObjectiveKind.Handover, ObjectiveKind.Beacon }, kinds);
        }

        [Fact]
        public void ItemsThatCannotBeUsedAreLeftOut()
        {
            Assert.Equal(new[] { "bolt" }, Objective(new[] { "unknown", "bolt", null }).ItemIds);
            Assert.Null(Objective(new[] { "unknown" }));
            Assert.Null(Objective(null));
        }

        [Fact]
        public void AmountsAreRoundedInFavourOfTheNeed()
        {
            var objective = Objective(new[] { "bolt" }, 2.5, 1.9);
            Assert.Equal((3, 1), (objective.Amount, objective.Done));
            Assert.Equal(int.MaxValue, Objective(new[] { "bolt" }, 1e12).Amount);
            Assert.Null(Objective(new[] { "bolt" }, 0));
        }
    }
}
