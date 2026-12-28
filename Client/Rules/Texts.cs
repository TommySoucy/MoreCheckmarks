namespace MoreCheckmarks.Rules
{
    /// <summary>All of the mod's own words.</summary>
    public static class Texts
    {
        public const string MainStory = "Main story";
        public const string HiddenQuest = "Hidden quest";

        // Not constants, so that the game's own words can be put in.
        public static string Stash = "STASH";
        public static string OnYou = "ON YOU";

        /// <summary>After an amount that is owned.</summary>
        public const string OwnedFoundInRaid = "({0} found in raid)";

        /// <summary>After how many are missing, when only some of them have to be found in raid.</summary>
        public const string SomeFoundInRaid = "{0} must be found in raid";

        public const string Missing = "{0} missing";
        public const string MissingLater = "{0} missing for later";
        public const string Extra = "{0} extra";
        public const string YouHaveEnough = "You have enough";
        public const string EnoughForAll = "Enough for now and later";
        public const string EnoughNow = "Enough for now";

        /// <summary>On top of what is missing now, and what it is for.</summary>
        public const string MoreLater = "{0} more later";
        public const string ForUses = "for {0}";

        public const string OnWishlist = "On wishlist";

        public const string Now = "Now";
        public const string Later = "Later";
        public const string AnyOfSeveral = "Any of several items";
        public const string Crafts = "Crafts";
        public const string Barters = "Barters";
        public const string Also = "Also";

        public const string More = "+{0} more";
        public const string Times = "x{0}";
        public const string TraderLevel = "{0} LL{1}";

        public const string OneUpgrade = "1 upgrade";
        public const string Upgrades = "{0} upgrades";
        public const string OneQuest = "1 quest";
        public const string Quests = "{0} quests";
        public const string OneCraft = "1 craft";
        public const string CraftCount = "{0} crafts";
        public const string OneBarter = "1 barter";
        public const string BarterCount = "{0} barters";
        public const string OneFlexibleQuest = "1 flexible quest";
        public const string FlexibleQuests = "{0} flexible quests";
        public const string OneQuestAway = "1 quest away";
        public const string QuestsAway = "{0} quests away";

        // ---- The item page

        public const string Details = "Details";
        public const string Close = "Close (Esc)";
        public const string KeepThem = "Keep them: {0} more needed now";
        public const string GetThem = "{0} needed now, and you have none";
        public const string EnoughForNow = "Enough for now, {0} more needed later";
        public const string OnlyLater = "Not needed now, {0} more needed later";
        public const string WouldDoNow = "Would do for a current quest that takes any of several";
        public const string WouldDoLater = "Would do for a later quest that takes any of several";
        public const string WeaponAsked = "An accepted quest asks for this weapon";
        public const string NotNeeded = "No quest or hideout level needs it";
        public const string NeededNow = "Needed now";
        public const string WithLater = "With everything later";
        public const string Of = "{0:N0} of {1:N0}";

        public const string NeededFor = "Needed for";
        public const string HowToGet = "How to get it";
        public const string Nothing =
            "Nothing needs this item, and there is no known way to get it besides finding it.";
        public const string Loading = "Loading...";
        public const string NoServer =
            "The server half of MoreCheckmarks does not answer, so this is not known. Is it installed and up to date?";

        public const string Hideout = "Hideout";
        public const string Accepted = "accepted";
        public const string ReadyToAccept = "ready to accept";
        public const string ReadyToBuild = "ready to build";
        public const string AnyOf = "any of {0} items";
        public const string FoundInRaid = "found in raid";

        public const string NeedsLevel = "needs level {0}";
        public const string NeedsTrader = "needs {0} unlocked";
        public const string NeedsLoyalty = "needs {0} LL{1}";
        public const string NeedsStanding = "needs {0} standing {1}";
        public const string NeedsOneQuest = "needs 1 more quest for {0}";
        public const string NeedsQuests = "needs {1} more quests for {0}";
        public const string NeedsFail = "only if {0} fails";
        public const string NeedsNumber = "needs {0} {1}";
        public const string NeedsSkill = "needs skill {0} {1}";
        public const string WaitsOnStory = "waits on the story";
        public const string OpensLater = "opens later";
        public const string DeadEnd = "a quest before it cannot be done";
        public const string NotOpenYet = "not open yet";

        public const string ShowOneBefore = "show the quest before it";
        public const string ShowBefore = "show the {0} quests before it";
        public const string HideBefore = "hide the quests before it";

        public const string CanMake = "Your hideout can make";
        public const string OpenToYou = "Open to you";
        public const string NotBuilt = "not built yet";
        public const string After = "after {0}";
        public const string NotUnlocked = "not unlocked yet";
        public const string TraderLocked = "trader not unlocked yet";
        public const string WithoutParts = "without parts";
        public const string WithParts = "with {0} parts";
        public const string YouHaveLevel = "you have LL{0}";
        public const string Tool = "tool";
        public const string Dogtags = "dogtags level {0}+";
        public const string DogtagsOfAnySide = "any dogtag, level {0}+";
        public const string NotExamined = "{0} (not examined yet)";
        public const string All = "All";
        public const string OtherType = "Other";

        public const string Buy = "Buy from traders";
        public const string Craft = "Craft";
        public const string Barter = "Barter";
        public const string Rewards = "Quest rewards";
    }
}
