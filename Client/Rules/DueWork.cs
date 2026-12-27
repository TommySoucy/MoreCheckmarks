namespace MoreCheckmarks.Rules
{
    /// <summary>
    /// Work that somebody asked for. When it fails it stays due, but is tried again once a second at most,
    /// however often it is asked for. Times are in milliseconds of any clock that only goes up.
    /// </summary>
    public sealed class DueWork
    {
        private const long RetryAfter = 1000;

        private long _notBefore = long.MinValue;

        /// <summary>Somebody asked for it, though it may have to wait.</summary>
        public bool IsMarked { get; private set; }

        /// <summary>The first reason since the work was last begun. For the log.</summary>
        public string Why { get; private set; }

        public void Mark(string why)
        {
            if (!IsMarked) Why = why;
            IsMarked = true;
        }

        public bool IsDue(long now) => IsMarked && now >= _notBefore;

        /// <summary>Call it before the work, so that nothing asked for in the meantime is lost.</summary>
        public void Begin()
        {
            IsMarked = false;
            _notBefore = long.MinValue;
        }

        public void Failed(long now)
        {
            IsMarked = true;
            _notBefore = now + RetryAfter;
        }

        /// <summary>Everything is different now, so there is no reason to wait any longer.</summary>
        public void Hurry() => _notBefore = long.MinValue;
    }
}
