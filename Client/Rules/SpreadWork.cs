using System;
using System.Collections;

namespace MoreCheckmarks.Rules
{
    /// <summary>Work in small steps, spread over as many frames as it takes.</summary>
    public sealed class SpreadWork
    {
        private readonly IEnumerator _steps;
        private readonly long _perFrame;
        private readonly Func<long> _clock;

        /// <param name="perFrame">How long it may take in one frame, in the units of the clock.</param>
        public SpreadWork(IEnumerable steps, long perFrame, Func<long> clock)
        {
            _steps = steps.GetEnumerator();
            _perFrame = perFrame;
            _clock = clock;
        }

        /// <summary>
        /// Does as many steps as fit into one frame, but always one. True when nothing is left, which is also
        /// the case after a step that failed.
        /// </summary>
        public bool Continue()
        {
            var end = _clock() + _perFrame;
            while (_steps.MoveNext())
            {
                if (_clock() >= end) return false;
            }

            return true;
        }
    }
}
