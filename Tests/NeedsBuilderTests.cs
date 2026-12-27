using System.Collections.Generic;
using System.Linq;
using MoreCheckmarks.Rules;
using Xunit;

namespace MoreCheckmarks.Tests
{
    public class NeedsBuilderTests
    {
        private static QuestInput Quest(string id, NeedTime time, params ObjectiveInput[] objectives) => new QuestInput
        {
            Id = id,
            Name = "Quest " + id,
            Time = time,
            Objectives = objectives.ToList(),
            Prerequisites = new List<string>(),
            ExclusiveWith = new List<string>()
        };

        private static ObjectiveInput Objective(ObjectiveKind kind, string item, int amount, int done, bool fir) =>
            new ObjectiveInput
            {
                Id = kind + " " + item,
                Kind = kind,
                ItemIds = new[] { item },
                Amount = amount,
                Done = done,
                Fir = fir
            };

        private static ObjectiveInput Hand(string item, int amount, int done = 0, bool fir = false) =>
            Objective(ObjectiveKind.Handover, item, amount, done, fir);

        private static ObjectiveInput Find(string item, int amount, int done = 0, bool fir = false) =>
            Objective(ObjectiveKind.Find, item, amount, done, fir);

        private static HideoutLevelInput Level(int level, int current, bool met = true, bool upgrading = false,
            string item = "bolt", int amount = 4) => new HideoutLevelInput
        {
            AreaId = "10",
            Label = "Workbench",
            Level = level,
            CurrentLevel = current,
            Upgrading = upgrading,
            OtherRequirementsMet = met,
            Items = new List<ItemAmount> { new ItemAmount { ItemId = item, Amount = amount } }
        };

        private static NeedsIndex Build(QuestInput[] quests = null, HideoutLevelInput[] levels = null,
            CraftInput[] crafts = null, BarterInput[] barters = null, params string[] excluded) =>
            NeedsBuilder.Build(quests ?? new QuestInput[0], levels ?? new HideoutLevelInput[0],
                crafts ?? new CraftInput[0], barters ?? new BarterInput[0], new HashSet<string>(excluded));

        private static NeedsIndex Build(params QuestInput[] quests) => Build(quests, null);

        private static List<Need> Needs(NeedsIndex index, string item = "bolt") => index.For(item).Needs;

        [Fact]
        public void HandedInItemsAreSubtracted()
        {
            var need = Assert.Single(Needs(Build(Quest("A", NeedTime.Now, Hand("bolt", 5, done: 2)))));

            Assert.Equal("bolt", need.ItemId);
            Assert.Equal(3, need.Amount);
            Assert.False(need.Fir);
            Assert.Equal(NeedTime.Now, need.Time);
            Assert.Equal(NeedSource.Quest, need.Source);
            Assert.Equal("Quest A", need.Label);
            Assert.Null(need.Steps);
        }

        [Fact]
        public void FinishedObjectiveIsNoNeed()
        {
            var objective = Hand("bolt", 5);
            objective.Finished = true;

            Assert.Empty(Needs(Build(Quest("A", NeedTime.Now, objective))));
        }

        [Fact]
        public void FindWithSameHandoverCountsOnce()
        {
            var index = Build(Quest("A", NeedTime.Now, Find("bolt", 5), Hand("bolt", 5)));

            Assert.Equal(5, Assert.Single(Needs(index)).Amount);
        }

        [Fact]
        public void FindWithOtherAmountIsKept()
        {
            var index = Build(Quest("A", NeedTime.Now, Find("bolt", 2), Hand("bolt", 5)));

            Assert.Equal(7, Assert.Single(Needs(index)).Amount);
        }

        [Fact]
        public void LoneFindIgnoresProgress()
        {
            var index = Build(Quest("A", NeedTime.Now, Find("bolt", 5, done: 3)));

            Assert.Equal(5, Assert.Single(Needs(index)).Amount);
        }

        [Fact]
        public void FindWithSameHandoverOfSeveralItemsCountsOnce()
        {
            var find = Find("bolt", 5);
            find.ItemIds = new[] { "bolt", "nut" };
            var hand = Hand("bolt", 5);
            hand.ItemIds = new[] { "nut", "bolt" };

            var index = Build(Quest("A", NeedTime.Now, find, hand));

            Assert.Equal(5, Assert.Single(index.For("bolt").Flexible).Amount);
            Assert.Single(index.For("nut").Flexible);
        }

        [Theory]
        [InlineData(ObjectiveKind.Leave)]
        [InlineData(ObjectiveKind.Beacon)]
        public void PlacedItemsAreSubtracted(ObjectiveKind kind)
        {
            var index = Build(Quest("A", NeedTime.Now, Objective(kind, "bolt", 5, 2, false)));

            Assert.Equal(3, Assert.Single(Needs(index)).Amount);
        }

