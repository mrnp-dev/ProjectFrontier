using System;

namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Pure repair rules for gear (#227): missing durability, repair cost, repairability and warning level.
    /// Data-driven and allocation-free; no engine dependency and no per-frame work.
    /// </summary>
    public static class RepairRules
    {
        /// <summary>Durability missing from the definition max, clamped so negative values count as zero. Null inputs return 0.</summary>
        public static int Missing(GearInstance instance, GearDef def)
        {
            if (instance == null || def == null) return 0;

            int max = def.DurabilityMax;
            if (max < 0) max = 0;

            int cur = instance.Durability;
            if (cur < 0) cur = 0;
            else if (cur > max) cur = max;

            return max - cur;
        }

        /// <summary>Cost to fully repair the instance, rounded up. Null inputs and full items cost 0.</summary>
        public static int RepairCost(GearInstance instance, GearDef def)
        {
            int missing = Missing(instance, def);
            if (missing <= 0) return 0;

            float cost = RepairCostTable.CostPerPoint(instance.Tier);
            return (int)System.Math.Ceiling((double)missing * cost);
        }

        /// <summary>
        /// True when the item can be repaired. A permanently broken weapon or armor (durability 0)
        /// cannot be repaired; a tool at 0 can.
        /// </summary>
        public static bool CanRepair(GearInstance instance, GearDef def)
        {
            if (instance == null || def == null) return false;
            if (GearRules.BreaksPermanently(def.Kind) && instance.Durability <= 0) return false;
            return Missing(instance, def) > 0;
        }

        /// <summary>Restores the instance to the definition max. Returns false when it cannot be repaired.</summary>
        public static bool Repair(GearInstance instance, GearDef def)
        {
            if (!CanRepair(instance, def)) return false;

            int max = def.DurabilityMax;
            if (max < 0) max = 0;

            instance.Durability = max;
            return true;
        }

        /// <summary>
        /// Warning level for weapons and armor (#101). Tools never warn. A weapon or armor at 0 durability
        /// is still at or below 5%, so it returns Critical.
        /// </summary>
        public static RepairWarning WarningLevel(GearInstance instance, GearDef def)
        {
            if (instance == null || def == null) return RepairWarning.None;
            if (def.Kind == ItemKind.Tool) return RepairWarning.None;

            int max = def.DurabilityMax;
            if (max <= 0) return RepairWarning.None;

            int cur = instance.Durability;
            if (cur < 0) cur = 0;
            else if (cur > max) cur = max;

            // Integer math avoids float error. Critical is checked first because it is the tighter bound.
            if ((long)cur * 20 <= max) return RepairWarning.Critical; // cur/max <= 5%
            if ((long)cur * 5 <= max) return RepairWarning.Low;       // cur/max <= 20%
            return RepairWarning.None;
        }
    }
}
