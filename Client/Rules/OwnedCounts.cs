using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MoreCheckmarks.Rules
{
    /// <summary>
    /// How many of each item the player has. Holds numbers only, so what was counted at the menu stays right
    /// in a raid, where the stash is gone.
    /// </summary>
    public sealed class OwnedCounts
    {
        private struct Count
        {
            public long Fir;
            public long Total;
        }

        private Dictionary<string, Count> _stash = New();
        private Dictionary<string, Count> _gear = New();
        private Dictionary<string, Count> _carried = New();
        private Dictionary<string, Count> _nextStash = New();
        private Dictionary<string, Count> _nextOnYou = New();
        private bool _inRaid;
        private bool _gearAtHome;

        private static Dictionary<string, Count> New() => new Dictionary<string, Count>(StringComparer.Ordinal);

        /// <summary>Starts a new count. The last one stays in use until this one is committed.</summary>
        public void Begin()
        {
            _nextStash.Clear();
            _nextOnYou.Clear();
        }

        public void AddStash(string itemId, int amount, bool fir) => Add(_nextStash, itemId, amount, fir);

        public void AddOnYou(string itemId, int amount, bool fir) => Add(_nextOnYou, itemId, amount, fir);

        public void CommitMenu()
        {
            (_stash, _nextStash) = (_nextStash, _stash);
            (_gear, _nextOnYou) = (_nextOnYou, _gear);
            _carried.Clear();
            _inRaid = _gearAtHome = false;
        }

        /// <summary>Takes over only what is carried. A Scav leaves the PMC's gear at home.</summary>
        public void CommitRaid(bool asScav)
        {
            (_carried, _nextOnYou) = (_nextOnYou, _carried);
            _inRaid = true;
            _gearAtHome = asScav;
        }

        public void Clear()
        {
            _stash.Clear();
            _gear.Clear();
            _carried.Clear();
            _inRaid = _gearAtHome = false;
        }

        public Owned For(string itemId)
        {
            if (itemId == null) return default;

            _stash.TryGetValue(itemId, out var stash);
            (_inRaid ? _carried : _gear).TryGetValue(itemId, out var onYou);
            if (_gearAtHome && _gear.TryGetValue(itemId, out var gear))
            {
                stash.Fir += gear.Fir;
                stash.Total += gear.Total;
            }

            return new Owned(stash.Fir, stash.Total, onYou.Fir, onYou.Total);
        }

        private static void Add(Dictionary<string, Count> counts, string itemId, int amount, bool fir)
        {
            if (itemId == null) return;

            ref var count = ref CollectionsMarshal.GetValueRefOrAddDefault(counts, itemId, out _);
            count.Total += amount;
            if (fir) count.Fir += amount;
        }
    }
}