        [Fact]
        public void SeveralItemsBecomeFlexible()
        {
            var objective = Hand("bolt", 5, fir: true);
            objective.ItemIds = new[] { "bolt", "nut", "bolt" };

            var index = Build(Quest("A", NeedTime.Now, objective));

            var flexible = Assert.Single(index.For("bolt").Flexible);
            Assert.Same(flexible, Assert.Single(index.For("nut").Flexible));
            Assert.Equal(new[] { "bolt", "nut" }, flexible.ItemIds);
            Assert.Equal(5, flexible.Amount);
            Assert.True(flexible.Fir);
            Assert.Equal(NeedTime.Now, flexible.Time);
            Assert.Equal("Quest A", flexible.Label);
            Assert.Empty(Needs(index));
            Assert.Empty(Needs(index, "nut"));
        }

        [Fact]
        public void NextLevelIsNowOnlyWhenRestIsMet()
        {
            var met = Assert.Single(Needs(Build(levels: new[] { Level(2, 1) })));
            Assert.Equal(NeedTime.Now, met.Time);
            Assert.Equal(NeedSource.Hideout, met.Source);
            Assert.Equal("Workbench 2", met.Label);
            Assert.Equal(4, met.Amount);
            Assert.Equal(1, met.Steps);

            var notMet = Assert.Single(Needs(Build(levels: new[] { Level(2, 1, met: false) })));
            Assert.Equal(NeedTime.Later, notMet.Time);

            var further = Assert.Single(Needs(Build(levels: new[] { Level(3, 1) })));
            Assert.Equal(NeedTime.Later, further.Time);
            Assert.Equal(2, further.Steps);
        }

        [Fact]
        public void LevelBeingBuiltDoesNotCount()
        {
            var index = Build(levels: new[] { Level(2, 1, upgrading: true), Level(3, 1, upgrading: true) });

            var need = Assert.Single(Needs(index));
            Assert.Equal("Workbench 3", need.Label);
            Assert.Equal(NeedTime.Later, need.Time);
        }

        [Fact]
        public void ReachedLevelsDoNotCount()
        {
            Assert.Empty(Needs(Build(levels: new[] { Level(1, 1) })));
        }

        [Fact]
        public void NamelessStoryStepsMerge()
        {
            var gated = Quest("A", NeedTime.Later, Hand("bolt", 5));
            gated.OtherGate = true;
            var near = Quest("B", NeedTime.Later, Hand("bolt", 3));
            near.Prerequisites.Add("C");
            gated.Story = near.Story = true;
            gated.Name = near.Name = null;

            var need = Assert.Single(Needs(Build(gated, near, Quest("C", NeedTime.Now))));

            Assert.Equal("Main story", need.Label);
            Assert.Equal(8, need.Amount);
            Assert.Equal(1, need.Steps);
        }

        [Fact]
        public void MergedNeedsTakeTheFewestSteps()
        {
            var far = Quest("A", NeedTime.Later, Hand("bolt", 1));
            far.Prerequisites.Add("C");
            var near = Quest("B", NeedTime.Later, Hand("bolt", 1));
            var gated = Quest("D", NeedTime.Later, Hand("bolt", 1));
            gated.OtherGate = true;
            far.Name = near.Name = gated.Name = "Same";

            var need = Assert.Single(Needs(Build(far, near, gated, Quest("C", NeedTime.Now))));

            Assert.Equal(3, need.Amount);
            Assert.Equal(0, need.Steps);
        }

        [Fact]
        public void FoundInRaidAndTimeAreKeptApart()
        {
            var index = Build(
                Quest("A", NeedTime.Now, Hand("bolt", 1), Hand("bolt", 2, fir: true)),
                Quest("B", NeedTime.Later, Hand("bolt", 4)));

            Assert.Equal(new long[] { 1, 2, 4 }, Needs(index).Select(need => need.Amount).OrderBy(amount => amount));
        }

        [Fact]
        public void NamelessNormalQuestIsHiddenQuest()
        {
            var quest = Quest("A", NeedTime.Now, Hand("bolt", 1));
            quest.Name = null;

            Assert.Equal("Hidden quest", Assert.Single(Needs(Build(quest))).Label);
        }

        [Fact]
        public void ExclusiveQuestsCountOnce()
        {
            var a = Quest("A", NeedTime.Later, Hand("bolt", 3));
            var b = Quest("B", NeedTime.Later, Hand("bolt", 10));
            a.ExclusiveWith.Add("B");
            b.ExclusiveWith.Add("A");

            var need = Assert.Single(Needs(Build(a, b)));

            Assert.Equal("Quest B", need.Label);
            Assert.Equal(10, need.Amount);
        }

        [Fact]
        public void ExclusiveQuestInProgressWins()
        {
            var a = Quest("A", NeedTime.Now, Hand("bolt", 3));
            var b = Quest("B", NeedTime.Later, Hand("bolt", 10));
            a.ExclusiveWith.Add("B");
            b.ExclusiveWith.Add("A");

            var need = Assert.Single(Needs(Build(b, a)));

            Assert.Equal("Quest A", need.Label);
            Assert.Equal(3, need.Amount);
        }

