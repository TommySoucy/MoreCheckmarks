using System.Collections.Generic;

namespace MoreCheckmarks.Rules
{
    public enum NeedTime { Now, Later }

    public enum NeedSource { Quest, Hideout }

    public enum ObjectiveKind { Handover, Find, Leave, Beacon }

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
        public List<string> ExclusiveWith;
    }

    public sealed class HideoutLevelInput
    {
        public string AreaId;
        public string Label;
        public int Level;
        public int CurrentLevel;
        public bool Upgrading;
        public bool OtherRequirementsMet;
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
    }

    /// <summary>A need that any of several items can fill. One instance is shared by all of them.</summary>
    public sealed class FlexibleNeed
    {
        public string[] ItemIds;
        public long Amount;
        public bool Fir;
        public NeedTime Time;
        public string Label;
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
