using System;
using System.Collections.Generic;

namespace ProjectFrontier.Raid
{
    /// <summary>
    /// How one adventurer's morale reacts during the town raid (#24). Pure data: the raid's rules live in
    /// <see cref="RaidMoraleRules"/>, so a new personality is a new row here, not new code (#36).
    /// Morale runs 0-100.
    /// </summary>
    public sealed class AdventurerTemperament
    {
        public string NpcId { get; }
        /// <summary>Short label for logs and design docs ("Coward", "Show-off", "Steady Veteran").</summary>
        public string Archetype { get; }

        /// <summary>Morale at the start of the raid, before the relationship bonus.</summary>
        public int StartingMorale { get; }
        /// <summary>Multiplier on frightening events (ally down, heavy hit, a big enemy). 1 = normal.</summary>
        public float FearMultiplier { get; }
        /// <summary>Multiplier on glory events (enemy slain, wave cleared). 1 = normal.</summary>
        public float PrideMultiplier { get; }

        /// <summary>Morale change when the player encourages them.</summary>
        public int EncourageEffect { get; }
        /// <summary>Morale change when the player taunts them. Negative hurts; positive goads them on.</summary>
        public int TauntEffect { get; }
        /// <summary>Morale change when the player flatters them.</summary>
        public int FlatteryEffect { get; }

        /// <summary>Below this morale they panic: they flee or freeze and ignore orders.</summary>
        public int PanicBelow { get; }
        /// <summary>Above this morale they get reckless and overextend. Above 100 means never.</summary>
        public int RecklessAbove { get; }
        /// <summary>The Show-off: orders are ignored unless the player flattered them recently.</summary>
        public bool IgnoresOrdersUnlessFlattered { get; }

        /// <summary>Base damage dealt, relative to a normal adventurer.</summary>
        public float DamageMultiplier { get; }

        public AdventurerTemperament(string npcId, string archetype, int startingMorale, float fearMultiplier,
            float prideMultiplier, int encourageEffect, int tauntEffect, int flatteryEffect, int panicBelow,
            int recklessAbove, bool ignoresOrdersUnlessFlattered, float damageMultiplier)
        {
            if (string.IsNullOrWhiteSpace(npcId)) throw new ArgumentException("npcId required", nameof(npcId));
            NpcId = npcId;
            Archetype = archetype ?? string.Empty;
            StartingMorale = RaidMoraleRules.ClampMorale(startingMorale);
            FearMultiplier = Math.Max(0f, fearMultiplier);
            PrideMultiplier = Math.Max(0f, prideMultiplier);
            EncourageEffect = encourageEffect;
            TauntEffect = tauntEffect;
            FlatteryEffect = flatteryEffect;
            PanicBelow = RaidMoraleRules.ClampMorale(panicBelow);
            RecklessAbove = Math.Max(PanicBelow, recklessAbove);
            IgnoresOrdersUnlessFlattered = ignoresOrdersUnlessFlattered;
            DamageMultiplier = Math.Max(0f, damageMultiplier);
        }

        public bool CanPanic => PanicBelow > 0;
        public bool CanTurnReckless => RecklessAbove < RaidMoraleRules.MaxMorale;
    }

    /// <summary>
    /// The raid-ready adventurers of Oakhaven: the three new ones from #36 plus Aldric and Lyra.
    /// Bram, Mira and Pip support the defense (gear, food, potions) and don't fight, so they have no row.
    /// </summary>
    public static class AdventurerRoster
    {
        public const string Tobin = "tobin";
        public const string Cassian = "cassian";
        public const string Greta = "greta";

        /// <summary>
        /// Tobin, the Coward: a good shot who scares easily. Starts shaky, every fright hits twice as hard, and
        /// he panics early; encouragement brings him back fast. Taunting him breaks him.
        /// </summary>
        public static readonly AdventurerTemperament TobinCoward = new AdventurerTemperament(
            Tobin, "Coward", startingMorale: 40, fearMultiplier: 1.8f, prideMultiplier: 0.8f,
            encourageEffect: 18, tauntEffect: -12, flatteryEffect: 6,
            panicBelow: 30, recklessAbove: 101, ignoresOrdersUnlessFlattered: false, damageMultiplier: 1.0f);

        /// <summary>
        /// Cassian, the Show-off: hits hard and loves an audience. Shrugs off fear, gets reckless when riding
        /// high, ignores orders unless flattered, and a taunt only goads him further.
        /// </summary>
        public static readonly AdventurerTemperament CassianShowOff = new AdventurerTemperament(
            Cassian, "Show-off", startingMorale: 75, fearMultiplier: 0.6f, prideMultiplier: 1.6f,
            encourageEffect: 4, tauntEffect: 8, flatteryEffect: 15,
            panicBelow: 15, recklessAbove: 80, ignoresOrdersUnlessFlattered: true, damageMultiplier: 1.2f);

        /// <summary>
        /// Greta, the Steady Veteran: calm and dependable, hard to rattle and never reckless, but her old arm
        /// hits softer than the others. Words barely move her either way.
        /// </summary>
        public static readonly AdventurerTemperament GretaVeteran = new AdventurerTemperament(
            Greta, "Steady Veteran", startingMorale: 70, fearMultiplier: 0.5f, prideMultiplier: 0.5f,
            encourageEffect: 5, tauntEffect: 0, flatteryEffect: 0,
            panicBelow: 10, recklessAbove: 101, ignoresOrdersUnlessFlattered: false, damageMultiplier: 0.75f);

        /// <summary>Captain Aldric: disciplined leader; dislikes flattery.</summary>
        public static readonly AdventurerTemperament AldricCaptain = new AdventurerTemperament(
            "aldric", "Captain", startingMorale: 80, fearMultiplier: 0.5f, prideMultiplier: 0.7f,
            encourageEffect: 5, tauntEffect: -2, flatteryEffect: -2,
            panicBelow: 10, recklessAbove: 101, ignoresOrdersUnlessFlattered: false, damageMultiplier: 1.1f);

        /// <summary>Lyra: proud rival; a taunt makes her fight harder and she can overreach.</summary>
        public static readonly AdventurerTemperament LyraRival = new AdventurerTemperament(
            "lyra", "Rival", startingMorale: 70, fearMultiplier: 0.8f, prideMultiplier: 1.3f,
            encourageEffect: 6, tauntEffect: 5, flatteryEffect: 8,
            panicBelow: 20, recklessAbove: 90, ignoresOrdersUnlessFlattered: false, damageMultiplier: 1.15f);

        private static readonly AdventurerTemperament[] AllRows =
            { AldricCaptain, LyraRival, TobinCoward, CassianShowOff, GretaVeteran };

        /// <summary>Every adventurer who fights in the raid, in a stable order.</summary>
        public static IReadOnlyList<AdventurerTemperament> All => AllRows;

        /// <summary>The adventurers added in #36.</summary>
        public static readonly string[] NewAdventurerIds = { Tobin, Cassian, Greta };

        /// <summary>Null for villagers who don't fight (and for unknown ids).</summary>
        public static AdventurerTemperament Find(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return null;
            for (int i = 0; i < AllRows.Length; i++)
                if (string.Equals(AllRows[i].NpcId, npcId, StringComparison.OrdinalIgnoreCase)) return AllRows[i];
            return null;
        }
    }
}
