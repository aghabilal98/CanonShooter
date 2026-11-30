using System;

namespace CannonCity
{
    /// <summary>
    /// The match's seeded random number generator (GDD rule: every random number in a match comes from it, never from
    /// UnityEngine.Random or System.Random, so a match can be replayed from its seed and the authority's choices do not
    /// depend on what else ran that frame). xorshift128+, seeded through splitmix64; a value type, so copying it forks
    /// the sequence. Not for cryptography.
    /// </summary>
    [Serializable]
    public struct MatchRandom
    {
        private ulong _s0, _s1;

        public MatchRandom(ulong seed)
        {
            _s0 = SplitMix(ref seed);
            _s1 = SplitMix(ref seed);
            if ((_s0 | _s1) == 0) _s1 = 1;
        }

        private static ulong SplitMix(ref ulong x)
        {
            ulong z = x += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public ulong NextULong()
        {
            ulong a = _s0, b = _s1;
            _s0 = b;
            a ^= a << 23;
            _s1 = a ^ b ^ (a >> 17) ^ (b >> 26);
            return _s1 + b;
        }

        /// <summary>A float in [0, 1).</summary>
        public float Value => (NextULong() >> 40) * (1f / (1UL << 24));

        /// <summary>An int in [min, max) (max exclusive, like UnityEngine.Random.Range for ints).</summary>
        public int Range(int min, int max)
        {
            if (max <= min) return min;
            return min + (int)(NextULong() % (ulong)(max - min));
        }

        /// <summary>A float in [min, max).</summary>
        public float Range(float min, float max) => min + (max - min) * Value;

        /// <summary>True with the given chance (0..1).</summary>
        public bool Chance(float probability) => Value < probability;
    }
}
