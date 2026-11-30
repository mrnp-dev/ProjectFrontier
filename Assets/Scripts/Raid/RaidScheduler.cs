using System;

namespace ProjectFrontier.Raid
{
    /// <summary>Data-driven raid timing (#24). The full game flips <see cref="RandomMode"/>; the slice keeps one guaranteed raid.</summary>
    public sealed class RaidScheduleConfig
    {
        public int FirstDay = 2;                 // never on the very first day: the player needs a moment to settle in
        public int LastDay = 5;
        public int WarningChancePercent = 50;    // chance the raid is announced the evening before
        public bool RandomMode;                  // full game: independent daily rolls instead of one guaranteed raid
        public int RandomDailyChancePercent = 15;
    }

    /// <summary>One planned raid. <see cref="Day"/> is the in-game day it hits; <see cref="Warned"/> means a horn/scout the evening before.</summary>
    public readonly struct RaidPlan
    {
        public readonly int Day;
        public readonly bool Warned;
        public RaidPlan(int day, bool warned) { Day = day; Warned = warned; }
        public int WarningDay => Warned ? Day - 1 : -1;
    }

    /// <summary>Pure, seeded scheduling so tests are reproducible. No UnityEngine.Random.</summary>
    public static class RaidScheduler
    {
        /// <summary>The guaranteed raid for the slice: a seeded day in [FirstDay, LastDay] with an optional warning.</summary>
        public static RaidPlan Plan(int seed, RaidScheduleConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            int first = Math.Max(1, cfg.FirstDay);
            int last = Math.Max(first, cfg.LastDay);
            int day = first + (int)(Hash(seed, 1) % (uint)(last - first + 1));
            bool warned = day > 1 && (int)(Hash(seed, 2) % 100u) < Math.Clamp(cfg.WarningChancePercent, 0, 100);
            return new RaidPlan(day, warned);
        }

        /// <summary>Random mode: does a raid hit on <paramref name="day"/>? Deterministic per (seed, day).</summary>
        public static bool RandomRaidToday(int seed, int day, RaidScheduleConfig cfg) =>
            (int)(Hash(seed, 100 + day) % 100u) < Math.Clamp(cfg.RandomDailyChancePercent, 0, 100);

        public static bool IsRaidDay(in RaidPlan plan, int day) => day == plan.Day;
        public static bool IsWarningDay(in RaidPlan plan, int day) => plan.Warned && day == plan.Day - 1;

        // SplitMix-style integer hash.
        private static uint Hash(int seed, int salt)
        {
            unchecked
            {
                uint x = (uint)seed * 0x9E3779B9u + (uint)salt * 0x85EBCA6Bu;
                x ^= x >> 16; x *= 0x7FEB352Du;
                x ^= x >> 15; x *= 0x846CA68Bu;
                x ^= x >> 16;
                return x;
            }
        }
    }
}
