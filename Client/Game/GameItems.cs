using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.HandBook;
using EFT.InventoryLogic;
using EFT.UI;
using MoreCheckmarks.Rules;

namespace MoreCheckmarks.Game
{
    /// <summary>
    /// Item ids and names as the game knows them. Asking the game costs far more than a lookup, so every
    /// answer is kept until the next profile load.
    /// </summary>
    internal static class GameItems
    {
        private static readonly Dictionary<string, bool> Usable = new Dictionary<string, bool>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal);

        private static readonly Dictionary<string, string> Types = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>By the address of the template. Templates live as long as the game's item database.</summary>
        private static readonly Dictionary<IntPtr, string> Ids = new Dictionary<IntPtr, string>();

        public static void Forget()
        {
            Usable.Clear();
            Names.Clear();
            Types.Clear();
            Ids.Clear();
        }

        /// <summary>Whether the game knows the item and it is not a special quest item.</summary>
        public static bool IsUsable(string itemId)
        {
            if (Usable.TryGetValue(itemId, out var usable)) return usable;

            try
            {
                usable = Singleton<ItemFactory>.Instance.ItemTemplates.TryGetValue(new MongoID(itemId), out var template)
                         && template != null && !template.QuestItem;
            }
            catch (Exception)
            {
                usable = false; // not even an id
            }

            Usable[itemId] = usable;
            return usable;
        }

        public static string IdOf(Item item)
        {
            var template = item.Template;
            if (template == null) return null;

            if (!Ids.TryGetValue(template.Pointer, out var id))
                Ids.Add(template.Pointer, id = item.StringTemplateId);
            return id;
        }

        public static string ItemName(string itemId) => Localized(itemId + " Name");

        public static string QuestName(string questId) => Localized(questId + " name");

        public static string TraderName(string traderId) => Localized(traderId + " Nickname");

        /// <summary>The name of the main group of an item in the handbook, such as "Gear". Null when it is in none.</summary>
        public static string TypeName(string itemId)
        {
            if (Types.TryGetValue(itemId, out var type)) return type;

            try
            {
                var nodes = ItemUiContext.Instance.Handbook?.AllNodes;
                if (nodes == null) return null; // it may still be loaded later

                HandbookNode group = null;
                for (var id = itemId; !string.IsNullOrEmpty(id) && nodes.TryGetValue(id, out var node); id = node.Data.ParentId)
                    group = node;
                type = group == null || group.Data.Id == itemId ? null : Localized(group.Data.Id) ?? group.Data.Name;
            }
            catch (Exception e)
            {
                Tracker.LogOnce("Could not look into the handbook", e);
            }

            Types[itemId] = type;
            return type;
        }

        /// <summary>Puts the game's own words into the mod's texts, in the language of the player.</summary>
        public static void TakeWords()
        {
            Texts.Stash = Localized("STASH") ?? "STASH"; // in English the word is the key itself
        }

        /// <summary>Null when the game has no text for the key. It answers with the key itself then.</summary>
        public static string Localized(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (Names.TryGetValue(key, out var text)) return text;

            text = LocalizationExtensions.Localized(key, (string)null);
            if (string.IsNullOrWhiteSpace(text) || text == key) return null; // it may still be loaded later

            Names.Add(key, text);
            return text;
        }
    }
}
