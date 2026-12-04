using System;
using System.Collections.Generic;

namespace ProjectFrontier.Farm
{
    /// <summary>
    /// One saved gear piece (#219, docs/ITEM_MODEL.md section 4). Every field is optional on load: older saves have no
    /// <c>gear</c> list at all and are rebuilt from weaponTier/armorTier by <see cref="GearSaveRules"/>.
    /// </summary>
    [Serializable]
    public sealed class GearInstanceData
    {
        public string id;
        public string defId;
        public int tier;
        public int durability;
        public int rolledSeed;
    }

    /// <summary>
    /// Pure read-time rules for gear saves: migration from the old tier integers, clamping, unknown def ids, duplicate ids.
    /// Never throws on bad data and never drops a piece that can be repaired by clamping.
    /// </summary>
    public static class GearSaveRules
    {
        /// <summary>Upper bound on loaded pieces so a damaged or hostile cloud copy cannot grow the list without limit.</summary>
        public const int MaxGear = 64;
        public const int MaxIdLength = 64;

        public sealed class Result
        {
            public readonly List<GearInstance> Gear = new List<GearInstance>(4);
            public string EquippedWeaponId = "";
            public string EquippedArmorId = "";
        }

        /// <summary>
        /// Builds the loaded gear from save fields. Per slot: the equipped id if it names a piece of that kind, else the first
        /// piece of that kind, else a new piece built from the old forge tier at full durability (the old-save migration).
        /// </summary>
        public static void Normalize(List<GearInstanceData> saved, string equippedWeaponId, string equippedArmorId,
            int weaponTier, int armorTier, Result into)
        {
            if (into == null) return;
            into.Gear.Clear();

            string wantWeapon = Clean(equippedWeaponId);
            string wantArmor = Clean(equippedArmorId);

            if (saved != null)
            {
                for (int i = 0; i < saved.Count && into.Gear.Count < MaxGear; i++)
                {
                    GearInstanceData d = saved[i];
                    if (d == null) continue;

                    string id = Clean(d.id);
                    GearDef def = GearDefs.Get(d.defId);
                    int tier = d.tier;
                    if (def == null)
                    {
                        // Unknown def: fall back to the starter piece of the slot this id was equipped in (weapon otherwise).
                        GearSlot slot = id.Length > 0 && id == wantArmor && id != wantWeapon ? GearSlot.Armor : GearSlot.Weapon;
                        def = GearDefs.Starter(slot);
                        tier = GearDefs.GearTierOf(0);
                    }

                    var inst = new GearInstance { Id = id, DefId = def.Id, Tier = tier, Durability = d.durability, RolledSeed = d.rolledSeed };
                    GearRules.Clamp(inst, def);
                    inst.Id = UniqueId(into.Gear, id.Length > 0 ? id : def.Id);
                    into.Gear.Add(inst);
                }
            }

            into.EquippedWeaponId = Equip(into.Gear, GearSlot.Weapon, wantWeapon, weaponTier);
            into.EquippedArmorId = Equip(into.Gear, GearSlot.Armor, wantArmor, armorTier);
        }

        /// <summary>Full-durability piece for a forge tier, with an id unique among <paramref name="existing"/>.</summary>
        public static GearInstance CreateForForgeTier(GearSlot slot, int forgeTier, List<GearInstance> existing)
        {
            GearDef def = GearDefs.ForForgeTier(slot, forgeTier);
            return new GearInstance
            {
                Id = UniqueId(existing, def.Id),
                DefId = def.Id,
                Tier = GearDefs.GearTierOf(GearDefs.ClampForgeTier(slot, forgeTier)),
                Durability = def.DurabilityMax,
                RolledSeed = 0
            };
        }

        public static GearInstance Find(List<GearInstance> gear, string id)
        {
            if (gear == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < gear.Count; i++)
                if (string.Equals(gear[i].Id, id, StringComparison.Ordinal)) return gear[i];
            return null;
        }

        public static GearSlot SlotOf(GearInstance inst) => GearDefs.SlotOf(GearDefs.Get(inst != null ? inst.DefId : null));

        private static string Equip(List<GearInstance> gear, GearSlot slot, string wantedId, int forgeTier)
        {
            GearInstance wanted = Find(gear, wantedId);
            if (wanted != null && SlotOf(wanted) == slot) return wanted.Id;

            for (int i = 0; i < gear.Count; i++)
                if (SlotOf(gear[i]) == slot) return gear[i].Id;

            GearInstance made = CreateForForgeTier(slot, forgeTier, gear);
            gear.Add(made);
            return made.Id;
        }

        private static string UniqueId(List<GearInstance> existing, string baseId)
        {
            if (Find(existing, baseId) == null) return baseId;
            for (int n = 2; n < MaxGear * 2 + 2; n++)
            {
                string candidate = baseId + "#" + n;
                if (Find(existing, candidate) == null) return candidate;
            }
            return baseId + "#" + Guid.NewGuid().ToString("N");
        }

        private static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            return s.Length > MaxIdLength ? s.Substring(0, MaxIdLength) : s;
        }
    }
}
