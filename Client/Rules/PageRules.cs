using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MoreCheckmarks.Rules
{
    /// <summary>Works out what the page of an item says.</summary>
    public static class PageRules
    {
        /// <summary>From this many cards on there are filter buttons.</summary>
        public const int FilterFrom = 7;

        private const int MaxReasons = 2;
        private const string Dot = " \u00B7 ";

        /// <summary>
        /// The settings the page goes by. It is asked for, so what the player does not want to see without
        /// asking is on it all the same.
        /// </summary>
        public static RuleSettings SettingsFor(RuleSettings s) => new RuleSettings
        {
            Fir = s.Fir,
            WhichWins = s.WhichWins,
            LookAhead = LookAhead.NowAndLater,
            Quests = UseMode.CheckmarkAndTooltip,
            Hideout = UseMode.CheckmarkAndTooltip
        };

        /// <param name="filter">The group of cards to show, empty for all.</param>
        /// <param name="weaponAsked">The game says that an accepted quest asks for this weapon.</param>
        public static PageContent Build(string itemId, string filter, bool weaponAsked, PageWorld world)
        {
            var s = SettingsFor(world.Settings);
            var uses = world.Index.For(itemId);
            var owned = world.OwnedOf(itemId);
            var totals = StateRules.Totals(uses, owned, s);
            var page = new PageContent
            {
                Item = Item(itemId, null, false, world),
                Owned = OwnedText(owned)
            };

            (page.Verdict, page.VerdictColor) = Verdict(itemId, uses, owned, totals, weaponAsked, world, s);
            if (totals.Now > 0) page.Bars.Add(Bar(Texts.NeededNow, totals.Now, totals.NowMissing, MarkColor.Now));
            if (totals.All > totals.Now)
                page.Bars.Add(Bar(Texts.WithLater, totals.All, totals.AllMissing, MarkColor.Later));

            page.Tabs = new[]
            {
                NeedsTab(uses, world, s), CraftsTab(itemId, filter, world), BartersTab(itemId, filter, world),
                GetTab(itemId, world)
            };
            if (page.Tabs.All(tab => tab.Count == 0)) page.Tabs[0].Note = Texts.Nothing;
            return page;
        }

        private static PageBar Bar(string label, long needed, long missing, MarkColor color) =>
            new PageBar { Label = label, Covered = needed - missing, Needed = needed, Color = color };

        private static (string, MarkColor?) Verdict(string itemId, ItemUses uses, Owned owned, NeedTotals totals,
            bool weaponAsked, PageWorld world, RuleSettings s)
        {
            // The same order as for the checkmark, so that both say the same.
            if (totals.NowMissing > 0)
                return (string.Format(owned.Total > 0 ? Texts.KeepThem : Texts.GetThem, Full(totals.NowMissing)), MarkColor.Now);
            if (weaponAsked) return (Texts.WeaponAsked, MarkColor.Now);

            // The accepted items count together.
            var open = uses.Flexible.Where(need => !MarkRules.IsCovered(need, itemId, owned, world.OwnedOf, s)).ToList();
            if (open.Exists(need => need.Time == NeedTime.Now)) return (Texts.WouldDoNow, MarkColor.Now);
            if (totals.AllMissing > 0)
                return (string.Format(totals.Now > 0 ? Texts.EnoughForNow : Texts.OnlyLater, Full(totals.AllMissing)), MarkColor.Later);
            if (totals.All == 0 && open.Count > 0) return (Texts.WouldDoLater, MarkColor.Later);

            return totals.All > 0 || uses.Flexible.Count > 0
                ? (Texts.YouHaveEnough, MarkColor.Enough)
                : (Texts.NotNeeded, (MarkColor?)null);
        }

        private static string Full(long number) => number.ToString("N0", CultureInfo.InvariantCulture);

        private static string OwnedText(Owned owned)
        {
            var text = new StringBuilder();
            TooltipText.AppendOwned(text, Texts.Stash, owned.StashTotal, owned.StashFir);
            if (owned.OnYouTotal > 0)
            {
                text.Append("    ");
                TooltipText.AppendOwned(text, Texts.OnYou, owned.OnYouTotal, owned.OnYouFir);
            }

            return text.ToString();
        }

        // ---- Needed for

        private static PageTab NeedsTab(ItemUses uses, PageWorld world, RuleSettings s)
        {
            var byFir = s.Fir == FirMode.FollowEachNeed;
            var now = Needs(uses, NeedTime.Now, byFir, world, s);
            var later = Needs(uses, NeedTime.Later, byFir, world, s);
            var anyNow = Flexible(uses, NeedTime.Now, byFir, world);
            var anyLater = Flexible(uses, NeedTime.Later, byFir, world);

            var tab = new PageTab
            {
                Title = Texts.NeededFor,
                Count = now.Lines.Count + later.Lines.Count + anyNow.Lines.Count + anyLater.Lines.Count
            };
            AddFilled(tab.Left, now, anyNow);
            AddFilled(tab.Left.Count > 0 ? tab.Right : tab.Left, later, anyLater);
            return tab;
        }

        private static void AddFilled(List<PageSection> column, params PageSection[] sections)
        {
            foreach (var section in sections)
                if (section.Lines.Count > 0 || section.Cards.Count > 0) column.Add(section);
        }

        private static PageSection Needs(ItemUses uses, NeedTime time, bool byFir, PageWorld world, RuleSettings s)
        {
            var needs = TooltipText.NeedsOf(uses, time, byFir, s);
            var section = new PageSection
            {
                Title = time == NeedTime.Now ? Texts.Now : Texts.Later,
                Count = Full(needs.Sum(need => need.Amount)),
                Mark = time == NeedTime.Now ? MarkColor.Now : MarkColor.Later,
                Solid = time == NeedTime.Now
            };

            var lines = new List<(int Length, long Amount, NeedSource Source, PageLine Line)>();
            foreach (var need in needs)
            {
                var line = need.HideoutLevel != null
                    ? HideoutLine(need, world, out var length)
                    : QuestLine(need.QuestId, need.Label, time, 0, need.Fir && byFir, world, out length);
                line.Right = Full(need.Amount);
                lines.Add((length, need.Amount, need.Source, line));
            }

            // A level is never nearer than the one below it.
            var near = new Dictionary<int, int>();
            foreach (var i in Enumerable.Range(0, lines.Count).Where(i => needs[i].HideoutLevel != null)
                         .OrderBy(i => needs[i].HideoutLevel.Level).ToList())
            {
                var area = needs[i].HideoutLevel.Area;
                var line = lines[i];
                if (near.TryGetValue(area, out var below) && line.Length <= below) line.Length = below + 1;
                near[area] = line.Length;
                lines[i] = line;
            }

            var first = s.WhichWins == WhichWins.HideoutFirst ? NeedSource.Hideout : NeedSource.Quest;
            section.Lines.AddRange(lines.OrderBy(line => line.Length)
                .ThenBy(line => time == NeedTime.Now && line.Source != first)
                .ThenByDescending(line => line.Amount)
                .ThenBy(line => line.Line.Title, StringComparer.Ordinal)
                .Select(line => line.Line));
            return section;
        }

        private static PageSection Flexible(ItemUses uses, NeedTime time, bool byFir, PageWorld world)
        {
            var section = new PageSection
            {
                Title = Texts.AnyOfSeveral,
                Mark = time == NeedTime.Now ? MarkColor.Now : MarkColor.Later
            };

            var lines = new List<(int Length, long Amount, PageLine Line)>();
            foreach (var group in uses.Flexible.Where(need => need.Time == time)
                         .GroupBy(need => (need.Label, Fir: need.Fir && byFir)))
            {
                var amount = group.Sum(need => need.Amount);
                var line = QuestLine(group.First().QuestId, group.Key.Label, time,
                    group.Max(need => need.ItemIds.Length), group.Key.Fir, world, out var length);
                line.Right = Full(amount);
                lines.Add((length, amount, line));
            }

            section.Lines.AddRange(lines.OrderBy(line => line.Length).ThenByDescending(line => line.Amount)
                .ThenBy(line => line.Line.Title, StringComparer.Ordinal).Select(line => line.Line));
            return section;
        }

        /// <param name="anyOf">How many items will do, 0 when only this one does.</param>
        /// <param name="length">How much is in the way.</param>
        private static PageLine QuestLine(string questId, string label, NeedTime time, int anyOf, bool fir,
            PageWorld world, out int length)
        {
            var line = QuestLine(questId, label, time, world, out var state, out length);
            var parts = new List<string>();
            if (line.Picture == PictureKind.Trader) AddName(parts, world.TraderName(line.PictureId));
            parts.Add(state);
            if (anyOf > 1) parts.Add(string.Format(Texts.AnyOf, anyOf));
            if (fir) parts.Add("<color=" + TooltipText.FirColor + ">" + Texts.FoundInRaid + "</color>");
            line.Small = string.Join(Dot, parts);
            return line;
        }

        private static void AddName(List<string> parts, string name)
        {
            if (!string.IsNullOrEmpty(name)) parts.Add(TooltipText.Safe(name));
        }

        private static PageLine QuestLine(string questId, string label, NeedTime time, PageWorld world,
            out string state, out int length)
        {
            var line = new PageLine { Title = TooltipText.Safe(label), Picture = PictureKind.Mark };
            var named = questId != null && world.Quests.TryGetValue(questId, out var quest) &&
                        !string.IsNullOrEmpty(quest.Name);
            // A quest of the game that the server does not know, such as a daily one, has no trader here.
            if (named && world.Details?.Quest(questId)?.TraderId is string trader)
            {
                line.Picture = PictureKind.Trader;
                line.PictureId = trader;
            }

            if (time == NeedTime.Now)
            {
                length = 0;
                state = QuestPath.NowText(questId, world);
                return line;
            }

            var way = QuestPath.To(questId, world);
            length = way.Length;
            state = StateText(way.Reasons, way.Before.Count);
            if (named && way.Before.Count > 0)
            {
                line.ChainQuestId = questId;
                line.ChainLength = way.Before.Count;
            }

            return line;
        }

        private static string StateText(List<string> reasons, int before)
        {
            if (reasons.Count == 0)
            {
                return before == 0 ? Texts.NotOpenYet :
                    before == 1 ? Texts.OneQuestAway : string.Format(Texts.QuestsAway, before);
            }

            var text = string.Join(", ", reasons.Take(MaxReasons));
            return reasons.Count > MaxReasons
                ? text + ", " + string.Format(Texts.More, reasons.Count - MaxReasons)
                : text;
        }

        private static PageLine HideoutLine(Need need, PageWorld world, out int length)
        {
            var level = need.HideoutLevel;
            var reasons = new List<string>();
            var between = level.Level - level.CurrentLevel - 1;
            if (between > 0)
                reasons.Add(string.Format(Texts.NeedsNumber, TooltipText.Safe(level.Label), level.Level - 1));
            foreach (var gate in level.Gates ?? new List<Gate>())
            {
                var text = QuestPath.TextOf(gate, world);
                if (!reasons.Contains(text)) reasons.Add(text);
            }

            length = reasons.Count + Math.Max(0, between - 1);
            return new PageLine
            {
                Picture = PictureKind.Area,
                PictureId = level.Area.ToString(CultureInfo.InvariantCulture),
                Title = TooltipText.Safe(need.Label),
                Small = Texts.Hideout + Dot +
                        (need.Time == NeedTime.Now ? Texts.ReadyToBuild : StateText(reasons, 0)) +
                        (need.Fir && world.Settings.Fir == FirMode.FollowEachNeed
                            ? Dot + "<color=" + TooltipText.FirColor + ">" + Texts.FoundInRaid + "</color>"
                            : "")
            };
        }

        // ---- Crafts and barters

        private static PageTab CraftsTab(string itemId, string filter, PageWorld world)
        {
            var tab = new PageTab { Title = Texts.Crafts, CardsPerRow = 3 };
            if (IsMissing(tab, world)) return tab;

            var cards = Cards(world.Details.CraftsWith(itemId), craft => Craft(craft, world));
            Fill(tab, cards, filter, Texts.CanMake);
            return tab;
        }

        private static PageTab BartersTab(string itemId, string filter, PageWorld world)
        {
            var tab = new PageTab { Title = Texts.Barters, CardsPerRow = 4 };
            if (IsMissing(tab, world)) return tab;

            var cards = Cards(world.Details.BartersWith(itemId), offer => Barter(offer, world));
            if (cards.Count >= FilterFrom && cards.TrueForAll(card => card.Group == cards[0].Group))
            {
                // All from one trader, so their kind says more.
                foreach (var card in cards)
                    card.Group = TooltipText.Safe(world.ItemType(card.Product.ItemId)) ?? Texts.OtherType;
            }

            Fill(tab, cards, filter, Texts.OpenToYou);
            return tab;
        }

        private static bool IsMissing(PageTab tab, PageWorld world)
        {
            if (world.Details != null) return false;

            tab.Note = world.DetailsFailed ? Texts.NoServer : Texts.Loading;
            return true;
        }

        private static List<PageCard> Cards<T>(List<T> sources, Func<T, PageCard> make) => sources.Select(make)
            .Where(card => card != null)
            .OrderBy(card => card.Level).ThenBy(card => card.Title, StringComparer.Ordinal).ToList();

        private static void Fill(PageTab tab, List<PageCard> cards, string filter, string openTitle)
        {
            tab.Count = cards.Count;
            var groups = cards.GroupBy(card => card.Group).OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key, StringComparer.Ordinal).ToList();
            if (cards.Count >= FilterFrom && groups.Count > 1)
            {
                // The last card of a group can go while it is chosen.
                if (!groups.Exists(group => group.Key == filter)) filter = "";

                tab.Filters.Add(new PageFilter { Group = "", Label = Texts.All + " " + cards.Count, On = filter == "" });
                foreach (var group in groups)
                {
                    tab.Filters.Add(new PageFilter
                    {
                        Group = group.Key, Label = group.Key + " " + group.Count(), On = filter == group.Key
                    });
                }

                if (filter != "") cards = cards.FindAll(card => card.Group == filter);
            }

            AddFilled(tab.Left, CardSection(openTitle, cards.FindAll(card => card.Open)),
                CardSection(Texts.Later, cards.FindAll(card => !card.Open)));
        }

        private static PageSection CardSection(string title, List<PageCard> cards) => new PageSection
        {
            Title = title, Count = cards.Count.ToString(CultureInfo.InvariantCulture), Cards = cards
        };

        private static PageCard Craft(DetailsCraft craft, PageWorld world)
        {
            var name = world.ItemName(craft.Product);
            if (string.IsNullOrEmpty(name)) return null; // as in the tooltip

            world.AreaLevels.TryGetValue(craft.Area, out var level);
            var needed = Math.Max(1, craft.Level);
            var area = TooltipText.Safe(world.AreaName(craft.Area)) ?? Texts.Hideout;
            var foot = area + " " + needed;
            if (level < needed) foot += ", " + Texts.NotBuilt;
            foot += LockText(craft, world);
            return new PageCard
            {
                Title = TooltipText.Safe(name),
                Right = Duration(craft.Seconds),
                Parts = Parts(craft.Items, world),
                Product = Item(craft.Product, "x" + craft.Amount, false, world),
                Foot = foot,
                Open = level >= needed && !IsLocked(craft, world),
                Group = area,
                Level = needed
            };
        }

        private static PageCard Barter(DetailsOffer offer, PageWorld world, string parts = "")
        {
            var trader = TraderOf(offer, world);
            return new PageCard
            {
                Title = TooltipText.Safe(world.ItemName(offer.Product) ?? offer.Product),
                Parts = Parts(offer.Price, world),
                Product = Item(offer.Product, null, false, world),
                Foot = string.Format(Texts.TraderLevel, trader, offer.Level) + parts + OfferText(offer, world) +
                       string.Concat(offer.Price.Where(item => item?.Side != null).Select(DogtagText).Distinct()
                           .Select(text => Dot + text)),
                Open = IsOpen(offer, world),
                Group = trader,
                Level = offer.Level
            };
        }

        private static string DogtagText(DetailsItem item) => string.Format(
            item.Side == "Any" ? Texts.DogtagsOfAnySide : Texts.Dogtags, item.FromLevel);

        private static string TraderOf(DetailsOffer offer, PageWorld world) =>
            TooltipText.Safe(world.TraderName(offer.TraderId) ?? offer.TraderId);

        private static bool IsOpen(DetailsOffer offer, PageWorld world) =>
            world.Traders.TryGetValue(offer.TraderId, out var trader) && trader.Sells(offer.Level) &&
            !IsLocked(offer, world);

        /// <summary>Why an offer is not open to the player.</summary>
        private static string OfferText(DetailsOffer offer, PageWorld world)
        {
            var known = world.Traders.TryGetValue(offer.TraderId, out var trader) && trader.Unlocked && !trader.Disabled;
            return (!known ? ", " + Texts.TraderLocked :
                trader.LoyaltyLevel < offer.Level ? ", " + string.Format(Texts.YouHaveLevel, trader.LoyaltyLevel) : "") +
                LockText(offer, world);
        }

        /// <summary>The server answered some time ago, and the quest may be done since.</summary>
        private static bool IsLocked(DetailsLocked what, PageWorld world)
        {
            if (!what.Locked) return false;

            var status = what.QuestId == null ? null : world.StatusOf(what.QuestId);
            return status != "Success" && !(what.OnStart && status is "Started" or "AvailableForFinish");
        }

        private static string LockText(DetailsLocked what, PageWorld world)
        {
            if (!IsLocked(what, world)) return "";

            var name = what.QuestId != null && world.Quests.TryGetValue(what.QuestId, out var quest) ? quest.Name : null;
            return ", " + (string.IsNullOrEmpty(name)
                ? Texts.NotUnlocked
                : string.Format(Texts.After, TooltipText.Safe(name)));
        }

        private static List<PageItem> Parts(List<DetailsItem> items, PageWorld world)
        {
            var parts = new List<PageItem>(items.Count);
            foreach (var item in items)
            {
                if (item?.Id == null) continue;

                if (item.Side != null)
                {
                    // How many of them have the level is not counted, so there is nothing to compare with.
                    parts.Add(Item(item.Id, "x" + Number(item.Amount), false, world));
                    continue;
                }

                var have = world.OwnedOf(item.Id).Total;
                var label = PageDetails.IsMoney(item.Id) ? Number(item.Amount) + Symbol(item.Id) :
                    item.Tool ? Texts.Tool : item.Percent > 0 ? item.Percent + "%" : Number(have) + "/" + Number(item.Amount);
                parts.Add(Item(item.Id, label, have < item.Amount, world));
            }

            return parts;
        }

        private static PageItem Item(string itemId, string label, bool tooFew, PageWorld world)
        {
            var name = TooltipText.Safe(world.ItemName(itemId) ?? itemId);
            var usable = world.IsUsable(itemId);
            var link = usable && world.IsExamined(itemId);
            return new PageItem
            {
                ItemId = itemId,
                Name = usable && !link ? string.Format(Texts.NotExamined, name) : name,
                Label = label,
                Short = tooFew,
                Link = link
            };
        }

        /// <summary>Short enough for the corner of an icon.</summary>
        internal static string Number(long number) => number < 10000
            ? number.ToString(CultureInfo.InvariantCulture)
            : number < 1000000
                ? (number / 1000).ToString(CultureInfo.InvariantCulture) + "k"
                : (number / 1000000d).ToString("0.#", CultureInfo.InvariantCulture) + "M";

        private static string Symbol(string money) =>
            money == MarkRules.Dollars ? "$" : money == MarkRules.Euros ? "\u20AC" : "\u20BD";

        internal static string Duration(double seconds)
        {
            if (seconds < 60) return seconds.ToString("0", CultureInfo.InvariantCulture) + " s";

            var minutes = (long)Math.Round(seconds / 60);
            var hours = minutes / 60;
            minutes %= 60;
            return hours == 0 ? minutes + " min" : minutes == 0 ? hours + " h" : hours + " h " + minutes + " min";
        }

        // ---- How to get it

        private static PageTab GetTab(string itemId, PageWorld world)
        {
            var tab = new PageTab { Title = Texts.HowToGet };
            if (IsMissing(tab, world)) return tab;

            var offers = world.Details.OffersOf(itemId);
            // Only their parts tell two offers of the same weapon apart.
            var tellParts = offers.Exists(offer => offer.Parts != offers[0].Parts);
            string PartsText(DetailsOffer offer) =>
                !tellParts ? "" : ", " + (offer.Parts > 0 ? string.Format(Texts.WithParts, offer.Parts) : Texts.WithoutParts);

            var buy = new PageSection { Title = Texts.Buy };
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var offer in offers.Where(offer => !PageDetails.IsBarter(offer))
                         .OrderBy(offer => !IsOpen(offer, world)).ThenBy(offer => offer.Level))
            {
                var line = new PageLine
                {
                    Picture = PictureKind.Trader,
                    PictureId = offer.TraderId,
                    Title = TraderOf(offer, world),
                    Small = "LL" + offer.Level + PartsText(offer) + OfferText(offer, world),
                    Right = string.Join(" + ", offer.Price.Select(item =>
                        item.Amount.ToString("N0", CultureInfo.InvariantCulture) + " " + Symbol(item.Id))),
                    Dim = !IsOpen(offer, world)
                };
                // The same offer in another condition of the item.
                if (seen.Add(offer.TraderId + line.Small + line.Right)) buy.Lines.Add(line);
            }

            var crafts = Cards(world.Details.CraftsOf(itemId), craft => Craft(craft, world));
            var barters = Cards(offers.FindAll(PageDetails.IsBarter), offer =>
            {
                var card = Barter(offer, world, PartsText(offer));
                // The same offer in another condition of the item.
                return seen.Add(card.Foot + string.Join("|", card.Parts.Select(part => part.ItemId + part.Label))) ? card : null;
            });
            var rewards = Rewards(itemId, world);
            tab.Count = buy.Lines.Count + crafts.Count + barters.Count + rewards.Lines.Count;
            AddFilled(tab.Left, buy, OpenFirst(Texts.Craft, crafts), OpenFirst(Texts.Barter, barters));
            AddFilled(tab.Left.Count > 0 ? tab.Right : tab.Left, rewards);
            return tab;
        }

        private static PageSection OpenFirst(string title, List<PageCard> cards) =>
            new PageSection { Title = title, Cards = cards.OrderBy(card => !card.Open).ToList() };

        private static PageSection Rewards(string itemId, PageWorld world)
        {
            var lines = new List<(int Length, int Amount, PageLine Line)>();
            foreach (var reward in world.Details.RewardsOf(itemId))
            {
                // Not there when it is finished or never counts. One without a name must stay hidden.
                if (!world.Quests.TryGetValue(reward.QuestId, out var quest) || string.IsNullOrEmpty(quest.Name)) continue;
                // It was given already.
                if (reward.OnStart && world.StatusOf(reward.QuestId) is "Started" or "AvailableForFinish") continue;

                var line = QuestLine(reward.QuestId, quest.Name, quest.Time, 0, false, world, out var length);
                line.Right = "x" + reward.Amount.ToString("N0", CultureInfo.InvariantCulture);
                lines.Add((quest.Time == NeedTime.Now ? 0 : Math.Max(1, length), reward.Amount, line));
            }

            var section = new PageSection { Title = Texts.Rewards };
            section.Lines.AddRange(lines.OrderBy(line => line.Length).ThenByDescending(line => line.Amount)
                .ThenBy(line => line.Line.Title, StringComparer.Ordinal).Select(line => line.Line));
            return section;
        }
    }
}
