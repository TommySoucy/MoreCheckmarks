using System;
using System.Collections.Generic;

namespace MoreCheckmarks.Rules
{
    /// <summary>How the player stands with a trader.</summary>
    public readonly record struct TraderState(int LoyaltyLevel, bool Unlocked, bool Disabled, double Standing = 0)
    {
        /// <summary>A trader that is still locked has a loyalty level too, but sells nothing.</summary>
        public bool Sells(int level) => Unlocked && !Disabled && LoyaltyLevel >= level;
    }

    /// <summary>Turns the server's crafts and barters into inputs, with what the player can use today.</summary>
    public static class RecipeInputs
    {
        /// <param name="areaLevels">The level of every hideout area, by type.</param>
        /// <param name="nameOf">The name of an item, null when it has none.</param>
        public static List<CraftInput> Crafts(IEnumerable<PayloadCraft> crafts,
            IReadOnlyDictionary<int, int> areaLevels, Func<string, string> nameOf, Func<string, bool> isUsable)
        {
            var inputs = new List<CraftInput>();
            foreach (var craft in crafts)
            {
                if (craft == null) continue;

                var items = ItemsOf(craft.Items, isUsable);
                if (items.Count == 0) continue;

                var product = nameOf(craft.Product);
                if (string.IsNullOrEmpty(product)) continue;

                // A few recipes ask for no level, but nothing can be made before the area is built.
                areaLevels.TryGetValue(craft.Area, out var level);
                inputs.Add(new CraftInput
                {
                    ProductLabel = product,
                    Available = level >= Math.Max(1, craft.Level),
                    Items = items
                });
            }

            return inputs;
        }

        /// <param name="traders">Every trader the player knows, by id.</param>
        /// <param name="traderName">The game's name of a trader, null when it has none.</param>
        public static List<BarterInput> Barters(IEnumerable<PayloadBarter> barters,
            IReadOnlyDictionary<string, TraderState> traders, Func<string, string> traderName,
            Func<string, bool> isUsable)
        {
            var inputs = new List<BarterInput>();
            foreach (var barter in barters)
            {
                if (barter?.TraderId == null) continue;

                var items = ItemsOf(barter.Items, isUsable);
                if (items.Count == 0) continue;

                inputs.Add(new BarterInput
                {
                    TraderLabel = traderName(barter.TraderId) ?? barter.TraderName,
                    Level = barter.Level,
                    Available = traders.TryGetValue(barter.TraderId, out var trader) && trader.Sells(barter.Level),
                    Items = items
                });
            }

            return inputs;
        }

        /// <summary>Whether the items of the next level are spent already, by the name of an EAreaStatus.</summary>
        public static bool IsBeingBuilt(string areaStatus) => areaStatus is "Constructing" or "ReadyToInstallConstruct"
            or "Upgrading" or "ReadyToInstallUpgrade" or "AutoUpgrading";

        private static List<ItemAmount> ItemsOf(List<PayloadItem> items, Func<string, bool> isUsable)
        {
            var usable = new List<ItemAmount>(items.Count);
            foreach (var item in items)
            {
                if (item?.Id != null && isUsable(item.Id))
                    usable.Add(new ItemAmount { ItemId = item.Id, Amount = item.Amount });
            }

            return usable;
        }
    }
}
