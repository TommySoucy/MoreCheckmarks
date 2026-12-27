using System.Collections.Generic;

namespace MoreCheckmarks.Rules
{
    // What an item page says. Texts can have colour tags, and names in them are safe already.

    public enum PictureKind { None, Trader, Area, Mark }

    /// <summary>An item in a recipe, an offer or at the top.</summary>
    public sealed class PageItem
    {
        public string ItemId;
        public string Name;

        /// <summary>In the corner of the icon. Null for none.</summary>
        public string Label;

        /// <summary>The player has too few.</summary>
        public bool Short;

        /// <summary>It has a page of its own.</summary>
        public bool Link;
    }

    /// <summary>One line of a list: a need, an offer for money or a reward.</summary>
    public sealed class PageLine
    {
        public PictureKind Picture;

        /// <summary>A trader, or the number of a type of hideout area.</summary>
        public string PictureId;

        public string Title;
        public string Small;
        public string Right;
        public bool Dim;

        /// <summary>The quest whose earlier quests can be listed. Null when there are none to list.</summary>
        public string ChainQuestId;

        public int ChainLength;
    }

    /// <summary>A craft or a barter.</summary>
    public sealed class PageCard
    {
        public string Title;
        public string Right;
        public List<PageItem> Parts = new List<PageItem>();
        public PageItem Product;
        public string Foot;
        public bool Open;

        /// <summary>What the filter buttons go by.</summary>
        public string Group;

        internal int Level;
    }

    public sealed class PageSection
    {
        public string Title;
        public string Count;

        /// <summary>The checkmark before the title. Null for none.</summary>
        public MarkColor? Mark;

        public bool Solid;
        public List<PageLine> Lines = new List<PageLine>();
        public List<PageCard> Cards = new List<PageCard>();
    }

    public sealed class PageFilter
    {
        /// <summary>Empty for all.</summary>
        public string Group;

        public string Label;
        public bool On;
    }

    public sealed class PageTab
    {
        public string Title;

        /// <summary>Null while it is not known.</summary>
        public int? Count;

        /// <summary>Said instead of the lists, when there is something to explain.</summary>
        public string Note;

        public List<PageFilter> Filters = new List<PageFilter>();
        public List<PageSection> Left = new List<PageSection>();

        /// <summary>Beside the left ones. Empty when those have the whole width.</summary>
        public List<PageSection> Right = new List<PageSection>();

        /// <summary>Cards next to each other. 0 when there are two columns of lists.</summary>
        public int CardsPerRow;
    }

    public sealed class PageBar
    {
        public string Label;
        public long Covered;
        public long Needed;
        public MarkColor Color;
    }

    public sealed class PageContent
    {
        public const int NeedsTab = 0;
        public const int CraftsTab = 1;
        public const int BartersTab = 2;
        public const int GetTab = 3;

        public PageItem Item;
        public string Verdict;

        /// <summary>Null when nothing needs the item.</summary>
        public MarkColor? VerdictColor;

        public string Owned;
        public List<PageBar> Bars = new List<PageBar>();
        public PageTab[] Tabs;

        /// <summary>The first tab with something in it.</summary>
        public int FirstTab
        {
            get
            {
                for (var i = 0; i < Tabs.Length; i++)
                    if (Tabs[i].Count > 0) return i;
                for (var i = 0; i < Tabs.Length; i++)
                    if (Tabs[i].Count == null) return i;
                return 0;
            }
        }
    }

    public enum ChainState { Blocked, Ready, Last }

    /// <summary>One quest on the way to another.</summary>
    public sealed class ChainStep
    {
        public string Title;
        public string Note;
        public ChainState State;
    }
}
