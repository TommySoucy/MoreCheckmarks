using System;
using System.Collections;
using System.Collections.Generic;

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

        /// <summary>
        /// Several parts, one after another. One that fails is reported and does not cost the next ones.
        /// </summary>
        public static IEnumerable InTurn(IEnumerable<IEnumerable> parts, Action<Exception> failed)
        {
            foreach (var part in parts)
            {
                var steps = part.GetEnumerator();
                while (Next(steps, failed)) yield return null;
                yield return null;
            }
        }

        private static bool Next(IEnumerator steps, Action<Exception> failed)
        {
            try
            {
                return steps.MoveNext();
            }
            catch (Exception e)
            {
                failed(e);
                return false;
            }
        }
    }
}
