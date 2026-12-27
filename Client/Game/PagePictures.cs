using System;
using System.Collections.Generic;
using System.Diagnostics;
using Comfort.Common;
using EFT;
using EFT.Hideout;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using UnityEngine;
using UnityEngine.UI;

namespace MoreCheckmarks.Game
{
    /// <summary>The game's own pictures for the item page: items, traders and hideout areas.</summary>
    internal static class PagePictures
    {
        /// <summary>How long icons may be asked for in one frame. The game draws them in the background.</summary>
        private static readonly long PerFrame = Stopwatch.Frequency * 3 / 1000;

        /// <summary>Null while the icon has not been asked for, or when there is none.</summary>
        private static readonly Dictionary<(string Id, bool Large), ItemIcon> Icons =
            new Dictionary<(string Id, bool Large), ItemIcon>();

        private static readonly Dictionary<string, Sprite> Areas = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        /// <summary>Asked for in the order in which they came into view, the last first: that is what is seen now.</summary>
        private static readonly Stack<(string Id, bool Large)> Wanted = new Stack<(string Id, bool Large)>();

        /// <summary>Null while there is none yet. Ask again in the next frame.</summary>
        public static Sprite Item(string itemId, bool large)
        {
            var key = (itemId, large);
            if (!Icons.TryGetValue(key, out var icon))
            {
                Icons.Add(key, null);
                Wanted.Push(key);
                return null;
            }

            var sprite = icon?.Sprite;
            return sprite ? sprite : null;
        }

        /// <summary>Asks the game for the icons that are wanted, a few at a time.</summary>
        public static void Update()
        {
            if (Wanted.Count == 0) return;

            var start = Stopwatch.GetTimestamp();
            do
            {
                var key = Wanted.Pop();
                try
                {
                    var factory = Singleton<ItemFactory>.Instance;
                    // A weapon is only whole as the game's own version of it.
                    var item = factory.GetPresetItem(key.Id) ??
                               factory.CreateItem(MongoID.Generate().ToString(), key.Id, null);
                    if (item != null) Icons[key] = ItemViewFactory.LoadItemIcon(item, key.Large ? 2 : 1);
                }
                catch (Exception e)
                {
                    Tracker.LogOnce($"Could not get the icon of item {key.Id}", e);
                }
            } while (Wanted.Count > 0 && Stopwatch.GetTimestamp() - start < PerFrame);
        }

        /// <summary>The page is closed. The game keeps its icons itself, so they come back at once.</summary>
        public static void Forget()
        {
            Icons.Clear();
            Wanted.Clear();
            Areas.Clear();
        }

        /// <summary>Puts the portrait in as soon as the game has it.</summary>
        public static void Trader(string traderId, Image image)
        {
            try
            {
                Tracker.TraderInfo(traderId)?.GetAndAssignAvatar(image, default, true);
            }
            catch (Exception e)
            {
                Tracker.LogOnce("Could not get a portrait", e);
            }
        }

        /// <summary>Null when there is none.</summary>
        public static Sprite Area(string area)
        {
            if (Areas.TryGetValue(area, out var sprite)) return sprite;

            try
            {
                var areas = Singleton<HideoutRepresentation>.Instance?.AreaDatas;
                for (var i = 0; areas != null && i < areas.Count; i++)
                {
                    var template = areas[i]?.Template;
                    if (template != null) Areas[((int)template.Type).ToString()] = template.AreaIcon;
                }
            }
            catch (Exception e)
            {
                Tracker.LogOnce("Could not get the symbols of the hideout", e);
            }

            return Areas.TryGetValue(area, out sprite) ? sprite : null;
        }
    }
}
