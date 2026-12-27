using System;
using System.Collections;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.Hideout;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using MoreCheckmarks.Rules;
using GameList = Il2CppSystem.Collections.Generic.List<EFT.InventoryLogic.Item>;

namespace MoreCheckmarks.Game
{
    /// <summary>
    /// The first object of each class that comes from the game costs about a millisecond, because
    /// Il2CppInterop compiles code for that class. The first count and the first list meet more than a hundred
    /// classes and would freeze the menu for a fifth of a second. So everything is read once before, a little
    /// in each frame, and thrown away.
    /// </summary>
    internal static class FirstUse
    {
        public static IEnumerable Steps(Profile profile, QuestController quests, InventoryController inventory)
        {
            var counts = new OwnedCounts();
            var items = new GameList();
            inventory.Inventory.GetPlayerItemsNonAlloc(items, InventoryReader.AtHome | EPlayerItems.Equipment);
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                counts.AddStash(GameItems.IdOf(item), item.StackObjectsCount, item.MarkedAsSpawnedInSession);
                yield return null;
            }

            // Each kind of item has a class for its template too, also those the player does not own.
            foreach (var itemTemplate in Singleton<ItemFactory>.Instance.ItemTemplates.Values)
            {
                _ = itemTemplate.QuestItem;
                yield return null;
            }

            var levels = new List<HideoutLevelInput>();
            var areaLevels = new Dictionary<int, int>();
            var areas = Singleton<HideoutRepresentation>.Instance?.AreaDatas;
            for (var i = 0; areas != null && i < areas.Count; i++)
            {
                yield return null;
                var template = areas[i]?.Template;
                yield return null;
                _ = template?.Stages?.Count;
                yield return null;
                if (template != null) HideoutReader.Read(areas[i], levels, areaLevels);
            }

            yield return null;
            Tracker.ReadTraders(profile, new Dictionary<string, TraderState>());

            for (var i = 0; i < quests.Quests.Count; i++)
            {
                yield return null;
                var quest = quests.Quests[i];
                if (quest?.Id is string id) QuestReader.Read(quest, id);
            }

            // Taken back in the same step, so that nothing is heard before the menu is really read.
            foreach (var listen in new Action[]
                     {
                         () => GameHooks.Listen(quests), () => GameHooks.Listen(inventory),
                         () => GameHooks.Listen(profile), GameHooks.ListenToLanguage,
                         () => GameHooks.Listen(Singleton<HideoutRepresentation>.Instance)
                     })
            {
                yield return null;
                listen();
                GameHooks.StopListening();
            }

            // What the first checkmark and the first tooltip need. Otherwise the inventory opens late for them.
            var ui = ItemUiContext.Instance;
            if (!ui) yield break;

            yield return null;
            if (items.Count > 0) MarkPainter.For(items[0], false);
            yield return null;
            _ = ui.MultiLineTooltip;
            _ = ui.PriceTooltip;
            yield return null;
            _ = ui.Tooltip?._label?.text;
        }
    }
}
