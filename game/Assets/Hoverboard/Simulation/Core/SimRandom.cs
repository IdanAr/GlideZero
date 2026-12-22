namespace Hoverboard.Simulation
{
    /// <summary>Seeded xorshift32 generator. It is a value type, so a copy replays the same sequence.</summary>
    public struct SimRandom
    {
        // xorshift32 never leaves zero, so zero is replaced by this constant.
        const uint ZeroSeedReplacement = 0x9E3779B9u;

        uint _state;

        public SimRandom(uint seed)
        {
            _state = seed == 0 ? ZeroSeedReplacement : seed;
        }

        // default(SimRandom) skips the constructor, so zero is replaced here too.
        public uint State => _state == 0 ? ZeroSeedReplacement : _state;

        public uint NextUInt()
        {
            var x = State;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary>A value in [0, 1). The top 24 bits fit a float exactly, so it never rounds up to 1.</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        public float Range(float min, float max) => min + (max - min) * NextFloat();

        /// <summary>An integer in [minInclusive, maxExclusive). The slight modulo bias is acceptable here.</summary>
        public int Range(int minInclusive, int maxExclusive)
        {
            var span = (uint)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextUInt() % span);
        }
    }
}
