using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.Hideout;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using MoreCheckmarks.Rules;
using GameList = Il2CppSystem.Collections.Generic.List<EFT.InventoryLogic.Item>;
using TemplateList = Il2CppSystem.Collections.Generic.List<EFT.InventoryLogic.ItemTemplate>;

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
            var items = new GameList();
            foreach (var step in InTurn(new[]
                     {
                         Items(inventory, items), Templates(), Areas(), Traders(profile), Quests(quests),
                         Listeners(profile, quests, inventory), Drawing(items)
                     }))
                yield return step;
        }

        /// <summary>
        /// A part that fails here only costs time later, so it is no error. The readers still report on their own what
        /// they cannot read.
        /// </summary>
        private static IEnumerable InTurn(IEnumerable<IEnumerable> parts) =>
            SpreadWork.InTurn(parts, e => Tracker.Debug($"First use: left something out: {e}"));

        private static IEnumerable Items(InventoryController inventory, GameList items)
        {
            var counts = new OwnedCounts();
            inventory.Inventory.GetPlayerItemsNonAlloc(items, InventoryReader.AtHome | EPlayerItems.Equipment);
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                counts.AddStash(GameItems.IdOf(item), item.StackObjectsCount, item.MarkedAsSpawnedInSession);
                yield return null;
            }
        }

        /// <summary>Each kind of item has a class for its template too, also those the player does not own.</summary>
        private static IEnumerable Templates()
        {
            // The game may add templates in the meantime, so this walks a copy. It is a list of the game, because
            // one of ours would need an object for every template at once.
            var templates = new TemplateList(Singleton<ItemFactory>.Instance.ItemTemplates.Values);
            for (var i = 0; i < templates.Count; i++)
            {
                _ = templates[i]?.QuestItem;
                yield return null;
            }
        }

        private static IEnumerable Areas()
        {
            var areas = Singleton<HideoutRepresentation>.Instance?.AreaDatas;
            var levels = new List<HideoutLevelInput>();
            var areaLevels = new Dictionary<int, int>();
            foreach (var step in InTurn(Enumerable.Range(0, areas?.Count ?? 0)
                         .Select(i => Area(areas, i, levels, areaLevels))))
                yield return step;
        }

        private static IEnumerable Area(Il2CppSystem.Collections.Generic.List<AreaData> areas, int i,
            List<HideoutLevelInput> levels, Dictionary<int, int> areaLevels)
        {
            var template = areas[i]?.Template;
            if (template == null || !template.Enabled) yield break;

            yield return null;
            _ = template.Stages?.Count;
            yield return null;
            HideoutReader.Read(areas[i], levels, areaLevels);
        }

        private static IEnumerable Traders(Profile profile)
        {
            Tracker.ReadTraders(profile, new Dictionary<string, TraderState>());
            yield break;
        }

        private static IEnumerable Quests(QuestController quests)
        {
            foreach (var step in InTurn(Enumerable.Range(0, quests.Quests.Count).Select(i => Quest(quests, i))))
                yield return step;
        }

        private static IEnumerable Quest(QuestController quests, int i)
        {
            var quest = quests.Quests[i];
            if (quest?.Id is string id) QuestReader.Read(quest, id);
            yield break;
        }

        private static IEnumerable Listeners(Profile profile, QuestController quests, InventoryController inventory)
        {
            var hideout = Singleton<HideoutRepresentation>.Instance;
            var all = new List<Action>
            {
                () => GameHooks.Listen(quests), () => GameHooks.Listen(inventory),
                () => GameHooks.Listen(profile), GameHooks.ListenToLanguage
            };
            if (hideout?.AreaDatas != null) all.Add(() => GameHooks.Listen(hideout));

            foreach (var step in InTurn(all.Select(Listener))) yield return step;
        }

        /// <summary>Taken back in the same step, so that nothing is heard before the menu is really read.</summary>
        private static IEnumerable Listener(Action listen)
        {
            try
            {
                listen();
            }
            finally
            {
                GameHooks.StopListening();
            }

            yield break;
        }

        /// <summary>
        /// What the first checkmark and the first tooltip need. Otherwise the inventory opens late for them.
        /// </summary>
        private static IEnumerable Drawing(GameList items)
        {
            var ui = ItemUiContext.Instance;
            if (!ui) yield break;

            yield return null;
            if (items.Count > 0) MarkPainter.For(items[0], false);
            yield return null;
            _ = ui.MultiLineTooltip;
            _ = ui.PriceTooltip;
            yield return null;
            _ = ui.Tooltip?._label?.text;
            foreach (var step in ItemPage.FirstUse()) yield return step;
        }
    }
}
