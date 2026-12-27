using System.Collections.Generic;
using System.Linq;
using MoreCheckmarks.Rules;
using Xunit;

namespace MoreCheckmarks.Tests
{
    /// <summary>A small world for the page: ids are also the names.</summary>
    internal sealed class PageSetup
    {
        public readonly List<QuestInput> Quests = new List<QuestInput>();
        public readonly List<HideoutLevelInput> Levels = new List<HideoutLevelInput>();
        public readonly HashSet<string> NotExamined = new HashSet<string>();
        public readonly HashSet<string> Excluded = new HashSet<string>();
        public readonly Dictionary<string, Owned> Owned = new Dictionary<string, Owned>();
        public readonly Dictionary<string, string> Status = new Dictionary<string, string>();
        public readonly Dictionary<int, int> Areas = new Dictionary<int, int>();
        public readonly Dictionary<string, TraderState> Traders = new Dictionary<string, TraderState>();
        public readonly RuleSettings Settings = new RuleSettings();
        public DetailsPayload Details = new DetailsPayload { Ready = true };
        public bool Failed;
        public int PlayerLevel = 10;

        public PageSetup Quest(string id, NeedTime time = NeedTime.Later, string item = null, int amount = 1,
            bool fir = false, string[] before = null, bool gate = false, string name = "", bool story = false,
            params Gate[] gates) => QuestFor(id, item == null ? null : new[] { item }, time, amount, fir, before, gate,
            name, story, gates);

        public PageSetup QuestFor(string id, string[] items, NeedTime time = NeedTime.Later, int amount = 1,
            bool fir = false, string[] before = null, bool gate = false, string name = "", bool story = false,
            params Gate[] gates)
        {
            Quests.Add(new QuestInput
            {
                Id = id, Name = name == "" ? id : name, Story = story, Time = time, OtherGate = gate || gates.Length > 0,
                Prerequisites = (before ?? new string[0]).ToList(),
                Objectives = items == null
                    ? new List<ObjectiveInput>()
                    : new List<ObjectiveInput>
                    {
                        new ObjectiveInput { Id = id, Kind = ObjectiveKind.Handover, ItemIds = items, Amount = amount, Fir = fir }
                    }
            });
            if (name == "") Details.Quests.Add(new DetailsQuest { Id = id, TraderId = "Prapor", Gates = gates.ToList() });
            return this;
        }

        public PageWorld World()
        {
            var unfinished = Quests.Where(q => !Excluded.Contains(q.Id)).ToDictionary(q => q.Id);
            return new PageWorld
            {
                Index = NeedsBuilder.Build(Quests, Levels, new CraftInput[0], new BarterInput[0], Excluded),
                Quests = unfinished,
                ExcludedQuests = Excluded,
                Details = Details == null ? null : new PageDetails(Details),
                DetailsFailed = Failed,
                AreaLevels = Areas,
                Traders = Traders,
                PlayerLevel = PlayerLevel,
                Settings = Settings,
                StatusOf = id => Status.GetValueOrDefault(id),
                OwnedOf = id => Owned.GetValueOrDefault(id),
                IsUsable = id => id != "special",
                IsExamined = id => !NotExamined.Contains(id),
                ItemName = id => id == "nameless" ? null : id,
                TraderName = id => id,
                SkillName = id => id,
                AreaName = area => "Area" + area,
                ItemType = id => id.StartsWith("gun") ? "Weapons" : null
            };
        }

        public PageContent Page(string item = "wires", string filter = "", bool weaponAsked = false) =>
            PageRules.Build(item, filter, weaponAsked, World());
    }

    public class PageRulesTests
    {
        private static Owned Have(int total, int fir = 0) => new Owned(fir, total, 0, 0);

        private static Gate G(string kind, string of = null, double n = 0) => new Gate { Kind = kind, Target = of, Value = n };

        // ---- The top

        [Fact]
        public void Asks_to_keep_what_is_missing_now()
        {
            var setup = new PageSetup().Quest("a", NeedTime.Now, "wires", 5).Quest("b", NeedTime.Later, "wires", 10);
            setup.Owned["wires"] = Have(2);

            var page = setup.Page();

            Assert.Equal("Keep them: 3 more needed now", page.Verdict);
            Assert.Equal(MarkColor.Now, page.VerdictColor);
            Assert.Equal(new[] { (2L, 5L), (2L, 15L) }, page.Bars.Select(b => (b.Covered, b.Needed)));
        }

