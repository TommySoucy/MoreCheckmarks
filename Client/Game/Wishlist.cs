using System;
using System.Collections.Generic;
using EFT.InventoryLogic;
using EFT.UI;

namespace MoreCheckmarks.Game
{
    /// <summary>
    /// What the player put on the wishlist. Asking the game makes new objects for each item, so its answers
    /// are kept until the list changes.
    /// </summary>
    internal static class Wishlist
    {
        private const long LookEvery = 250;

        private static readonly Dictionary<string, bool> Answers = new Dictionary<string, bool>(StringComparer.Ordinal);

        private static IntPtr _list;
        private static int _version;
        private static long _nextLook;

        /// <summary>Whether the list changed. The game does not redraw items for that. Looks four times a second.</summary>
        public static bool HasChanged()
        {
            var now = Environment.TickCount64;
            if (now < _nextLook) return false;

            _nextLook = now + LookEvery;
            var context = ItemUiContext.Instance;
            var list = context ? context.WishlistManager?._userItems : null;
            if (list == null || (list.Pointer == _list && list._version == _version)) return false;

            _list = list.Pointer;
            _version = list._version;
            Answers.Clear();
            return true;
        }

        /// <summary>Items that the game adds by itself for the hideout do not count.</summary>
        public static bool Has(string itemId, Item item)
        {
            if (Answers.TryGetValue(itemId, out var has)) return has;

            var context = ItemUiContext.Instance;
            var manager = context ? context.WishlistManager : null;
            if (manager == null) return false;

            has = manager.IsInWishlist(item.TemplateId, false, out _);
            Answers.Add(itemId, has);
            return has;
        }
    }
}
