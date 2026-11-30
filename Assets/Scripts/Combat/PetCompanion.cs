using ProjectFrontier.Farm;
using UnityEngine;

namespace ProjectFrontier.Combat
{
    /// <summary>What the pet does on the overworld (village and homestead) when not fighting.</summary>
    public enum PetOverworldAction
    {
        /// <summary>Close enough: sit and wait.</summary>
        Idle = 0,
        /// <summary>Walk back towards the player along a nav path.</summary>
        Follow = 1,
        /// <summary>Head for a dig spot it sniffed out.</summary>
        GoToDig = 2,
        /// <summary>At the spot: dig it up.</summary>
        Dig = 3,
        /// <summary>Lost far behind (or the path failed): pop back beside the player.</summary>
        Warp = 4
    }

    /// <summary>
    /// Pet companion decisions (#23). In a fight the pet uses the #22 ally AI (<see cref="AllyBrain"/>) with a stance
    /// from its role; on the overworld it follows the player and digs up nearby forage spots. Pure, no allocations.
    /// </summary>
    public static class PetCompanion
    {
        public const string AllyId = "pet";
        public const float FollowDistance = 1.4f;
        /// <summary>Re-path when the player has moved this far from the last path goal.</summary>
        public const float RepathDistance = 1.5f;
        public const float RepathCooldown = 0.6f;
        public const float WarpDistance = 14f;
        /// <summary>Won't wander off to dig when the player is further than this.</summary>
        public const float DigLeash = 7f;
        public const float DigReach = 0.45f;
        public const float DigSeconds = 1.1f;
        public const float AttackRange = 1.1f;

        /// <summary>Guardians fight; foragers stay close and only nip at what comes near. Hurt pets hang back.</summary>
        public static AllyStance Stance(PetRole role, float hpFraction)
        {
            if (role == PetRole.Guardian) return hpFraction < DefaultAllyStance.HoldBelowHp ? AllyStance.Hold : AllyStance.Fight;
            return hpFraction < DefaultAllyStance.HoldBelowHp ? AllyStance.Panic : AllyStance.Hold;
        }

        public static float AttackCooldown(PetRole role) => role == PetRole.Guardian ? 0.7f : 1.0f;

        /// <summary>Overworld choice. <paramref name="digKnown"/> is a dig spot found by the spatial hash query.</summary>
        public static PetOverworldAction ChooseOverworld(float distanceToPlayer, bool digKnown, float distanceToDig, bool findsLeft)
        {
            if (distanceToPlayer > WarpDistance) return PetOverworldAction.Warp;
            if (digKnown && findsLeft && distanceToPlayer <= DigLeash)
                return distanceToDig <= DigReach ? PetOverworldAction.Dig : PetOverworldAction.GoToDig;
            return distanceToPlayer > FollowDistance ? PetOverworldAction.Follow : PetOverworldAction.Idle;
        }

        /// <summary>True when the current path is stale: the goal moved enough and the cooldown passed (keeps nav requests rare).</summary>
        public static bool NeedsRepath(Vector2 lastGoal, Vector2 newGoal, bool hasPath, float sinceLastRequest) =>
            sinceLastRequest >= RepathCooldown && (!hasPath || (newGoal - lastGoal).sqrMagnitude > RepathDistance * RepathDistance);
    }
}