        [Fact]
        public void Copies_found_in_raid_are_set_aside_first()
        {
            // 3 of any kind and 4 found in raid. 5 owned, 2 of them found in raid: the 3 others cover the first need.
            var setup = new PageSetup().Quest("a", NeedTime.Now, "wires", 3).Quest("b", NeedTime.Now, "wires", 4, true);
            setup.Owned["wires"] = Have(5, 2);

            Assert.Equal("Keep them: 2 more needed now", setup.Page().Verdict);

            setup.Settings.Fir = FirMode.Ignore;
            Assert.Equal((5L, 7L), setup.Page().Bars.Select(b => (b.Covered, b.Needed)).Single());
        }

        [Theory]
        [InlineData(5, "Enough for now, 10 more needed later", MarkColor.Later)]
        [InlineData(15, "You have enough", MarkColor.Enough)]
        public void Says_when_it_is_enough(int owned, string verdict, MarkColor color)
        {
            var setup = new PageSetup().Quest("a", NeedTime.Now, "wires", 5).Quest("b", NeedTime.Later, "wires", 10);
            setup.Owned["wires"] = Have(owned);

            Assert.Equal((verdict, (MarkColor?)color), (setup.Page().Verdict, setup.Page().VerdictColor));
        }

        [Fact]
        public void The_top_agrees_with_the_checkmark()
        {
            // Needed now by a quest that takes others too, and later for itself.
            var setup = new PageSetup().QuestFor("any", new[] { "wires", "cord" }, NeedTime.Now, 5).Quest("own", item: "wires", amount: 4);
            Assert.Equal((Texts.WouldDoNow, (MarkColor?)MarkColor.Now), (setup.Page().Verdict, setup.Page().VerdictColor));

            // Enough for itself, and a later quest would take more of them.
            setup = new PageSetup().QuestFor("any", new[] { "wires", "cord" }, NeedTime.Later, 5).Quest("own", item: "wires", amount: 4);
            setup.Owned["wires"] = Have(4);
            Assert.Equal((Texts.YouHaveEnough, (MarkColor?)MarkColor.Enough), (setup.Page().Verdict, setup.Page().VerdictColor));

            setup = new PageSetup().QuestFor("any", new[] { "wires", "cord" }, NeedTime.Later, 5);
            Assert.Equal((Texts.WouldDoLater, (MarkColor?)MarkColor.Later), (setup.Page().Verdict, setup.Page().VerdictColor));

            setup = new PageSetup().Quest("own", NeedTime.Now, "wires", 1200);
            Assert.Equal("1,200 needed now, and you have none", setup.Page().Verdict);
        }

        [Fact]
        public void Offers_of_the_same_weapon_tell_their_parts()
        {
            var setup = new PageSetup();
            DetailsOffer Gun(int parts, params (string, int)[] price)
            {
                var offer = Offer("gun", "Mechanic", 1, price);
                offer.Parts = parts;
                return offer;
            }
            setup.Traders["Mechanic"] = new TraderState(1, true, false);
            setup.Details.Offers.AddRange(new[]
            {
                Gun(5, (MarkRules.Roubles, 100)), Gun(9, (MarkRules.Roubles, 200)), Gun(9, ("wires", 2)), Gun(9, ("wires", 2))
            });

            var get = setup.Page("gun").Tabs[PageContent.GetTab];

            Assert.Equal(new[] { "LL1, with 5 parts", "LL1, with 9 parts" }, get.Left[0].Lines.Select(l => l.Small));
            Assert.Equal("Mechanic LL1, with 9 parts", get.Left[1].Cards.Single().Foot);
        }

        [Fact]
        public void A_hideout_level_is_never_before_the_one_below_it()
        {
            var setup = new PageSetup();
            foreach (var (level, gates) in new[] { (2, new[] { G(Gate.Area, "4", 2), G(Gate.Area, "5", 2) }), (3, new Gate[0]) })
            {
                setup.Levels.Add(new HideoutLevelInput
                {
                    Area = 2, Label = "Vents", Level = level, CurrentLevel = 0, OtherRequirementsMet = false, Gates = gates.ToList(),
                    Items = new List<ItemAmount> { new ItemAmount { ItemId = "wires", Amount = 1 } }
                });
            }

            Assert.Equal(new[] { "Vents 2", "Vents 3" }, setup.Page().Tabs[0].Left.Single().Lines.Select(l => l.Title));
        }

