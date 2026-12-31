using System;
using System.Collections.Generic;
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

        private static readonly Il2CppSystem.Action TraderAvailable =
            Make<Il2CppSystem.Action>((Action)(() => Tracker.NeedsDue("trader available")));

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

        private static readonly Il2CppSystem.Action Language =
            Make<Il2CppSystem.Action>((Action)Tracker.LanguageChanged);

        private static T Make<T>(Delegate handler) where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase =>
            DelegateSupport.ConvertDelegate<T>(handler);

        public static void Listen(QuestController quests)
        {
            Add(() => quests, q => q.add_OnNewQuestsAdded(QuestAdded), q => q.remove_OnNewQuestsAdded(QuestAdded));
            Add(() => quests, q => q.add_OnConditionalStatusChanged(QuestStatus),
                q => q.remove_OnConditionalStatusChanged(QuestStatus));

            // Daily quests are loaded late and leave when they expire, without either of the events above.
            Add(() => quests.Quests.ItemsChanged, list => list.add__onChange(QuestList),
                list => list.remove__onChange(QuestList));

            Add(() => quests.ConditionsConnectorsManager, m => m.add_OnConditionValueChanged(QuestProgress),
                m => m.remove_OnConditionValueChanged(QuestProgress));
        }

        public static void Listen(InventoryController inventory)
        {
            Add(() => inventory, i => i.add_AddItemEvent(ItemAdded), i => i.remove_AddItemEvent(ItemAdded));
            Add(() => inventory, i => i.add_RemoveItemEvent(ItemRemoved), i => i.remove_RemoveItemEvent(ItemRemoved));
            Add(() => inventory, i => i.add_RefreshItemEvent(ItemChanged),
                i => i.remove_RefreshItemEvent(ItemChanged));
        }

        public static void Listen(HideoutRepresentation hideout)
        {
            Add(() => hideout, h => h.add_OnAreaUpdated(AreaChanged), h => h.remove_OnAreaUpdated(AreaChanged));

            // The event above comes only when a level is finished, not when one is started.
            try
            {
                foreach (var area in hideout.AreaDatas)
                {
                    Add(() => area.StatusUpdated, e => e.add__onChange(AreaChanged),
                        e => e.remove__onChange(AreaChanged));
                    Add(() => area.LevelUpdated, e => e.add__onChange(AreaLevel), e => e.remove__onChange(AreaLevel));
                }
            }
            catch (Exception e)
            {
                Tracker.LogOnce("Could not listen to the hideout", e);
            }
        }

        /// <summary>Quests, hideout levels, crafts and barters depend on traders and skill levels.</summary>
        public static void Listen(Profile profile)
        {
            Add(() => profile, p => p.add_OnTraderLoyaltyChanged(TraderLevel),
                p => p.remove_OnTraderLoyaltyChanged(TraderLevel));
            Add(() => profile.Skills, s => s.add_OnSkillLevelChanged(SkillLevel),
                s => s.remove_OnSkillLevelChanged(SkillLevel));

            // The event above does not come when a trader is unlocked.
            try
            {
                foreach (var pair in profile.TradersInfo)
                {
                    var trader = pair.Value;
                    if (trader == null) continue;

                    Add(() => trader, t => t.add_OnAvailabilityChanged(TraderAvailable),
                        t => t.remove_OnAvailabilityChanged(TraderAvailable));
                }
            }
            catch (Exception e)
            {
                Tracker.LogOnce("Could not listen to the traders", e);
            }
        }

        public static void ListenToLanguage()
        {
            try
            {
                var undo = LocalizationManager.Instance.AddLocaleUpdateListener(Language);
                Undo.Add(() => undo.Invoke());
            }
            catch (Exception e)
            {
                Tracker.LogOnce("Could not listen to the language", e);
            }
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

        /// <summary>One event that cannot be used, or not even be found, must not cost the others.</summary>
        private static void Add<T>(Func<T> find, Action<T> listen, Action<T> undo)
        {
            try
            {
                var source = find();
                listen(source);
                Undo.Add(() => undo(source));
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
