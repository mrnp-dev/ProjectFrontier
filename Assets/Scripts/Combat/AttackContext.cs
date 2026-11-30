namespace ProjectFrontier.Combat
{
    public enum AttackMode
    {
        Attack = 0,
        PickUp = 1,
        UseTool = 2
    }

    /// <summary>
    /// Pure context rule for the multifunction Attack button (#93). No allocation, no engine types.
    /// Priority (first match wins):
    ///   1. An enemy is engaged (within <see cref="EngagedRange"/>)  -> Attack. A fight never stalls on a loot drop.
    ///   2. A pickup is within <see cref="PickupReach"/>             -> PickUp.
    ///   3. A held tool is usable                                    -> UseTool.
    ///   4. Otherwise                                                 -> Attack.
    /// </summary>
    public static class AttackContext
    {
        /// <summary>An enemy this close forces Attack (a bit larger than the melee reach so the swing is never denied).</summary>
        public const float EngagedRange = 2.4f;
        /// <summary>Reach for picking up by button (the loot magnet and auto-collect handle the rest).</summary>
        public const float PickupReach = 1.4f;
        /// <summary>Pass this when nothing of that kind is near.</summary>
        public const float None = float.MaxValue;

        public static AttackMode Resolve(float nearestEnemyDistance, float nearestPickupDistance, bool toolUsable)
        {
            if (nearestEnemyDistance <= EngagedRange) return AttackMode.Attack;
            if (nearestPickupDistance <= PickupReach) return AttackMode.PickUp;
            if (toolUsable) return AttackMode.UseTool;
            return AttackMode.Attack;
        }

        /// <summary>Cached label text (no per-call allocation).</summary>
        public static string Label(AttackMode mode)
        {
            switch (mode)
            {
                case AttackMode.PickUp: return "TAKE";
                case AttackMode.UseTool: return "USE";
                default: return "ATTACK";
            }
        }

        /// <summary>Whether a held button may repeat the action. Only Attack auto-repeats; pickups and tools need a fresh press.</summary>
        public static bool RepeatsWhileHeld(AttackMode mode) => mode == AttackMode.Attack;
    }
}