        [Fact]
        public void Adds_up_the_items_that_will_do()
        {
            var setup = new PageSetup().QuestFor("a", new[] { "wires", "cord" }, NeedTime.Now, 5);
            setup.Owned["wires"] = Have(2);
            Assert.Equal("Would do for a current quest that takes any of several", setup.Page().Verdict);
            Assert.Equal(MarkColor.Now, setup.Page().VerdictColor);
            Assert.Empty(setup.Page().Bars);

            setup.Owned["cord"] = Have(3);
            Assert.Equal("You have enough", setup.Page().Verdict);
        }

        [Fact]
        public void Tells_what_nobody_needs_and_what_the_game_asks_for()
        {
            var page = new PageSetup().Page();
            Assert.Equal("No quest or hideout level needs it", page.Verdict);
            Assert.Null(page.VerdictColor);
            Assert.Equal(Texts.Nothing, page.Tabs[0].Note);

            Assert.Equal("An accepted quest asks for this weapon", new PageSetup().Page(weaponAsked: true).Verdict);
        }

        [Fact]
        public void The_settings_for_the_checkmarks_hide_nothing()
        {
            var setup = new PageSetup().Quest("b", NeedTime.Later, "wires", 10);
            setup.Settings.Quests = UseMode.Off;
            setup.Settings.LookAhead = LookAhead.NowOnly;

            Assert.Equal("Not needed now, 10 more needed later", setup.Page().Verdict);
            Assert.Equal(1, setup.Page().Tabs[0].Count);
        }

        [Fact]
        public void The_page_and_the_tooltip_count_the_same()
        {
            var setup = new PageSetup().Quest("a", NeedTime.Now, "wires", 5, true).Quest("b", NeedTime.Later, "wires", 7)
                .Quest("c", NeedTime.Later, "wires", 2, true);
            var tooltip = TooltipText.Detailed(setup.World().Index.For("wires"), default, false, setup.Settings);
            var sections = setup.Page().Tabs[0];

            Assert.Equal("5", sections.Left.Single().Count);
            Assert.Equal("9", sections.Right.Single().Count);
            foreach (var line in sections.Left.Concat(sections.Right).SelectMany(s => s.Lines))
                Assert.Contains(line.Title, tooltip);
        }

        // ---- Needed for

        [Fact]
        public void What_is_near_comes_first()
        {
            var setup = new PageSetup().Quest("start")
                .Quest("far", item: "wires", amount: 90, before: new[] { "start" }, gates: G(Gate.PlayerLevel, n: 40))
                .Quest("near", item: "wires", amount: 1, before: new[] { "start" })
                .Quest("nearMore", item: "wires", amount: 3, before: new[] { "start" });

            Assert.Equal(new[] { "nearMore", "near", "far" }, setup.Page().Tabs[0].Left.Single().Lines.Select(l => l.Title));
        }

        [Fact]
        public void Says_what_is_in_the_way_also_further_up()
        {
            var setup = new PageSetup { PlayerLevel = 10 }
                .Quest("first", gates: G(Gate.Loyalty, "Mechanic", 3))
                .Quest("last", item: "wires", before: new[] { "first" },
                    gates: new[] { G(Gate.PlayerLevel, n: 20), G(Gate.PlayerLevel, n: 5), G(Gate.Story), G(Gate.Standing, "Fence", .5) });

            var line = setup.Page().Tabs[0].Left.Single().Lines.Single();

            Assert.Equal("Prapor · needs level 20, waits on the story, +2 more", line.Small);
            Assert.Equal(("last", 1), (line.ChainQuestId, line.ChainLength));

            setup.PlayerLevel = 20;
            setup.Traders["Fence"] = new TraderState(1, true, false, .5);
            setup.Traders["Mechanic"] = new TraderState(3, true, false);
            Assert.Equal("Prapor · waits on the story", setup.Page().Tabs[0].Left.Single().Lines.Single().Small);

            setup.Traders["Prapor"] = new TraderState(1, false, false);
            Assert.Equal("Prapor · waits on the story, needs Prapor unlocked",
                setup.Page().Tabs[0].Left.Single().Lines.Single().Small);
        }

