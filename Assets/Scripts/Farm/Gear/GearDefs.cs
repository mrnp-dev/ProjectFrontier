using System;
using System.Collections.Generic;

namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Gear definitions that exist today (#219, docs/ITEM_MODEL.md section 6): one def per Bram forge tier, derived from
    /// <see cref="ForgeCatalog"/> so the old tier numbers keep their stats. Forge tier N is gear tier N + 1 (Rusty Blade = Common).
    /// Def ids are saved in gear instances, so they must never be renamed. Durability is a tuning placeholder.
    /// </summary>
    public static class GearDefs
    {
        /// <summary>Tuning placeholder: every forge piece starts with the same durability until the balance pass.</summary>
        public const int PlaceholderDurabilityMax = 100;

        public const string WeaponIdPrefix = "weapon_forge_";
        public const string ArmorIdPrefix = "armor_forge_";

        private static readonly GearDef[] Weapons = Build(GearSlot.Weapon);
        private static readonly GearDef[] Armors = Build(GearSlot.Armor);
        private static readonly Dictionary<string, GearDef> ById = BuildIndex();

        public static string IdFor(GearSlot slot, int forgeTier)
            => (slot == GearSlot.Weapon ? WeaponIdPrefix : ArmorIdPrefix) + ClampForgeTier(slot, forgeTier);

        public static int ClampForgeTier(GearSlot slot, int forgeTier)
        {
            int max = ForgeCatalog.MaxTier(slot);
            return forgeTier < 0 ? 0 : (forgeTier > max ? max : forgeTier);
        }

        /// <summary>Def for a forge tier (clamped, never null).</summary>
        public static GearDef ForForgeTier(GearSlot slot, int forgeTier)
            => (slot == GearSlot.Weapon ? Weapons : Armors)[ClampForgeTier(slot, forgeTier)];

        /// <summary>The always-available starter piece (Rusty Blade / Padded Vest).</summary>
        public static GearDef Starter(GearSlot slot) => ForForgeTier(slot, 0);

        /// <summary>Def by saved id, or null when the id is unknown (callers fall back to the starter piece).</summary>
        public static GearDef Get(string defId)
        {
            if (string.IsNullOrEmpty(defId)) return null;
            return ById.TryGetValue(defId, out GearDef def) ? def : null;
        }

        public static GearSlot SlotOf(GearDef def) => def != null && def.Kind == ItemKind.Armor ? GearSlot.Armor : GearSlot.Weapon;

        /// <summary>Gear tier (1..5) a forge tier maps to.</summary>
        public static int GearTierOf(int forgeTier) => forgeTier + 1;

        /// <summary>Forge tier a gear tier maps back to, clamped to what Bram can forge for that slot.</summary>
        public static int ForgeTierOf(GearSlot slot, int gearTier) => ClampForgeTier(slot, gearTier - 1);

        private static GearDef[] Build(GearSlot slot)
        {
            GearTierDef[] tiers = ForgeCatalog.Tiers(slot);
            var defs = new GearDef[tiers.Length];
            for (int i = 0; i < tiers.Length; i++)
            {
                GearTierDef t = tiers[i];
                defs[i] = new GearDef
                {
                    Id = (slot == GearSlot.Weapon ? WeaponIdPrefix : ArmorIdPrefix) + t.Tier,
                    Kind = slot == GearSlot.Weapon ? ItemKind.Weapon : ItemKind.Armor,
                    Name = t.DisplayName,
                    Power = t.Power,                 // weapon: damage per swing; armor: flat damage taken off each hit
                    BonusHp = t.BonusHp,
                    DurabilityMax = PlaceholderDurabilityMax,
                    SkillIds = Array.Empty<string>(),
                    Material = slot == GearSlot.Armor ? ArmorMaterialForTier(t.Tier) : ArmorMaterial.Leather
                };
            }
            return defs;
        }

        // Padded Vest is wool, the jerkin is leather, the mail is metal.
        private static ArmorMaterial ArmorMaterialForTier(int forgeTier)
            => forgeTier <= 0 ? ArmorMaterial.Cloth : (forgeTier == 1 ? ArmorMaterial.Leather : ArmorMaterial.Metal);

        private static Dictionary<string, GearDef> BuildIndex()
        {
            var map = new Dictionary<string, GearDef>(Weapons.Length + Armors.Length, StringComparer.Ordinal);
            for (int i = 0; i < Weapons.Length; i++) map[Weapons[i].Id] = Weapons[i];
            for (int i = 0; i < Armors.Length; i++) map[Armors[i].Id] = Armors[i];
            return map;
        }
    }
}
