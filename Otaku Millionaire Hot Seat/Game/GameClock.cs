using System;
using System.Diagnostics;

namespace Otaku_Millionaire_Hot_Seat.Game
{
    /// <summary>
    /// The question countdown clock. It measures real elapsed time rather than counting timer ticks, so it
    /// stays accurate even when the user interface is busy.
    /// </summary>
    public sealed class GameClock
    {
        private readonly Func<TimeSpan> _now;
        private TimeSpan _remainingWhenSet = TimeSpan.Zero;
        private TimeSpan _startedAt;
        private bool _running;

        /// <param name="now">A steadily increasing time source. Leave null to use the system's
        /// high-resolution timer; tests supply their own.</param>
        public GameClock(Func<TimeSpan> now = null)
        {
            _now = now ?? SystemNow;
        }

        /// <summary>True while the clock is counting down.</summary>
        public bool IsRunning
        {
            get { return _running; }
        }

        /// <summary>Time left on the clock. Never negative.</summary>
        public TimeSpan Remaining
        {
            get
            {
                if (!_running)
                {
                    return _remainingWhenSet;
                }

                TimeSpan left = _remainingWhenSet - (_now() - _startedAt);
                return left > TimeSpan.Zero ? left : TimeSpan.Zero;
            }
        }

        /// <summary>True when no time is left.</summary>
        public bool IsExpired
        {
            get { return Remaining <= TimeSpan.Zero; }
        }

        /// <summary>
        /// Time left in tenths of a second, rounded up, which is what the on-screen clock shows: a 15 second
        /// clock reads 15.0 the moment it starts and reaches 0.0 exactly when time is up.
        /// </summary>
        public int RemainingTenths
        {
            get
            {
                double tenths = Remaining.TotalMilliseconds / 100.0;
                return (int)Math.Ceiling(tenths - 0.000001);
            }
        }

        /// <summary>The whole-seconds part of the display ("14" in 14.7).</summary>
        public int DisplaySeconds
        {
            get { return RemainingTenths / 10; }
        }

        /// <summary>The tenths part of the display ("7" in 14.7).</summary>
        public int DisplayTenths
        {
            get { return RemainingTenths % 10; }
        }

        /// <summary>Stops the clock and puts the given number of seconds on it.</summary>
        public void Set(int seconds)
        {
            if (seconds < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(seconds));
            }

            _running = false;
            _remainingWhenSet = TimeSpan.FromSeconds(seconds);
        }

        /// <summary>
        /// Stops the clock and puts back an exact reading taken earlier (see <see cref="GameEngine.Restore"/>).
        /// The clock stays stopped until it is started again.
        /// </summary>
        internal void Restore(TimeSpan remaining)
        {
            if (remaining < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(remaining));
            }

            _running = false;
            _remainingWhenSet = remaining;
        }

        /// <summary>Starts counting down from whatever is on the clock.</summary>
        public void Start()
        {
            if (_running)
            {
                return;
            }

            _startedAt = _now();
            _running = true;
        }

        /// <summary>Freezes the clock at its current reading.</summary>
        public void Stop()
        {
            if (!_running)
            {
                return;
            }

            _remainingWhenSet = Remaining;
            _running = false;
        }

        private static TimeSpan SystemNow()
        {
            return TimeSpan.FromSeconds(Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);
        }
    }
}