        [Theory]
        [InlineData("Started", "Prapor · accepted")]
        [InlineData("AvailableForStart", "Prapor · ready to accept")]
        public void Says_whether_it_is_accepted(string status, string small)
        {
            var setup = new PageSetup().Quest("a", NeedTime.Now, "wires");
            setup.Status["a"] = status;

            var line = setup.Page().Tabs[0].Left.Single().Lines.Single();
            Assert.Equal((small, (string)null), (line.Small, line.ChainQuestId));
        }

        [Fact]
        public void A_quest_that_waits_or_can_never_come_says_so()
        {
            var setup = new PageSetup().Quest("timer", item: "wires").Quest("dead", item: "wires", before: new[] { "gone" });
            setup.Status["timer"] = "AvailableAfter";
            setup.Excluded.Add("gone");

            var lines = setup.Page().Tabs[0].Left.Single().Lines.ToDictionary(l => l.Title, l => l.Small);
            Assert.Equal("Prapor · opens later", lines["timer"]);
            Assert.Equal("Prapor · a quest before it cannot be done", lines["dead"]);
        }

        [Fact]
        public void Says_how_many_more_quests_of_the_trader_it_takes()
        {
            var gate = new Gate { Kind = Gate.MoreQuests, Target = "Prapor", Value = 2, Counting = new List<string> { "x", "y", "z" } };
            var setup = new PageSetup().Quest("a", item: "wires", gates: gate);
            string Small() => setup.Page().Tabs[0].Left.Single().Lines.Single().Small;

            Assert.Equal("Prapor \u00B7 needs 2 more quests for Prapor", Small());

            // Done since the server answered.
            setup.Status["y"] = "Success";
            Assert.Equal("Prapor \u00B7 needs 1 more quest for Prapor", Small());

            setup.Status["z"] = "Success";
            Assert.Equal("Prapor \u00B7 not open yet", Small());

            setup.Traders["Prapor"] = new TraderState(1, false, false);
            setup.Details.Quests[0].Gates.Add(G(Gate.Other));
            Assert.Equal("Prapor \u00B7 needs Prapor unlocked", Small());
        }

        [Fact]
        public void A_quest_that_needs_another_to_fail_does_not_send_the_player_there()
        {
            var setup = new PageSetup().Quest("rival").Quest("a", item: "wires", before: new[] { "rival" }, gates: G(Gate.Failed, "rival"));
            setup.Quests[1].HaveToFail.Add("rival");
            PageLine Line() => setup.Page().Tabs[0].Left.Single().Lines.Single();

            Assert.Equal(("Prapor \u00B7 only if rival fails", (string)null), (Line().Small, Line().ChainQuestId));

            setup.Quests.RemoveAt(0); // it was completed, or has no name to tell
            Assert.Equal("Prapor \u00B7 not open yet", Line().Small);
        }

        [Fact]
        public void A_hidden_quest_tells_nothing_about_itself()
        {
            var setup = new PageSetup().Quest("x").Quest("secret", item: "wires", before: new[] { "x" }, gate: true, name: null, story: true);
            setup.Details.Rewards.Add(new DetailsReward { QuestId = "secret", ItemId = "wires", Amount = 1 });

            var page = setup.Page();
            var line = page.Tabs[0].Left.Single().Lines.Single();

            Assert.Equal(("Main story", "waits on the story"), (line.Title, line.Small));
            Assert.Equal((PictureKind.Mark, (string)null), (line.Picture, line.ChainQuestId));
            Assert.Equal(0, page.Tabs[PageContent.GetTab].Count);
        }

