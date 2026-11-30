using System;
using ProjectFrontier.Social;

namespace ProjectFrontier.Raid
{
    /// <summary>Things that move an adventurer's morale during the raid. #24 reports these; #36 defines the reactions.</summary>
    public enum RaidMoraleEvent
    {
        /// <summary>An ally near them went down.</summary>
        AllyDown,
        /// <summary>They took a heavy hit.</summary>
        HeavyHit,
        /// <summary>A big enemy (brute, captain) showed up.</summary>
        BigEnemyAppears,
        /// <summary>They slew an enemy.</summary>
        EnemySlain,
        /// <summary>A raid wave was beaten back.</summary>
        WaveCleared,
        /// <summary>The player encouraged them.</summary>
        Encouraged,
        /// <summary>The player taunted or insulted them.</summary>
        Taunted,
        /// <summary>The player flattered them.</summary>
        Flattered
    }

    /// <summary>What morale makes an adventurer do.</summary>
    public enum RaidStance
    {
        /// <summary>Morale below the panic line: flees or freezes, ignores orders, hits weakly.</summary>
        Panicking,
        /// <summary>Normal fighting.</summary>
        Steady,
        /// <summary>Morale above the reckless line: overextends, hits harder, takes more damage.</summary>
        Reckless
    }

    /// <summary>
    /// Deterministic raid morale rules (#36, consumed by the raid in #24). All numbers are C#-side; the LLM never
    /// sets morale. Personality comes only from <see cref="AdventurerTemperament"/> data.
    /// </summary>
    public static class RaidMoraleRules
    {
        public const int MinMorale = 0;
        public const int MaxMorale = 100;

        /// <summary>Base morale swing of each event before the temperament's fear/pride multiplier.</summary>
        public const int AllyDownBase = -12;
        public const int HeavyHitBase = -8;
        public const int BigEnemyBase = -10;
        public const int EnemySlainBase = 6;
        public const int WaveClearedBase = 8;

        /// <summary>The relationship bonus to starting morale is small by design (#36: "small raid bonus only").</summary>
        public const int MaxRelationshipBonus = 5;

        public const int PanickingDamagePercent = 50;
        public const int RecklessDamagePercent = 130;
        public const int RecklessDamageTakenPercent = 125;

        public static int ClampMorale(int morale) => Math.Clamp(morale, MinMorale, MaxMorale);

        /// <summary>
        /// Starting morale: the temperament's base plus a small bonus from the player's standing with them
        /// (trust and respect, so gossip that moved those axes counts too). Range of the bonus: ±5.
        /// </summary>
        public static int StartingMorale(AdventurerTemperament t, Relationship standing)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            return ClampMorale(t.StartingMorale + RelationshipBonus(standing));
        }

        /// <summary>
        /// ±5 morale from standing: (trust + respect) / 40, rounded toward zero, plus 1 for a Friend or Lover and
        /// minus 1 for an Enemy, capped at ±<see cref="MaxRelationshipBonus"/>.
        /// </summary>
        public static int RelationshipBonus(Relationship standing)
        {
            if (standing == null) return 0;
            int bonus = (standing.Trust + standing.Respect) / 40;
            switch (standing.State)
            {
                case RelationshipState.Friend:
                case RelationshipState.Lover:
                    bonus += 1;
                    break;
                case RelationshipState.Enemy:
                    bonus -= 1;
                    break;
            }
            return Math.Clamp(bonus, -MaxRelationshipBonus, MaxRelationshipBonus);
        }

        /// <summary>The morale change one event causes for this temperament (before clamping).</summary>
        public static int Delta(AdventurerTemperament t, RaidMoraleEvent e)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            switch (e)
            {
                case RaidMoraleEvent.AllyDown: return Scale(AllyDownBase, t.FearPercent);
                case RaidMoraleEvent.HeavyHit: return Scale(HeavyHitBase, t.FearPercent);
                case RaidMoraleEvent.BigEnemyAppears: return Scale(BigEnemyBase, t.FearPercent);
                case RaidMoraleEvent.EnemySlain: return Scale(EnemySlainBase, t.PridePercent);
                case RaidMoraleEvent.WaveCleared: return Scale(WaveClearedBase, t.PridePercent);
                case RaidMoraleEvent.Encouraged: return t.EncourageEffect;
                case RaidMoraleEvent.Taunted: return t.TauntEffect;
                case RaidMoraleEvent.Flattered: return t.FlatteryEffect;
                default: return 0;
            }
        }

        /// <summary>New morale after an event, clamped to 0-100.</summary>
        public static int Apply(AdventurerTemperament t, int morale, RaidMoraleEvent e) =>
            ClampMorale(morale + Delta(t, e));

        public static RaidStance Stance(AdventurerTemperament t, int morale)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            if (morale < t.PanicBelow) return RaidStance.Panicking;
            if (morale > t.RecklessAbove) return RaidStance.Reckless;
            return RaidStance.Steady;
        }

        /// <summary>
        /// Whether they follow the player's order right now. Panicking adventurers never do; the Show-off only does
        /// after recent flattery (the raid decides how long "recent" lasts).
        /// </summary>
        public static bool FollowsOrders(AdventurerTemperament t, int morale, bool flatteredRecently)
        {
            if (Stance(t, morale) == RaidStance.Panicking) return false;
            return !t.IgnoresOrdersUnlessFlattered || flatteredRecently;
        }

        /// <summary>Damage dealt multiplier: temperament base times the stance factor.</summary>
        public static float DamageDealtMultiplier(AdventurerTemperament t, int morale)
        {
            int stancePercent = Stance(t, morale) switch
            {
                RaidStance.Panicking => PanickingDamagePercent,
                RaidStance.Reckless => RecklessDamagePercent,
                _ => 100
            };
            return t.DamagePercent * stancePercent / 10000f;
        }

        /// <summary>Reckless adventurers overextend and take more damage.</summary>
        public static float DamageTakenMultiplier(AdventurerTemperament t, int morale) =>
            (Stance(t, morale) == RaidStance.Reckless ? RecklessDamageTakenPercent : 100) / 100f;

        private static int Scale(int baseValue, int percent)
        {
            long v = (long)baseValue * percent;
            return (int)((v >= 0 ? v + 50 : v - 50) / 100);
        }
    }
}
