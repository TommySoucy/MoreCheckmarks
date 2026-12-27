using System.Collections.Generic;

namespace MoreCheckmarks.Rules
{
    /// <summary>What every item is used for, looked up by item id.</summary>
    public sealed class NeedsIndex
    {
        private readonly Dictionary<string, ItemUses> _uses;

        internal NeedsIndex(Dictionary<string, ItemUses> uses)
        {
            _uses = uses;
        }

        public ItemUses For(string itemId) =>
            itemId != null && _uses.TryGetValue(itemId, out var uses) ? uses : ItemUses.None;
    }
}