        [Fact]
        public void Hideout_levels_say_what_they_wait_for()
        {
            var setup = new PageSetup();
            HideoutLevelInput Level(int level, bool met, params Gate[] gates) => new HideoutLevelInput
            {
                Area = 2, Label = "Vents", Level = level, CurrentLevel = 0, OtherRequirementsMet = met, Gates = gates.ToList(),
                Items = new List<ItemAmount> { new ItemAmount { ItemId = "wires", Amount = level, Fir = level == 1 } }
            };
            setup.Levels.Add(Level(3, true));
            setup.Levels.Add(Level(2, false, G(Gate.Area, "4", 2), G(Gate.Skill, "Strength", 2)));
            setup.Levels.Add(Level(1, true));

            var tab = setup.Page().Tabs[0];

            var now = tab.Left.Single().Lines.Single();
            Assert.Equal(("Vents 1", PictureKind.Area, "2"), (now.Title, now.Picture, now.PictureId));
            Assert.Equal("Hideout · ready to build · <color=#dd831a>found in raid</color>", now.Small);
            Assert.Equal(new[] { "Hideout · needs Vents 1, needs Area4 2, +1 more", "Hideout · needs Vents 2" },
                tab.Right.Single().Lines.Select(l => l.Small));
        }

        [Fact]
        public void Any_of_several_items_has_its_place_by_time()
        {
            var setup = new PageSetup().QuestFor("now", new[] { "wires", "cord" }, NeedTime.Now, 2)
                .QuestFor("later", new[] { "wires", "cord", "plug" }, NeedTime.Later, 3, before: new[] { "now" });

            var tab = setup.Page().Tabs[0];

            Assert.Equal((Texts.AnyOfSeveral, (string)null), (tab.Left.Single().Title, tab.Left.Single().Count));
            Assert.Contains("any of 2 items", tab.Left.Single().Lines.Single().Small);
            Assert.Equal("Prapor · 1 quest away · any of 3 items", tab.Right.Single().Lines.Single().Small);
            Assert.Equal(2, tab.Count);
        }

        // ---- Crafts, barters and how to get it

        private static DetailsCraft Craft(string product, int area, int level, params string[] items) => new DetailsCraft
        {
            Product = product, Amount = 1, Area = area, Level = level, Seconds = 5400,
            Items = items.Select(i => new DetailsItem { Id = i, Amount = 2 }).ToList()
        };

        private static DetailsOffer Offer(string product, string trader, int level, params (string Id, int Amount)[] price) =>
            new DetailsOffer
            {
                Product = product, TraderId = trader, Level = level,
                Price = price.Select(p => new DetailsItem { Id = p.Id, Amount = p.Amount }).ToList()
            };

        [Fact]
        public void A_dogtag_barter_is_on_the_page_of_every_dogtag_it_takes()
        {
            var setup = new PageSetup();
            foreach (var (id, side) in new[] { ("usec", "Usec"), ("usecGold", "Usec"), ("bear", "Bear") }) setup.Details.Dogtags[id] = side;
            var any = Offer("ledx", "Therapist", 4, ("usec", 20));
            (any.Price[0].Side, any.Price[0].FromLevel) = ("Any", 39);
            var usec = Offer("gun", "Prapor", 1, ("usec", 5));
            (usec.Price[0].Side, usec.Price[0].FromLevel) = ("Usec", 10);
            setup.Details.Offers.AddRange(new[] { any, usec });
            setup.Owned["usec"] = Have(1);
            setup.Traders["Therapist"] = setup.Traders["Prapor"] = new TraderState(4, true, false);

            List<PageCard> On(string item) => setup.Page(item).Tabs[2].Left.SelectMany(s => s.Cards).ToList();

            Assert.Equal(new[] { "gun", "ledx" }, On("usec").Select(c => c.Title));
            Assert.Equal(new[] { "gun", "ledx" }, On("usecGold").Select(c => c.Title));
            var card = On("bear").Single();
            Assert.Equal("Therapist LL4 \u00B7 any dogtag, level 39+", card.Foot);
            // Not all of the player's dogtags may do.
            Assert.Equal(("x20", false), (card.Parts.Single().Label, card.Parts.Single().Short));
            Assert.Equal("Prapor LL1 \u00B7 dogtags level 10+", On("usec")[0].Foot);
        }

        [Fact]
        public void An_item_that_was_not_examined_cannot_be_opened()
        {
            var setup = new PageSetup();
            setup.NotExamined.Add("lamp");
            setup.Details.Crafts.Add(Craft("lamp", 10, 1, "wires"));

            var card = setup.Page().Tabs[1].Left.Single().Cards.Single();

            Assert.Equal((false, "lamp (not examined yet)"), (card.Product.Link, card.Product.Name));
            Assert.Equal((true, "wires"), (card.Parts[0].Link, card.Parts[0].Name));
        }

