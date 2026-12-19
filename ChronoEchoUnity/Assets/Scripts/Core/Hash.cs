#nullable enable
using System;
using System.Globalization;

namespace ChronoEcho.Core
{
    /// <summary>
    /// Deterministic 32-bit FNV-1a state hashing with float quantization and -0 / non-finite handling.
    /// Bit-equivalent to TypeScript src/core/hash.ts.
    /// </summary>
    public sealed class Fnv1aHasher
    {
        public const uint OffsetBasis = 0x811c9dc5u;
        public const uint Prime = 0x01000193u;
        public const int NonFiniteSentinel = 0x7f800001;

        private uint _state;

        public Fnv1aHasher(uint seed = OffsetBasis)
        {
            _state = seed;
        }

        /// <summary>
        /// Quantizes a floating-point number to 1/1000th units, matching JS Math.round
        /// (half towards +Infinity), -0.0 normalization, and non-finite sentinel handling.
        /// </summary>
        public static int QuantizeFloat(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v))
            {
                return NonFiniteSentinel;
            }

            double normalized = v == 0.0 ? 0.0 : v;
            double rounded = Math.Floor(normalized * 1000.0 + 0.5);
            if (rounded == 0.0)
            {
                return 0;
            }

            if (rounded >= int.MinValue && rounded <= int.MaxValue)
            {
                return (int)rounded;
            }

            // Match JavaScript ToInt32 wrapping for very large finite values.
            double wrapped = Math.Floor(rounded) % 4294967296.0;
            if (wrapped < 0.0)
            {
                wrapped += 4294967296.0;
            }
            return unchecked((int)(uint)wrapped);
        }

        public static uint HashInt(uint hash, int value)
        {
            unchecked
            {
                uint v = (uint)value;
                uint h = hash;
                h = (h ^ (v & 0xFFu)) * Prime;
                h = (h ^ ((v >> 8) & 0xFFu)) * Prime;
                h = (h ^ ((v >> 16) & 0xFFu)) * Prime;
                h = (h ^ ((v >> 24) & 0xFFu)) * Prime;
                return h;
            }
        }

        public static uint HashUInt(uint hash, uint value)
        {
            return HashInt(hash, unchecked((int)value));
        }

        public static uint HashFloat(uint hash, double value)
        {
            return HashInt(hash, QuantizeFloat(value));
        }

        public static uint HashBool(uint hash, bool value)
        {
            return HashInt(hash, value ? 1 : 0);
        }

        public static uint HashString(uint hash, string? value)
        {
            string s = value ?? string.Empty;
            uint h = HashInt(hash, s.Length);
            unchecked
            {
                for (int i = 0; i < s.Length; i++)
                {
                    uint code = s[i];
                    h = (h ^ (code & 0xFFu)) * Prime;
                    h = (h ^ ((code >> 8) & 0xFFu)) * Prime;
                }
            }
            return h;
        }

        public static string ToHexHash(uint hash)
        {
            return hash.ToString("x8", CultureInfo.InvariantCulture);
        }

        public Fnv1aHasher Reset(uint seed = OffsetBasis)
        {
            _state = seed;
            return this;
        }

        public Fnv1aHasher Int(int v)
        {
            _state = HashInt(_state, v);
            return this;
        }

        public Fnv1aHasher UInt(uint v)
        {
            _state = HashUInt(_state, v);
            return this;
        }

        public Fnv1aHasher Float(double v)
        {
            _state = HashFloat(_state, v);
            return this;
        }

        public Fnv1aHasher Bool(bool v)
        {
            _state = HashBool(_state, v);
            return this;
        }

        public Fnv1aHasher String(string? s)
        {
            _state = HashString(_state, s);
            return this;
        }

        public uint Digest()
        {
            return _state;
        }

        public string ToHex()
        {
            return ToHexHash(_state);
        }
    }
}
