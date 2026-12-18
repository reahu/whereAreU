namespace WhereAreU.Gameplay.Backdrop
{
    /// <summary>
    /// Deterministic xorshift32 pseudo-random number generator owned by a simulation instance.
    /// Zero allocations and no global static state.
    /// </summary>
    public struct BattleRandom
    {
        private const uint DefaultSeed = 0x9E3779B9u;
        private const float InvTwoTo24 = 1f / 16777216f;

        private uint _state;

        /// <summary>
        /// Creates a new PRNG seeded with <paramref name="seed"/> (0 is mapped to a fixed non-zero constant).
        /// </summary>
        public BattleRandom(uint seed)
        {
            _state = seed == 0u ? DefaultSeed : seed;
        }

        /// <summary>
        /// Creates a new PRNG from a signed integer seed.
        /// </summary>
        public BattleRandom(int seed)
            : this(unchecked((uint)seed))
        {
        }

        /// <summary>
        /// Advances the generator and returns the next non-zero 32-bit unsigned value.
        /// </summary>
        public uint NextUInt()
        {
            var x = _state;
            if (x == 0u)
            {
                x = DefaultSeed;
            }

            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary>
        /// Returns a uniformly distributed float in the half-open interval <c>[0, 1)</c>.
        /// </summary>
        public float NextFloat()
        {
            return (NextUInt() >> 8) * InvTwoTo24;
        }

        /// <summary>
        /// Returns a uniformly distributed float in <c>[min, max)</c>.
        /// </summary>
        public float Range(float min, float max)
        {
            return min + NextFloat() * (max - min);
        }

        /// <summary>
        /// Returns a uniformly distributed integer in <c>[minInclusive, maxExclusive)</c>.
        /// </summary>
        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                return minInclusive;
            }

            var span = (uint)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextUInt() % span);
        }
    }
}
