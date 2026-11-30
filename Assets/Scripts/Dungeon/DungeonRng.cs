namespace ProjectFrontier.Dungeon
{
    /// <summary>
    /// Small deterministic RNG (splitmix-seeded xorshift32) for dungeon generation (#21). Same seed, same floor on every
    /// platform and Unity version; <c>System.Random</c> and <c>UnityEngine.Random</c> give no such guarantee (and the
    /// latter is global state).
    /// </summary>
    public sealed class DungeonRng
    {
        private uint _state;

        public DungeonRng(int seed)
        {
            unchecked
            {
                ulong z = (uint)seed + 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                _state = (uint)z ^ (uint)(z >> 32);
                if (_state == 0) _state = 0x6D2B79F5u;
            }
        }

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary>Integer in [minInclusive, maxExclusive); returns minInclusive for an empty range.</summary>
        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return minInclusive + (int)(NextUInt() % (uint)(maxExclusive - minInclusive));
        }

        /// <summary>True with the given probability in percent (0..100).</summary>
        public bool Chance(int percent) => Range(0, 100) < percent;
    }

    /// <summary>Stable per-day floor seeds: the same day gives the same three floors (no save needed), a new day new ones.</summary>
    public static class DungeonSeeds
    {
        public const int DefaultSalt = 0x5EED21;

        public static int ForFloor(int day, int floorNumber, int salt = DefaultSalt)
        {
            unchecked
            {
                uint h = 2166136261u;
                h = (h ^ (uint)day) * 16777619u;
                h = (h ^ (uint)floorNumber) * 16777619u;
                h = (h ^ (uint)salt) * 16777619u;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                return (int)h;
            }
        }
    }
}
