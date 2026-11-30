using System;
using ProjectFrontier.Social;

namespace ProjectFrontier.Combat
{
    /// <summary>
    /// How an ally is behaving right now. #22 uses a simple default (fight, hang back when hurt); the town raid (#24)
    /// drives it from personality + morale through <see cref="IAllyStanceSource"/>, without touching the combat AI.
    /// </summary>
    public enum AllyStance
    {
        /// <summary>Engages enemies near the player.</summary>
        Fight = 0,
        /// <summary>Stays by the player; only hits what comes close.</summary>
        Hold = 1,
        /// <summary>Charges anything in sight, far from the player (show-off).</summary>
        Overextend = 2,
        /// <summary>Hesitates: sticks to the player, doesn't attack.</summary>
        Panic = 3,
        /// <summary>Runs away from enemies.</summary>
        Flee = 4
    }

    public enum AllyAction
    {
        Idle = 0,
        Follow = 1,
        Engage = 2,
        Attack = 3,
        Retreat = 4
    }

    public struct AllySenses
    {
        public float DistanceToPlayer;
        public bool EnemyKnown;
        public float DistanceToEnemy;
        /// <summary>How close that enemy is to the player (Hold only guards the player).</summary>
        public float EnemyDistanceToPlayer;
        public bool AttackReady;

        public AllySenses(float distanceToPlayer, bool enemyKnown, float distanceToEnemy, float enemyDistanceToPlayer, bool attackReady)
        {
            DistanceToPlayer = distanceToPlayer;
            EnemyKnown = enemyKnown;
            DistanceToEnemy = distanceToEnemy;
            EnemyDistanceToPlayer = enemyDistanceToPlayer;
            AttackReady = attackReady;
        }
    }

    /// <summary>The behaviour-state hook for allies (#22 note for #24/#37). Implementations must not allocate per call.</summary>
    public interface IAllyStanceSource
    {
        AllyStance GetStance(string allyId, float hpFraction);
    }

    /// <summary>#22 default: fight; below 30% HP, hold by the player.</summary>
    public sealed class DefaultAllyStance : IAllyStanceSource
    {
        public const float HoldBelowHp = 0.3f;
        public AllyStance GetStance(string allyId, float hpFraction) => hpFraction < HoldBelowHp ? AllyStance.Hold : AllyStance.Fight;
    }

    /// <summary>
    /// Ally combat AI (#22; reused by #24 for the raid adventurers). Decides from the stance and what the ally sees; no
    /// relationship checks in here: relationships only decide whether Lyra comes along (<see cref="AllyEligibility"/>).
    /// </summary>
    public static class AllyBrain
    {
        public const float FollowDistance = 1.8f;
        public const float CatchUpDistance = 6.5f;
        public const float AttackRange = 1.3f;
        public const float HoldGuardRadius = 3f;

        public static float EngageRange(AllyStance stance) => stance switch
        {
            AllyStance.Fight => 5.5f,
            AllyStance.Hold => HoldGuardRadius,
            AllyStance.Overextend => 9f,
            _ => 0f
        };

        public static AllyAction Choose(AllyStance stance, in AllySenses s)
        {
            if (stance == AllyStance.Flee)
                return s.EnemyKnown && s.DistanceToEnemy < 5f ? AllyAction.Retreat : Follow(s);

            // Never get lost: too far from the player always means catching up first (except a show-off).
            if (s.DistanceToPlayer > CatchUpDistance && stance != AllyStance.Overextend) return AllyAction.Follow;

            if (stance != AllyStance.Panic && s.EnemyKnown)
            {
                bool inScope = stance == AllyStance.Hold
                    ? s.EnemyDistanceToPlayer <= HoldGuardRadius
                    : s.DistanceToEnemy <= EngageRange(stance);
                if (inScope)
                    return s.DistanceToEnemy <= AttackRange && s.AttackReady ? AllyAction.Attack : AllyAction.Engage;
            }
            return Follow(s);
        }

        private static AllyAction Follow(in AllySenses s) => s.DistanceToPlayer > FollowDistance ? AllyAction.Follow : AllyAction.Idle;
    }

    /// <summary>Lyra joins dungeon runs only as a Friend or Lover (GDD: "strongest dungeon ally"). Optional for the player.</summary>
    public static class AllyEligibility
    {
        public const string LyraId = "lyra";

        public static bool CanJoin(RelationshipState lyraStanding) =>
            lyraStanding == RelationshipState.Friend || lyraStanding == RelationshipState.Lover;
    }

    /// <summary>Lyra's numbers in a fight. If she's knocked out she just heads back to town (no penalty, she's fine).</summary>
    public static class AllyStats
    {
        public const int LyraMaxHp = 80;
        public const int LyraDamage = 9;
        public const float LyraMoveSpeed = 3.8f;
        public const float LyraAttackCooldown = 0.8f;
    }
}
