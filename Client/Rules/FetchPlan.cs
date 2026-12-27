namespace MoreCheckmarks.Rules
{
    /// <summary>
    /// When to ask the server and which answer to take. A profile load gets one request and up to three more
    /// when that fails. Times are in milliseconds of any clock that only goes up.
    /// </summary>
    public sealed class FetchPlan
    {
        private const int Retries = 3;
        private const long RetryAfter = 5000;
        private const long LongestHold = 2000;

        private int _number;
        private int _retriesLeft;
        private bool _waiting;
        private long _retryAt = long.MaxValue;
        private long _holdUntil = long.MinValue;

        /// <summary>A profile was loaded. Returns the number of the request to send.</summary>
        public int Start(long now)
        {
            _retriesLeft = Retries;
            _holdUntil = now + LongestHold;
            return Send();
        }

        public bool RetryDue(long now) => now >= _retryAt;

        /// <summary>Returns the number of the request to send once a retry is due.</summary>
        public int Next()
        {
            _retriesLeft--;
            return Send();
        }

        /// <summary>False when the answer is not the one that is waited for.</summary>
        public bool Succeeded(int number) => Take(number);

        /// <summary>True when this was the last try, so once per profile load at most.</summary>
        public bool Failed(int number, long now)
        {
            if (!Take(number)) return false;
            if (_retriesLeft == 0) return true;

            _retryAt = now + RetryAfter;
            return false;
        }

        /// <summary>
        /// Whether the first answer is still on its way. It takes some milliseconds, so waiting for it saves
        /// building the list twice.
        /// </summary>
        public bool Holds(long now) => _waiting && now < _holdUntil;

        /// <summary>Takes no answer any more.</summary>
        public void Stop()
        {
            _number++;
            _waiting = false;
            _retryAt = long.MaxValue;
        }

        private int Send()
        {
            _waiting = true;
            _retryAt = long.MaxValue;
            return ++_number;
        }

        private bool Take(int number)
        {
            if (!_waiting || number != _number) return false;

            _waiting = false;
            _holdUntil = long.MinValue;
            return true;
        }
    }
}
