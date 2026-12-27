using System;
using System.Collections.Generic;

namespace MoreCheckmarks.Rules
{
    /// <summary>One item page that was opened, and how it was left.</summary>
    public sealed class PageStep
    {
        public string ItemId;

        /// <summary>The game says that an accepted quest asks for this very weapon.</summary>
        public bool WeaponAsked;

        /// <summary>Null until one is chosen: the first tab with something in it.</summary>
        public int? Tab;

        public string Filter = "";
        public float Scroll;

        /// <summary>The quests whose earlier quests are listed.</summary>
        public readonly HashSet<string> OpenChains = new HashSet<string>(StringComparer.Ordinal);
    }

    /// <summary>The items the player went through. Never holds an item twice.</summary>
    public sealed class PageTrail
    {
        private readonly List<PageStep> _steps = new List<PageStep>();

        public IReadOnlyList<PageStep> Steps => _steps;

        /// <summary>Null when it is empty.</summary>
        public PageStep Current => _steps.Count == 0 ? null : _steps[_steps.Count - 1];

        /// <summary>Goes back to the item when it is in the trail already. Returns false when it is the current one.</summary>
        public bool Open(string itemId, bool weaponAsked = false)
        {
            if (Current?.ItemId == itemId) return false;

            var at = _steps.FindIndex(step => step.ItemId == itemId);
            if (at >= 0)
                _steps.RemoveRange(at + 1, _steps.Count - at - 1);
            else
                _steps.Add(new PageStep { ItemId = itemId, WeaponAsked = weaponAsked });
            return true;
        }

        /// <summary>Returns false on the first item.</summary>
        public bool Back()
        {
            if (_steps.Count < 2) return false;

            _steps.RemoveAt(_steps.Count - 1);
            return true;
        }

        public void Clear() => _steps.Clear();
    }
}
