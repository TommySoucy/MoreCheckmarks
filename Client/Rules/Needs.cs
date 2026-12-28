using System.Collections.Generic;
using System.ComponentModel;

namespace MoreCheckmarks.Rules
{
    public enum NeedTime { Now, Later }

    public enum NeedSource { Quest, Hideout }

    public enum ObjectiveKind { Handover, Find, Leave, Beacon }

    public enum ItemState { None, Now, Later, Enough }

    public enum MarkStyle
    {
        [Description("When you need it")] WhenYouNeedIt,
        [Description("Why, then when")] WhyThenWhen,
    }

    public enum TooltipMode
    {
        [Description("Clean")] Clean,
        [Description("Detailed")] Detailed,
    }

    public enum LookAhead
    {
        [Description("Now and later")] NowAndLater,
        [Description("Now only")] NowOnly,
    }

    public enum FirMode
    {
        [Description("Follow each need")] FollowEachNeed,
        [Description("Ignore")] Ignore,
    }

    public enum UseMode
    {
        [Description("Checkmark + tooltip")] CheckmarkAndTooltip,
        [Description("Tooltip only")] TooltipOnly,
        [Description("Off")] Off,
    }

    public enum WhichWins
    {
        [Description("Quests first")] QuestsFirst,
        [Description("Hideout first")] HideoutFirst,
        [Description("Wishlist first")] WishlistFirst,
    }

    public enum MarkColor { Now, Later, Enough, Wishlist, Quest, Hideout, Craft, Barter, FoundInRaid }

    public sealed class RuleSettings
    {
        public MarkStyle Style = MarkStyle.WhenYouNeedIt;
        public TooltipMode Tooltip = TooltipMode.Clean;
        public LookAhead LookAhead = LookAhead.NowAndLater;
        public FirMode Fir = FirMode.FollowEachNeed;
        public WhichWins WhichWins = WhichWins.QuestsFirst;
        public UseMode Quests = UseMode.CheckmarkAndTooltip;
        public UseMode Hideout = UseMode.CheckmarkAndTooltip;
        public UseMode Wishlist = UseMode.CheckmarkAndTooltip;
        public UseMode Crafts = UseMode.TooltipOnly;
        public UseMode Barters = UseMode.TooltipOnly;

        /// <summary>The colours of the big line of a tooltip, as a text tag takes them.</summary>
        public string NowColor = "#FFB52E";
        public string LaterColor = "#93A3B1";
        public string EnoughColor = "#5FD35F";
    }

    /// <summary>How many of one item the player has.</summary>
    public readonly record struct Owned(long StashFir, long StashTotal, long OnYouFir, long OnYouTotal)
    {
        public long Fir => StashFir + OnYouFir;
        public long Total => StashTotal + OnYouTotal;
    }

    /// <summary>The checkmark of one item.</summary>
    public readonly record struct Mark(bool Visible, bool Solid, MarkColor Color)
    {
        public static readonly Mark None;
    }

    public sealed class ItemAmount
    {
        public string ItemId;
        public int Amount;
        public bool Fir;
    }

    public sealed class ObjectiveInput
    {
        public string Id;
        public ObjectiveKind Kind;
        public string[] ItemIds;
        public int Amount;
        public int Done;
        public bool Finished;
        public bool Fir;
    }

    public sealed class QuestInput
    {
        public string Id;
        public string Name;
        public bool Story;
        public NeedTime Time;
        public List<ObjectiveInput> Objectives;
        public List<string> Prerequisites;
        public bool OtherGate;

        /// <summary>Those of the prerequisites that have to fail.</summary>
        public List<string> HaveToFail = new List<string>();
        public List<string> ExclusiveWith;
    }

    public sealed class HideoutLevelInput
    {
        public string AreaId;

        /// <summary>The number of the game's EAreaType.</summary>
        public int Area;

        public string Label;
        public int Level;
        public int CurrentLevel;
        public bool Upgrading;
        public bool OtherRequirementsMet;

        /// <summary>What is not met besides items. Null when nobody has read it.</summary>
        public List<Gate> Gates;

        public List<ItemAmount> Items;
    }

    public sealed class CraftInput
    {
        public string ProductLabel;
        public bool Available;
        public List<ItemAmount> Items;
    }

    public sealed class BarterInput
    {
        public string TraderLabel;
        public int Level;
        public bool Available;
        public List<ItemAmount> Items;
    }

    public sealed class Need
    {
        public string ItemId;
        public long Amount;
        public bool Fir;
        public NeedTime Time;
        public NeedSource Source;
        public string Label;

        /// <summary>How far away a need is. Null when that is not known or does not apply.</summary>
        public int? Steps;

        /// <summary>The nearest quest when there are several with this label. Null for the hideout.</summary>
        public string QuestId;

        /// <summary>The hideout level that needs it. Null for quests.</summary>
        public HideoutLevelInput HideoutLevel;
    }

    /// <summary>A need that any of several items can fill. One instance is shared by all of them.</summary>
    public sealed class FlexibleNeed
    {
        public string[] ItemIds;
        public long Amount;
        public bool Fir;
        public NeedTime Time;
        public string Label;
        public string QuestId;
    }

    public sealed class CraftUse
    {
        public string ProductLabel;
        public int Amount;
        public bool Available;
    }

    public sealed class BarterUse
    {
        public string TraderLabel;
        public int Level;
        public bool Available;
    }

    public sealed class ItemUses
    {
        /// <summary>Shared by every item without uses. Never write to it.</summary>
        public static readonly ItemUses None = new ItemUses();

        public List<Need> Needs = new List<Need>();
        public List<FlexibleNeed> Flexible = new List<FlexibleNeed>();
        public List<CraftUse> Crafts = new List<CraftUse>();
        public List<BarterUse> Barters = new List<BarterUse>();
    }
}
