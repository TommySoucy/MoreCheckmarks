using System;
using System.Collections.Generic;
using Diz.Binding;
using EFT;
using EFT.Hideout;
using EFT.InventoryLogic;
using EFT.Quests;
using Il2CppInterop.Runtime;
using MoreCheckmarks.Rules;
using Connectors = EFT.Quests.ConditionsConnectorsManager<EFT.Quests.Quest>;

namespace MoreCheckmarks.Game
{
    /// <summary>
    /// Listens to the game's own events. They only mark work as due. The delegates are made once and kept
    /// here, because the game does not keep them from being collected.
    /// </summary>
    internal static class GameHooks
    {
        private static readonly List<Action> Undo = new List<Action>();

        private static readonly Il2CppSystem.Action<Quest> QuestAdded =
            Make<Il2CppSystem.Action<Quest>>((Action<Quest>)(_ => Tracker.NeedsDue("new quest")));

        private static readonly Il2CppSystem.Action<Conditional<Quest>> QuestStatus =
            Make<Il2CppSystem.Action<Conditional<Quest>>>(
                (Action<Conditional<Quest>>)(_ => Tracker.NeedsDue("quest status")));

        private static readonly Il2CppSystem.Action QuestList =
            Make<Il2CppSystem.Action>((Action)(() => Tracker.NeedsDue("quest list")));

        private static readonly Connectors.ConditionValueChangeDelegate QuestProgress =
            Make<Connectors.ConditionValueChangeDelegate>(
                (Action<Quest, EQuestStatus, Condition, bool>)OnQuestProgress);

        private static readonly Il2CppSystem.Action AreaChanged =
            Make<Il2CppSystem.Action>((Action)(() => Tracker.NeedsDue("hideout area")));

        private static readonly Il2CppSystem.Action<bool> AreaLevel =
            Make<Il2CppSystem.Action<bool>>((Action<bool>)(_ => Tracker.NeedsDue("hideout level")));

        private static readonly Il2CppSystem.Action<Profile.TraderInfo> TraderLevel =
            Make<Il2CppSystem.Action<Profile.TraderInfo>>(
                (Action<Profile.TraderInfo>)(_ => Tracker.NeedsDue("trader level")));

        private static readonly Il2CppSystem.Action<BaseSkill> SkillLevel =
            Make<Il2CppSystem.Action<BaseSkill>>((Action<BaseSkill>)(_ => Tracker.NeedsDue("skill level")));

        private static readonly Il2CppSystem.Action<AddItemEventArgs> ItemAdded =
            Make<Il2CppSystem.Action<AddItemEventArgs>>(
                (Action<AddItemEventArgs>)(_ => Tracker.CountsDue("item added")));

        private static readonly Il2CppSystem.Action<RemoveItemEventArgs> ItemRemoved =
            Make<Il2CppSystem.Action<RemoveItemEventArgs>>(
                (Action<RemoveItemEventArgs>)(_ => Tracker.CountsDue("item removed")));

        private static readonly Il2CppSystem.Action<RefreshItemEventArgs> ItemChanged =
            Make<Il2CppSystem.Action<RefreshItemEventArgs>>(
                (Action<RefreshItemEventArgs>)(_ => Tracker.CountsDue("item changed")));

        private static T Make<T>(Delegate handler) where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase =>
            DelegateSupport.ConvertDelegate<T>(handler);

        public static void Listen(QuestController quests)
        {
            Add(() => quests.add_OnNewQuestsAdded(QuestAdded), () => quests.remove_OnNewQuestsAdded(QuestAdded));
            Add(() => quests.add_OnConditionalStatusChanged(QuestStatus),
                () => quests.remove_OnConditionalStatusChanged(QuestStatus));

            // Daily quests are loaded late and leave when they expire, without either of the events above.
            var list = quests.Quests.ItemsChanged;
            Add(() => list.add__onChange(QuestList), () => list.remove__onChange(QuestList));

            var progress = quests.ConditionsConnectorsManager;
            Add(() => progress.add_OnConditionValueChanged(QuestProgress),
                () => progress.remove_OnConditionValueChanged(QuestProgress));
        }

        public static void Listen(InventoryController inventory)
        {
            Add(() => inventory.add_AddItemEvent(ItemAdded), () => inventory.remove_AddItemEvent(ItemAdded));
            Add(() => inventory.add_RemoveItemEvent(ItemRemoved),
                () => inventory.remove_RemoveItemEvent(ItemRemoved));
            Add(() => inventory.add_RefreshItemEvent(ItemChanged),
                () => inventory.remove_RefreshItemEvent(ItemChanged));
        }

        public static void Listen(HideoutRepresentation hideout)
        {
            Add(() => hideout.add_OnAreaUpdated(AreaChanged), () => hideout.remove_OnAreaUpdated(AreaChanged));

            // The event above comes only when a level is finished, not when one is started.
            foreach (var area in hideout.AreaDatas)
            {
                BindableEvent status = area.StatusUpdated;
                BindableEvent<bool> level = area.LevelUpdated;
                Add(() => status.add__onChange(AreaChanged), () => status.remove__onChange(AreaChanged));
                Add(() => level.add__onChange(AreaLevel), () => level.remove__onChange(AreaLevel));
            }
        }

        /// <summary>Hideout levels, crafts and barters depend on trader and skill levels.</summary>
        public static void Listen(Profile profile)
        {
            Add(() => profile.add_OnTraderLoyaltyChanged(TraderLevel),
                () => profile.remove_OnTraderLoyaltyChanged(TraderLevel));
            var skills = profile.Skills;
            Add(() => skills.add_OnSkillLevelChanged(SkillLevel), () => skills.remove_OnSkillLevelChanged(SkillLevel));
        }

        public static void StopListening()
        {
            foreach (var undo in Undo)
            {
                try
                {
                    undo();
                }
                catch (Exception e)
                {
                    Tracker.LogOnce("Could not stop listening to the game", e);
                }
            }

            Undo.Clear();
        }

        /// <summary>One event that cannot be used must not cost the others.</summary>
        private static void Add(Action listen, Action undo)
        {
            try
            {
                listen();
                Undo.Add(undo);
            }
            catch (Exception e)
            {
                Tracker.LogOnce("Could not listen to the game", e);
            }
        }

        /// <summary>Kills and the like end up here too, so only objectives about items count.</summary>
        private static void OnQuestProgress(Quest quest, EQuestStatus status, Condition condition, bool notify)
        {
            try
            {
                if (status == EQuestStatus.AvailableForFinish && QuestReader.KindOf(condition) != null)
                    Tracker.NeedsDue("quest progress");
            }
            catch (Exception e)
            {
                Tracker.LogOnce("Could not read quest progress", e);
            }
        }
    }
}