        [Fact]
        public void A_part_of_an_item_is_shown_in_percent()
        {
            var setup = new PageSetup();
            var craft = Craft("water", 6, 1);
            craft.Items.Add(new DetailsItem { Id = "wires", Amount = 1, Percent = 66 });
            setup.Details.Crafts.Add(craft);

            Assert.Equal(("66%", true), setup.Page().Tabs[1].Left.Single().Cards.Single().Parts.Select(p => (p.Label, p.Short)).Single());
        }

        [Fact]
        public void Crafts_that_can_be_made_come_first()
        {
            var setup = new PageSetup();
            setup.Areas[10] = 1;
            setup.Owned["wires"] = Have(1);
            var tool = Craft("lamp", 10, 1, "wires");
            tool.Items.Add(new DetailsItem { Id = "pliers", Amount = 1, Tool = true });
            setup.Details.Crafts.AddRange(new[] { Craft("radio", 10, 2, "wires"), tool, Craft("nameless", 10, 1, "wires") });

            var tab = setup.Page().Tabs[PageContent.CraftsTab];

            Assert.Equal(2, tab.Count);
            Assert.Equal(new[] { "Your hideout can make", "Later" }, tab.Left.Select(s => s.Title));
            var card = tab.Left[0].Cards.Single();
            Assert.Equal(("lamp", "1 h 30 min", "Area10 1", "x1"), (card.Title, card.Right, card.Foot, card.Product.Label));
            Assert.Equal(new[] { ("1/2", true), ("tool", true) }, card.Parts.Select(p => (p.Label, p.Short)));
            Assert.Equal("Area10 2, not built yet", tab.Left[1].Cards.Single().Foot);
        }

        [Fact]
        public void A_craft_waits_for_its_quest_until_that_is_done()
        {
            var setup = new PageSetup().Quest("Farming");
            setup.Areas[10] = 3;
            var known = Craft("lamp", 10, 1, "wires");
            (known.Locked, known.QuestId) = (true, "Farming");
            var unknown = Craft("radio", 10, 1, "wires");
            unknown.Locked = true;
            setup.Details.Crafts.AddRange(new[] { known, unknown });

            var later = setup.Page().Tabs[PageContent.CraftsTab].Left.Single();
            Assert.Equal(new[] { "Area10 1, after Farming", "Area10 1, not unlocked yet" }, later.Cards.Select(c => c.Foot));

            setup.Status["Farming"] = "Success";
            Assert.Equal("Your hideout can make", setup.Page().Tabs[PageContent.CraftsTab].Left[0].Title);
        }

        [Fact]
        public void Barters_are_open_at_the_loyalty_level_of_an_unlocked_trader()
        {
            var setup = new PageSetup();
            setup.Traders["Ref"] = new TraderState(1, true, false);
            setup.Traders["Jaeger"] = new TraderState(4, false, false);
            setup.Details.Offers.AddRange(new[]
            {
                Offer("a", "Ref", 1, ("wires", 1), (MarkRules.Roubles, 1500)), Offer("b", "Ref", 2, ("wires", 1)),
                Offer("c", "Jaeger", 1, ("wires", 1)), Offer("d", "Ref", 1, (MarkRules.Roubles, 9))
            });

            var tab = setup.Page().Tabs[PageContent.BartersTab];

            Assert.Equal(3, tab.Count);
            Assert.Equal("Ref LL1", tab.Left[0].Cards.Single().Foot);
            Assert.Equal("1500\u20BD", tab.Left[0].Cards.Single().Parts[1].Label);
            Assert.Equal(new[] { ("c", "Jaeger LL1, trader not unlocked yet"), ("b", "Ref LL2, you have LL1") },
                tab.Left[1].Cards.Select(c => (c.Title, c.Foot)));
        }

