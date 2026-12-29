using System;

namespace Kingdoms.Core
{
    /// <summary>SplitMix64. The state is one number, so it can be saved and restored exactly.</summary>
    public sealed class DeterministicRandom
    {
        public DeterministicRandom(ulong seed)
        {
            State = seed;
        }

        public ulong State { get; set; }

        public ulong NextUInt64()
        {
            unchecked
            {
                State += 0x9E3779B97F4A7C15UL;
                ulong z = State;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>Integer from min (included) to max (excluded).</summary>
        public int Range(int min, int max)
        {
            if (max <= min) throw new ArgumentOutOfRangeException(nameof(max));
            return min + (int)(NextUInt64() % (ulong)(max - min));
        }
    }
}
