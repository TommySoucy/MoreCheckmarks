using EFT.InventoryLogic;
using MoreCheckmarks.Rules;
using GameList = Il2CppSystem.Collections.Generic.List<EFT.InventoryLogic.Item>;

namespace MoreCheckmarks.Game
{
    /// <summary>Counts what the player has. Runs often, so it uses the same list every time.</summary>
    internal static class InventoryReader
    {
        internal const EPlayerItems AtHome =
            EPlayerItems.Stash | EPlayerItems.HideoutStashes | EPlayerItems.SortingTable;

        private static GameList _items;

        /// <summary>Counts stash and equipment. Returns how many items it looked at.</summary>
        public static int CountMenu(Inventory inventory, OwnedCounts counts)
        {
            counts.Begin();
            var items = Items(inventory, AtHome);
            var looked = items.Count;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                counts.AddStash(GameItems.IdOf(item), item.StackObjectsCount, item.MarkedAsSpawnedInSession);
            }

            looked += AddOnYou(inventory, counts);
            counts.CommitMenu();
            return looked;
        }

        /// <summary>Counts equipment only, because the stash is not there in a raid.</summary>
        public static int CountRaid(Inventory inventory, bool asScav, OwnedCounts counts)
        {
            counts.Begin();
            var looked = AddOnYou(inventory, counts);
            counts.CommitRaid(asScav);
            return looked;
        }

        private static int AddOnYou(Inventory inventory, OwnedCounts counts)
        {
            var items = Items(inventory, EPlayerItems.Equipment);
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                counts.AddOnYou(GameItems.IdOf(item), item.StackObjectsCount, item.MarkedAsSpawnedInSession);
            }

            return items.Count;
        }

        private static GameList Items(Inventory inventory, EPlayerItems which)
        {
            _items ??= new GameList();
            _items.Clear();
            inventory.GetPlayerItemsNonAlloc(_items, which);
            return _items;
        }
    }
}