        [Fact]
        public void ExclusiveQuestsOnlyCompeteForTheSameItem()
        {
            var a = Quest("A", NeedTime.Later, Hand("bolt", 3), Hand("nut", 1));
            var b = Quest("B", NeedTime.Later, Hand("bolt", 10));
            a.ExclusiveWith.Add("B");
            var either = Hand("bolt", 2);
            either.ItemIds = new[] { "bolt", "nut" };
            a.Objectives.Add(either);

            var index = Build(a, b);

            Assert.Equal("Quest B", Assert.Single(Needs(index)).Label);
            Assert.Equal("Quest A", Assert.Single(Needs(index, "nut")).Label);
            Assert.Single(index.For("bolt").Flexible);
        }

        [Fact]
        public void ExcludedQuestNeverCounts()
        {
            var either = Hand("bolt", 2);
            either.ItemIds = new[] { "bolt", "nut" };

            var index = Build(new[] { Quest("A", NeedTime.Now, Hand("bolt", 1), either) }, excluded: "A");

            Assert.Empty(Needs(index));
            Assert.Empty(index.For("bolt").Flexible);
        }

        [Fact]
        public void FirstQuestWithAnIdCounts()
        {
            var index = Build(
                Quest("A", NeedTime.Now, Hand("bolt", 1)),
                Quest("A", NeedTime.Now, Hand("bolt", 7)));

            Assert.Equal(1, Assert.Single(Needs(index)).Amount);
        }

        private static Dictionary<string, QuestInput> Chain()
        {
            var b = Quest("B", NeedTime.Later);
            b.Prerequisites.Add("A");
            var c = Quest("C", NeedTime.Later);
            c.Prerequisites.Add("B");
            return new Dictionary<string, QuestInput> { { "B", b }, { "C", c } };
        }

        [Fact]
        public void DistanceCountsUnfinishedOnly()
        {
            Assert.Equal(1, QuestDistance.Compute("C", Chain(), new HashSet<string>()));
        }

        [Fact]
        public void DistanceIsUnknownBehindAGate()
        {
            var quests = Chain();
            quests["B"].OtherGate = true;

            Assert.Null(QuestDistance.Compute("C", quests, new HashSet<string>()));
            Assert.Null(QuestDistance.Compute("B", quests, new HashSet<string>()));
        }

        [Fact]
        public void DistanceIsUnknownBehindAnExcludedQuest()
        {
            // "A" is not in the unfinished quests, but an excluded quest is never taken as finished.
            Assert.Null(QuestDistance.Compute("C", Chain(), new HashSet<string> { "A" }));
        }

        [Fact]
        public void DistanceDoesNotCountTheQuestItself()
        {
            var quests = Chain();
            quests["B"].Prerequisites.Add("C");

            Assert.Equal(1, QuestDistance.Compute("C", quests, new HashSet<string>()));
        }

        [Fact]
        public void CraftsAndBartersAreListedPerItem()
        {
            var items = new List<ItemAmount>
            {
                new ItemAmount { ItemId = "bolt", Amount = 2 },
                new ItemAmount { ItemId = "bolt", Amount = 3 }
            };

            var index = Build(
                crafts: new[] { new CraftInput { ProductLabel = "Case", Available = true, Items = items } },
                barters: new[] { new BarterInput { TraderLabel = "Prapor", Level = 2, Available = true, Items = items } });

            var craft = Assert.Single(index.For("bolt").Crafts);
            Assert.Equal("Case", craft.ProductLabel);
            Assert.Equal(5, craft.Amount);
            Assert.True(craft.Available);
            var barter = Assert.Single(index.For("bolt").Barters);
            Assert.Equal("Prapor", barter.TraderLabel);
            Assert.Equal(2, barter.Level);
            Assert.True(barter.Available);
            Assert.Empty(Needs(index));
        }

        [Fact]
        public void UnknownItemHasNoUses()
        {
            var index = Build();

            Assert.Same(ItemUses.None, index.For("bolt"));
            Assert.Same(ItemUses.None, index.For(null));
            Assert.Empty(ItemUses.None.Needs);
            Assert.Empty(ItemUses.None.Flexible);
            Assert.Empty(ItemUses.None.Crafts);
            Assert.Empty(ItemUses.None.Barters);
        }

        [Fact]
        public void BrokenQuestIsSkipped()
        {
            var noObjectives = Quest("A", NeedTime.Now);
            noObjectives.Objectives = null;
            noObjectives.Prerequisites = null;
            noObjectives.ExclusiveWith = null;
            var noIds = Hand("bolt", 1);
            noIds.ItemIds = null;
            var emptyIds = Hand("bolt", 1);
            emptyIds.ItemIds = new string[0];
            var nullId = Hand("bolt", 2);
            nullId.ItemIds = new[] { null, "bolt" };
            var broken = Quest("B", NeedTime.Later, noIds, emptyIds, nullId, Hand("bolt", 0), null);
            broken.Prerequisites = null;
            broken.ExclusiveWith = null;

            var index = Build(noObjectives, broken, null, Quest("C", NeedTime.Now, Hand("bolt", 5)));

            Assert.Equal(new long[] { 2, 5 }, Needs(index).Select(need => need.Amount).OrderBy(amount => amount));
            Assert.Empty(index.For("bolt").Flexible);
        }
    }
}