        [Fact]
        public void Seven_cards_from_several_places_can_be_filtered()
        {
            var setup = new PageSetup();
            for (var i = 0; i < 6; i++) setup.Details.Crafts.Add(Craft("p" + i, i < 4 ? 1 : 2, 1, "wires"));
            Assert.Empty(setup.Page().Tabs[PageContent.CraftsTab].Filters);

            setup.Details.Crafts.Add(Craft("p6", 2, 1, "wires"));
            var tab = setup.Page(filter: "Area2").Tabs[PageContent.CraftsTab];

            Assert.Equal(new[] { ("All 7", false), ("Area1 4", false), ("Area2 3", true) }, tab.Filters.Select(f => (f.Label, f.On)));
            Assert.Equal((7, 3), (tab.Count, tab.Left.Single().Cards.Count));
            Assert.Equal(7, setup.Page(filter: "gone").Tabs[PageContent.CraftsTab].Left.Single().Cards.Count);
        }

        [Fact]
        public void Barters_of_a_single_trader_are_filtered_by_kind()
        {
            var setup = new PageSetup();
            for (var i = 0; i < 7; i++) setup.Details.Offers.Add(Offer((i < 5 ? "gun" : "x") + i, "Ref", 1, ("wires", 1)));

            Assert.Equal(new[] { "All 7", "Weapons 5", "Other 2" },
                setup.Page().Tabs[PageContent.BartersTab].Filters.Select(f => f.Label));
        }

        [Fact]
        public void Lists_every_way_to_get_it()
        {
            var setup = new PageSetup().Quest("now", NeedTime.Now).Quest("later", before: new[] { "now" }).Quest("given", NeedTime.Now);
            setup.Status["given"] = "Started";
            setup.Traders["Ref"] = new TraderState(1, true, false);
            setup.Details.Offers.AddRange(new[]
            {
                Offer("wires", "Ref", 3, (MarkRules.Dollars, 20)), Offer("wires", "Ref", 1, (MarkRules.Roubles, 41798)),
                Offer("wires", "Ref", 1, (MarkRules.Roubles, 41798)), Offer("wires", "Ref", 1, ("cord", 2))
            });
            setup.Details.Crafts.Add(Craft("wires", 1, 1, "cord"));
            setup.Details.Rewards.AddRange(new[]
            {
                new DetailsReward { QuestId = "later", ItemId = "wires", Amount = 9 },
                new DetailsReward { QuestId = "now", ItemId = "wires", Amount = 2 },
                new DetailsReward { QuestId = "finished", ItemId = "wires", Amount = 2 },
                new DetailsReward { QuestId = "given", ItemId = "wires", Amount = 2, OnStart = true }
            });

            var tab = setup.Page().Tabs[PageContent.GetTab];

            Assert.Equal(6, tab.Count);
            Assert.Equal(new[] { Texts.Buy, Texts.Craft, Texts.Barter }, tab.Left.Select(s => s.Title));
            Assert.Equal(new[] { ("41,798 \u20BD", false), ("20 $", true) }, tab.Left[0].Lines.Select(l => (l.Right, l.Dim)));
            Assert.Equal(new[] { ("now", "x2"), ("later", "x9") }, tab.Right.Single().Lines.Select(l => (l.Title, l.Right)));
        }

        // ---- When something is missing or odd

        [Theory]
        [InlineData(false, Texts.Loading)]
        [InlineData(true, Texts.NoServer)]
        public void Details_that_are_missing_leave_the_needs_alone(bool failed, string note)
        {
            var setup = new PageSetup { Failed = failed }.Quest("a", NeedTime.Now, "wires", 5).Quest("b", item: "wires", gate: true);
            setup.Details = null;

            var page = setup.Page();

            Assert.Equal(2, page.Tabs[0].Count);
            Assert.Equal("not open yet", page.Tabs[0].Right.Single().Lines.Single().Small);
            Assert.All(page.Tabs.Skip(1), tab => Assert.Equal((null, note), (tab.Count, tab.Note)));
            Assert.Equal(0, page.FirstTab);
            Assert.Equal(1, setup.Page("other").FirstTab);
        }

        [Fact]
        public void Names_are_never_read_as_tags()
        {
            var setup = new PageSetup().Quest("<b>a", NeedTime.Now, "wires");
            setup.Details.Crafts.Add(Craft("<i>x", 1, 1, "wires"));

            var page = setup.Page();
            Assert.DoesNotContain("<", page.Tabs[0].Left[0].Lines[0].Title);
            Assert.DoesNotContain("<", page.Tabs[1].Left[0].Cards[0].Title + page.Tabs[1].Left[0].Cards[0].Product.Name);
        }

