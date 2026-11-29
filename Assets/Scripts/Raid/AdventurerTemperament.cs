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
        /// <summary>Percent on frightening events (ally down, heavy hit, a big enemy). 100 = normal.</summary>
        public int FearPercent { get; }
        /// <summary>Percent on glory events (enemy slain, wave cleared). 100 = normal.</summary>
        public int PridePercent { get; }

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

        /// <summary>Base damage dealt, relative to a normal adventurer. 100 = normal.</summary>
        public int DamagePercent { get; }

        public AdventurerTemperament(string npcId, string archetype, int startingMorale, int fearPercent,
            int pridePercent, int encourageEffect, int tauntEffect, int flatteryEffect, int panicBelow,
            int recklessAbove, bool ignoresOrdersUnlessFlattered, int damagePercent)
        {
            if (string.IsNullOrWhiteSpace(npcId)) throw new ArgumentException("npcId required", nameof(npcId));
            NpcId = npcId;
            Archetype = archetype ?? string.Empty;
            StartingMorale = RaidMoraleRules.ClampMorale(startingMorale);
            FearPercent = Math.Max(0, fearPercent);
            PridePercent = Math.Max(0, pridePercent);
            EncourageEffect = encourageEffect;
            TauntEffect = tauntEffect;
            FlatteryEffect = flatteryEffect;
            PanicBelow = RaidMoraleRules.ClampMorale(panicBelow);
            RecklessAbove = Math.Max(PanicBelow, recklessAbove);
            IgnoresOrdersUnlessFlattered = ignoresOrdersUnlessFlattered;
            DamagePercent = Math.Max(0, damagePercent);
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
            Tobin, "Coward", startingMorale: 40, fearPercent: 180, pridePercent: 80,
            encourageEffect: 18, tauntEffect: -12, flatteryEffect: 6,
            panicBelow: 30, recklessAbove: 101, ignoresOrdersUnlessFlattered: false, damagePercent: 100);

        /// <summary>
        /// Cassian, the Show-off: hits hard and loves an audience. Shrugs off fear, gets reckless when riding
        /// high, ignores orders unless flattered, and a taunt only goads him further.
        /// </summary>
        public static readonly AdventurerTemperament CassianShowOff = new AdventurerTemperament(
            Cassian, "Show-off", startingMorale: 75, fearPercent: 60, pridePercent: 160,
            encourageEffect: 4, tauntEffect: 8, flatteryEffect: 15,
            panicBelow: 15, recklessAbove: 80, ignoresOrdersUnlessFlattered: true, damagePercent: 120);

        /// <summary>
        /// Greta, the Steady Veteran: calm and dependable, hard to rattle and never reckless, but her old arm
        /// hits softer than the others. Words barely move her either way.
        /// </summary>
        public static readonly AdventurerTemperament GretaVeteran = new AdventurerTemperament(
            Greta, "Steady Veteran", startingMorale: 70, fearPercent: 50, pridePercent: 50,
            encourageEffect: 5, tauntEffect: 0, flatteryEffect: 0,
            panicBelow: 10, recklessAbove: 101, ignoresOrdersUnlessFlattered: false, damagePercent: 75);

        /// <summary>Captain Aldric: disciplined leader; dislikes flattery.</summary>
        public static readonly AdventurerTemperament AldricCaptain = new AdventurerTemperament(
            "aldric", "Captain", startingMorale: 80, fearPercent: 50, pridePercent: 70,
            encourageEffect: 5, tauntEffect: -2, flatteryEffect: -2,
            panicBelow: 10, recklessAbove: 101, ignoresOrdersUnlessFlattered: false, damagePercent: 110);

        /// <summary>Lyra: proud rival; a taunt makes her fight harder and she can overreach.</summary>
        public static readonly AdventurerTemperament LyraRival = new AdventurerTemperament(
            "lyra", "Rival", startingMorale: 70, fearPercent: 80, pridePercent: 130,
            encourageEffect: 6, tauntEffect: 5, flatteryEffect: 8,
            panicBelow: 20, recklessAbove: 90, ignoresOrdersUnlessFlattered: false, damagePercent: 115);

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
