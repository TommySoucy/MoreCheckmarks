using System;
using System.Collections.Generic;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI.DragAndDrop;
using MoreCheckmarks.Rules;
using UnityEngine;

namespace MoreCheckmarks.Game
{
    /// <summary>
    /// The checkmarks on screen. The game draws an item again only when that item changes, so the others are
    /// drawn again here when what is needed or owned changes.
    /// </summary>
    internal static class VisibleMarks
    {
        private sealed class Entry
        {
            public QuestItemViewPanel Panel;
            public Item Item;
            public QuestController Quests;

            /// <summary>What a hideout level asks for. The game's own checkmark says there that it must be found in raid.</summary>
            public bool IsRequirement;

            /// <summary>The colour of the game's own checkmark, to give the panel back as it was.</summary>
            public Color GameColor;

            /// <summary>What is drawn. Null while the game's own checkmark is left alone.</summary>
            public Mark? Mark;

            public Color Color;

            /// <summary>Null when the game has to be asked again.</summary>
            public bool? GameSaysNeeded;
        }

        private static readonly Dictionary<IntPtr, Entry> Entries = new Dictionary<IntPtr, Entry>();
        private static readonly List<IntPtr> Dead = new List<IntPtr>();

        /// <summary>The needs at the last redraw. They are a new object each time they are built.</summary>
        private static NeedsIndex _needs;

        public static bool Any => Entries.Count > 0;

        /// <summary>Set while the game draws an item that a hideout level asks for.</summary>
        public static bool DrawingRequirement { get; set; }

        /// <summary>The game has just drawn its own checkmark, or none.</summary>
        public static void Shown(QuestItemViewPanel panel, QuestController quests, Item item)
        {
            Tracker.EnsureFresh();

            var key = panel.Pointer;
            if (!Entries.TryGetValue(key, out var entry) || !entry.Panel)
            {
                entry = new Entry { Panel = panel, GameColor = panel._questIconImage.color };
                Entries[key] = entry;
            }

            entry.Item = item;
            entry.Quests = quests;
            entry.IsRequirement |= DrawingRequirement; // the game may draw it again later, on its own
            entry.GameSaysNeeded = null;
            Draw(entry, true);

            if (!panel._questItemLabel) return;

            // Only the item window has these words, "Quest item", beside the checkmark. The game takes them away
            // only where it draws a checkmark itself.
            if (!item.QuestItem) panel._questItemLabel.gameObject.SetActive(false);

            // Closing the window destroys the panel, and the next redraw drops it. Without a redraw for each
            // window they would pile up.
            ScreenUpdater.RedrawSoon();
        }

        /// <summary>
        /// The game puts the item away. Not when the panel is only disabled: that also happens when the player
        /// looks at another tab, and coming back does not draw it again.
        /// </summary>
        public static void Removed(QuestItemViewPanel panel)
        {
            if (panel && Entries.Remove(panel.Pointer, out var entry))
                panel._questIconImage.color = entry.GameColor;
        }

        /// <summary>Draws the checkmarks that changed.</summary>
        public static void Refresh()
        {
            // They are built again when a quest changes. Until then the game's answers stay the same.
            var askAgain = !ReferenceEquals(_needs, Tracker.Index);
            _needs = Tracker.Index;

            foreach (var pair in Entries)
            {
                try
                {
                    var entry = pair.Value;
                    if (!entry.Panel)
                    {
                        Dead.Add(pair.Key);
                        continue;
                    }

                    if (askAgain) entry.GameSaysNeeded = null;
                    Draw(entry, false);
                }
                catch (Exception e)
                {
                    Tracker.LogOnce("Could not draw a checkmark again", e);
                }
            }

            foreach (var key in Dead) Entries.Remove(key);
            Dead.Clear();
        }

        /// <summary>Finds the item of a checkmark. False when the mod has not drawn it.</summary>
        public static bool TryGet(QuestItemViewPanel panel, out Item item, out bool gameSaysNeeded)
        {
            Entries.TryGetValue(panel.Pointer, out var entry);
            item = entry?.Item;
            gameSaysNeeded = entry?.GameSaysNeeded ?? false;
            return entry?.Mark != null;
        }

        /// <summary>Whether the game asks for this weapon for an accepted quest, as far as it is on screen.</summary>
        public static bool IsAskedFor(Item item)
        {
            foreach (var entry in Entries.Values)
            {
                if (entry.GameSaysNeeded == true && entry.Item != null && entry.Item.Pointer == item.Pointer) return true;
            }

            return false;
        }

        private static void Draw(Entry entry, bool justShown)
        {
            // The uses of an item that is not examined would tell what it is.
            if (entry.IsRequirement || !IsExamined(entry))
            {
                if (entry.Mark != null) entry.Panel._questIconImage.color = entry.GameColor;
                entry.Mark = null;
                return;
            }

            var gameSaysNeeded = entry.GameSaysNeeded ??= GameSaysNeeded(entry, justShown);
            var mark = MarkPainter.For(entry.Item, gameSaysNeeded);
            var color = Settings.ColorOf(mark.Color);
            if (!justShown && mark == entry.Mark && color == entry.Color) return;

            MarkPainter.Apply(entry.Panel, mark);
            entry.Mark = mark;
            entry.Color = color;
        }

        private static bool IsExamined(Entry entry) =>
            entry.Quests?.PlayerInventoryController?.Examined(entry.Item) ?? false;

        /// <summary>
        /// Special quest items, and weapons that fit an accepted quest. The needs know nothing of these, so the
        /// game decides. It goes through the accepted quests for that, so it is asked for no other item and
        /// its answer is kept.
        /// </summary>
        private static bool GameSaysNeeded(Entry entry, bool justShown)
        {
            var panel = entry.Panel;
            if (justShown && panel._tooltipQuest == null) return false; // it looked for one a moment ago
            if (!entry.Item.QuestItem && entry.Item.TryCast<Weapon>() == null) return false;

            if (!justShown)
            {
                // The answer also sets these, but does not take them away.
                panel._tooltipDescription = null;
                panel._tooltipQuest = null;
                panel._tooltipText = null;
            }

            return panel.PanelType(entry.Quests, entry.Item) == QuestItemViewPanel.EPanelViewType.Quest;
        }
    }
}