        [Fact]
        public void A_special_quest_item_has_no_page_to_go_to()
        {
            var setup = new PageSetup();
            setup.Details.Crafts.Add(Craft("lamp", 1, 1, "wires", "special"));

            Assert.Equal(new[] { true, false },
                setup.Page().Tabs[1].Left[0].Cards[0].Parts.Select(p => p.Link));
        }

        [Theory]
        [InlineData(9999, "9999")]
        [InlineData(412300, "412k")]
        [InlineData(2500000, "2.5M")]
        public void Numbers_fit_the_icon(long number, string text) => Assert.Equal(text, PageRules.Number(number));

        [Theory]
        [InlineData(30, "30 s")]
        [InlineData(600, "10 min")]
        [InlineData(7200, "2 h")]
        [InlineData(476000, "132 h 13 min")]
        public void Times_are_short(double seconds, string text) => Assert.Equal(text, PageRules.Duration(seconds));
    }

    public class QuestPathTests
    {
        [Fact]
        public void A_chain_starts_with_what_can_be_done_first()
        {
            var setup = new PageSetup().Quest("a", NeedTime.Now).Quest("b", before: new[] { "a" }, gates: new Gate { Kind = Gate.PlayerLevel, Value = 40 })
                .Quest("side").Quest("last", before: new[] { "b", "side", "finished" });

            var chain = QuestPath.Chain("last", setup.World());

            Assert.Equal(new[] { "a", "b", "side", "last" }, chain.Select(s => s.Title));
            Assert.Equal(new[] { "ready to accept", "needs level 40", "", "" }, chain.Select(s => s.Note));
            Assert.Equal(new[] { ChainState.Ready, ChainState.Blocked, ChainState.Blocked, ChainState.Last }, chain.Select(s => s.State));
        }

        [Fact]
        public void Hidden_steps_in_a_row_are_one()
        {
            var setup = new PageSetup().Quest("s1", name: null, story: true).Quest("s2", name: null, story: true, before: new[] { "s1" }, gate: true)
                .Quest("m", before: new[] { "s2" }).Quest("s3", name: null, story: true, before: new[] { "m" })
                .Quest("last", before: new[] { "s3" });

            var chain = QuestPath.Chain("last", setup.World());

            Assert.Equal(new[] { "Main story", "m", "Main story", "last" }, chain.Select(s => s.Title));
            Assert.Equal("waits on the story", chain[0].Note);
        }

        [Fact]
        public void Of_several_levels_only_the_highest_is_in_the_way()
        {
            Gate Loyalty(double level) => new Gate { Kind = Gate.Loyalty, Target = "Prapor", Value = level };
            var setup = new PageSetup().Quest("a", gates: Loyalty(4)).Quest("b", before: new[] { "a" }, gates: Loyalty(3));

            Assert.Equal(new[] { "needs Prapor LL4" }, QuestPath.To("b", setup.World()).Reasons.Where(t => t.Contains("LL")));
        }

        [Fact]
        public void A_circle_ends()
        {
            var setup = new PageSetup().Quest("a", before: new[] { "b" }).Quest("b", before: new[] { "a" });

            Assert.Equal(new[] { "b" }, QuestPath.Before("a", setup.World().Quests));
        }
    }

    public class PageTrailTests
    {
        [Fact]
        public void Never_loops_and_remembers_how_a_page_was_left()
        {
            var trail = new PageTrail();
            Assert.True(trail.Open("a"));
            Assert.False(trail.Open("a"));
            (trail.Current.Tab, trail.Current.Scroll, trail.Current.Filter) = (2, 120, "Ref");
            trail.Open("b");
            trail.Open("c");

            Assert.True(trail.Open("a"));

            Assert.Equal(new[] { "a" }, trail.Steps.Select(s => s.ItemId));
            Assert.Equal((2, 120f, "Ref"), (trail.Current.Tab, trail.Current.Scroll, trail.Current.Filter));
        }

        [Fact]
        public void Goes_back_to_the_first_item_and_no_further()
        {
            var trail = new PageTrail();
            Assert.False(trail.Back());
            trail.Open("a");
            trail.Open("b");
            Assert.True(trail.Back());
            Assert.False(trail.Back());
            Assert.Equal("a", trail.Current.ItemId);
        }
    }
}
