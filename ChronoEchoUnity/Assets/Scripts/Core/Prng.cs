#nullable enable
using System;

namespace ChronoEcho.Core
{
    /// <summary>
    /// Deterministic 32-bit PRNG (Mulberry32). Bit-equivalent to TypeScript src/core/prng.ts.
    /// Never uses System.Random or system time.
    /// </summary>
    public sealed class Mulberry32
    {
        private uint _state;

        public Mulberry32(uint seed)
        {
            _state = seed;
        }

        /// <summary>
        /// Returns a deterministic pseudo-random double in [0, 1).
        /// </summary>
        public double Next()
        {
            unchecked
            {
                _state += 0x6D2B79F5u;
                uint t = _state;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + ((t ^ (t >> 7)) * (t | 61u));
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }

        /// <summary>
        /// Returns a deterministic pseudo-random float in [0, 1).
        /// </summary>
        public float NextFloat()
        {
            return (float)Next();
        }

        /// <summary>
        /// Returns a deterministic float in [min, max).
        /// </summary>
        public float Range(float min, float max)
        {
            return (float)(min + (max - min) * Next());
        }

        /// <summary>
        /// Returns a deterministic integer in [min, maxInclusive].
        /// </summary>
        public int RangeInt(int min, int maxInclusive)
        {
            int lo = min < maxInclusive ? min : maxInclusive;
            int hi = min < maxInclusive ? maxInclusive : min;
            if (hi <= lo)
            {
                return lo;
            }
            long span = (long)hi - lo + 1L;
            return lo + (int)Math.Floor(Next() * span);
        }

        public uint GetState()
        {
            return _state;
        }

        public void SetState(uint s)
        {
            _state = s;
        }

        public void Reset(uint seed)
        {
            _state = seed;
        }
    }
}
