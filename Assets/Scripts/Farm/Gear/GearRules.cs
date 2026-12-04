using System;

namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Pure gear rules (#98 §2-3, #213): skill counts, durability wear, permanent breakage and clamping.
    /// Data-driven and allocation-free; no UnityEngine and no per-frame work.
    /// </summary>
    public static class GearRules
    {
        /// <summary>Active skill buttons for a tier, capped at the four HUD slots. Bad tiers clamp through the table.</summary>
        public static int SkillCount(int tier)
        {
            TierTable.TierRow row = TierTable.Row(tier);
            return row.SkillCount < TierTable.MaxSkillButtons ? row.SkillCount : TierTable.MaxSkillButtons;
        }

        /// <summary>
        /// Applies wear to the instance and mutates it. Returns the new durability.
        /// Non-positive amounts mean no wear (the current value is kept, still clamped to the max).
        /// </summary>
        public static int ApplyWear(GearInstance instance, GearDef def, int amount)
        {
            if (instance == null) return 0;

            int max = def != null ? def.DurabilityMax : instance.Durability;
            if (max < 0) max = 0;

            int next = amount > 0 ? instance.Durability - amount : instance.Durability;
            if (next < 0) next = 0;
            else if (next > max) next = max;

            instance.Durability = next;
            return next;
        }

        /// <summary>True when the instance exists and has no durability left.</summary>
        public static bool IsBroken(GearInstance instance) => instance != null && instance.Durability <= 0;

        /// <summary>Weapons and armor break permanently at 0 durability; tools only stop working until repaired.</summary>
        public static bool BreaksPermanently(ItemKind kind) => kind == ItemKind.Weapon || kind == ItemKind.Armor;

        /// <summary>Clamps tier and durability in place, tolerating a null instance or definition.</summary>
        public static void Clamp(GearInstance instance, GearDef def)
        {
            if (instance == null) return;

            if (instance.Tier < 1) instance.Tier = 1;
            else if (instance.Tier > TierTable.Count) instance.Tier = TierTable.Count;

            if (def != null)
            {
                int max = def.DurabilityMax;
                if (max < 0) max = 0;
                if (instance.Durability < 0) instance.Durability = 0;
                else if (instance.Durability > max) instance.Durability = max;
            }
            else if (instance.Durability < 0)
            {
                instance.Durability = 0;
            }
        }
    }
}
