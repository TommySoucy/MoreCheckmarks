using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public class QuestReachTests
    {
        private static Dictionary<string, List<string[]>> Waiting(params (string Id, string[][] Needs)[] quests) =>
            quests.ToDictionary(quest => quest.Id, quest => quest.Needs.ToList());

        private static string[] Find(string[] neverOffered, Dictionary<string, List<string[]>> waiting) =>
            QuestReach.OutOfReach(neverOffered, waiting).OrderBy(id => id).ToArray();

        [Fact]
        public void QuestsThatAreNeverOfferedAreOutOfReach() =>
            Assert.Equal(new[] { "gone" }, Find(new[] { "gone" }, Waiting(("open", new string[0][]))));

        [Fact]
        public void SoIsEveryQuestBehindOneInAnyOrder() =>
            Assert.Equal(new[] { "first", "gone", "second" }, Find(new[] { "gone" }, Waiting(
                ("second", new[] { new[] { "first" } }),
                ("first", new[] { new[] { "done later" }, new[] { "gone" } }),
                ("other", new[] { new[] { "done later" } }))));

        [Fact]
        public void AnotherQuestThatAlsoOpensItKeepsItInReach() =>
            Assert.Equal(new[] { "gone" }, Find(new[] { "gone" }, Waiting(
                ("either", new[] { new[] { "gone", "still there" } }))));

        [Fact]
        public void AConditionWithoutQuestsBlocksNothing() =>
            Assert.Equal(new[] { "gone" }, Find(new[] { "gone" }, Waiting(("odd", new[] { new string[0] }))));

        [Fact]
        public void QuestsThatNeedEachOtherDoNotHangIt() =>
            Assert.Empty(Find(new string[0], Waiting(
                ("a", new[] { new[] { "b" } }), ("b", new[] { new[] { "a" } }))));
    }
}
