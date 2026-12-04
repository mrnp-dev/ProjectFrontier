using System.Collections.Generic;
using NUnit.Framework;
using ProjectFrontier.Social;
using UnityEngine;

namespace ProjectFrontier.Farm.Tests
{
    /// <summary>Gear save fields, old-save migration, clamping and cloud adopt (#219, docs/ITEM_MODEL.md sections 4 and 6).</summary>
    public class GearSaveTests
    {
        // A real v2 inventory save written before gear existed: tiers only, no gear/equipped fields.
        private const string OldInventoryJson =
            "{\"version\":2,\"gold\":120,\"weaponTier\":2,\"armorTier\":1,\"selectedSeedId\":\"seed_moonmint\"," +
            "\"selectedToolSlot\":3,\"items\":[{\"itemId\":\"seed_moonmint\",\"count\":4}],\"unlockedRecipes\":[],\"activeBuffs\":[]}";

        private static InventoryState Loaded(string json)
        {
            var inv = new InventoryState(seedStarterKit: false);
            inv.LoadFrom(JsonUtility.FromJson<InventorySaveData>(json));
            return inv;
        }

        private static GearDef DefOf(GearInstance g) => GearDefs.Get(g.DefId);

        // ---- defs --------------------------------------------------------------------------------------------------

        [Test]
        public void GearDefs_OnePerForgeTier_MatchingForgeStats_AndStableIds()
        {
            foreach (GearSlot slot in new[] { GearSlot.Weapon, GearSlot.Armor })
            {
                GearTierDef[] tiers = ForgeCatalog.Tiers(slot);
                for (int i = 0; i < tiers.Length; i++)
                {
                    Assert.AreEqual(i, tiers[i].Tier, "forge tier equals its index");
                    GearDef def = GearDefs.ForForgeTier(slot, i);
                    Assert.AreSame(def, GearDefs.Get(def.Id));
                    Assert.AreEqual(GearDefs.IdFor(slot, i), def.Id);
                    Assert.AreEqual(tiers[i].Power, def.Power);
                    Assert.AreEqual(tiers[i].BonusHp, def.BonusHp);
                    Assert.Greater(def.DurabilityMax, 0);
                    Assert.AreEqual(slot, GearDefs.SlotOf(def));
                }
            }
            Assert.AreEqual("weapon_forge_0", GearDefs.Starter(GearSlot.Weapon).Id);
            Assert.AreEqual("armor_forge_0", GearDefs.Starter(GearSlot.Armor).Id);
        }

        [Test]
        public void GearDefs_ClampsForgeTier_AndUnknownIdIsNull()
        {
            Assert.AreEqual(GearDefs.IdFor(GearSlot.Weapon, ForgeCatalog.MaxTier(GearSlot.Weapon)), GearDefs.ForForgeTier(GearSlot.Weapon, 99).Id);
            Assert.AreEqual("weapon_forge_0", GearDefs.ForForgeTier(GearSlot.Weapon, -5).Id);
            Assert.IsNull(GearDefs.Get("nope"));
            Assert.IsNull(GearDefs.Get(""));
            Assert.IsNull(GearDefs.Get(null));
        }

        // ---- old-save migration ------------------------------------------------------------------------------------

        [Test]
        public void OldSave_WithTiersAndNoGear_MigratesToFullDurabilityPieces()
        {
            InventorySaveData parsed = JsonUtility.FromJson<InventorySaveData>(OldInventoryJson);
            Assert.AreEqual(0, parsed.gear.Count, "old save has no gear");
            Assert.IsTrue(string.IsNullOrEmpty(parsed.equippedWeaponId));

            InventoryState inv = Loaded(OldInventoryJson);
            Assert.AreEqual(2, inv.WeaponTier);
            Assert.AreEqual(1, inv.ArmorTier);

            GearInstance w = inv.GetEquippedGear(GearSlot.Weapon);
            GearInstance a = inv.GetEquippedGear(GearSlot.Armor);
            Assert.IsNotNull(w);
            Assert.IsNotNull(a);
            Assert.AreEqual(GearDefs.IdFor(GearSlot.Weapon, 2), w.DefId);
            Assert.AreEqual(GearDefs.IdFor(GearSlot.Armor, 1), a.DefId);
            Assert.AreEqual(GearDefs.GearTierOf(2), w.Tier);
            Assert.AreEqual(DefOf(w).DurabilityMax, w.Durability, "full durability");
            Assert.AreEqual(DefOf(a).DurabilityMax, a.Durability, "full durability");
            Assert.AreEqual(2, inv.Gear.Count);
        }

        [Test]
        public void OldSave_OtherFieldsUntouchedByMigration()
        {
            InventoryState inv = Loaded(OldInventoryJson);
            Assert.AreEqual(120, inv.Gold);
            Assert.AreEqual(4, inv.GetCount("seed_moonmint"));
        }

        [Test]
        public void Save_StillWritesTierFieldsAndVersion_SoOlderBuildsLoadIt()
        {
            InventorySaveData d = Loaded(OldInventoryJson).ToSaveData();
            Assert.AreEqual(2, d.weaponTier);
            Assert.AreEqual(1, d.armorTier);
            Assert.AreEqual(InventoryState.CurrentSaveVersion, d.version);
            Assert.AreEqual(2, InventoryState.CurrentSaveVersion, "no version bump (#219)");
            string json = JsonUtility.ToJson(d);
            StringAssert.Contains("\"weaponTier\":2", json);
            StringAssert.Contains("\"armorTier\":1", json);
        }

        [Test]
        public void OlderBuild_ReadsNewSave_IgnoringGearFields()
        {
            // An older build's InventorySaveData has no gear fields; JsonUtility skips unknown fields, so its view is the old fields.
            string json = JsonUtility.ToJson(Loaded(OldInventoryJson).ToSaveData());
            var old = JsonUtility.FromJson<OldInventoryView>(json);
            Assert.AreEqual(2, old.weaponTier);
            Assert.AreEqual(1, old.armorTier);
            Assert.AreEqual(120, old.gold);
        }

        [System.Serializable]
        private sealed class OldInventoryView { public int version; public int gold; public int weaponTier; public int armorTier; }

        [Test]
        public void NewSave_LoadedThenOldBuildSavesWithoutGear_MigratesAgainWithoutLosingTiers()
        {
            // New build saves -> older build re-saves with tiers only (gear fields gone) -> new build loads: same tiers back.
            string newJson = JsonUtility.ToJson(Loaded(OldInventoryJson).ToSaveData());
            var old = JsonUtility.FromJson<OldInventoryView>(newJson);
            string backFromOld = JsonUtility.ToJson(old);
            InventoryState inv = Loaded(backFromOld);
            Assert.AreEqual(2, inv.WeaponTier);
            Assert.AreEqual(GearDefs.IdFor(GearSlot.Weapon, 2), inv.GetEquippedGear(GearSlot.Weapon).DefId);
        }

        [Test]
        public void FreshInventory_StartsWithStarterGearAtFullDurability()
        {
            var inv = new InventoryState();
            GearInstance w = inv.GetEquippedGear(GearSlot.Weapon);
            GearInstance a = inv.GetEquippedGear(GearSlot.Armor);
            Assert.AreEqual("weapon_forge_0", w.DefId);
            Assert.AreEqual("armor_forge_0", a.DefId);
            Assert.AreEqual(DefOf(w).DurabilityMax, w.Durability);
        }

        // ---- round trip --------------------------------------------------------------------------------------------

        [Test]
        public void RoundTrip_PreservesPiecesDurabilitySeedAndEquip()
        {
            InventoryState inv = Loaded(OldInventoryJson);
            GearInstance w = inv.GetEquippedGear(GearSlot.Weapon);
            w.Durability = 37;
            w.RolledSeed = 12345;

            InventorySaveData saved = JsonUtility.FromJson<InventorySaveData>(JsonUtility.ToJson(inv.ToSaveData()));
            var back = new InventoryState(false);
            back.LoadFrom(saved);

            GearInstance w2 = back.GetEquippedGear(GearSlot.Weapon);
            Assert.AreEqual(w.Id, w2.Id);
            Assert.AreEqual(w.DefId, w2.DefId);
            Assert.AreEqual(w.Tier, w2.Tier);
            Assert.AreEqual(37, w2.Durability);
            Assert.AreEqual(12345, w2.RolledSeed);
            Assert.AreEqual(inv.EquippedArmorId, back.EquippedArmorId);
            Assert.AreEqual(inv.Gear.Count, back.Gear.Count);
        }

        [Test]
        public void RoundTrip_SecondPieceAndNonDefaultEquip_Survive()
        {
            var data = new InventorySaveData { weaponTier = 1 };
            data.gear.Add(new GearInstanceData { id = "a", defId = "weapon_forge_0", tier = 1, durability = 10 });
            data.gear.Add(new GearInstanceData { id = "b", defId = "weapon_forge_1", tier = 2, durability = 55, rolledSeed = 9 });
            data.equippedWeaponId = "a";
            var inv = new InventoryState(false);
            inv.LoadFrom(JsonUtility.FromJson<InventorySaveData>(JsonUtility.ToJson(data)));

            Assert.AreEqual("a", inv.EquippedWeaponId);
            Assert.AreEqual(55, GearSaveRules.Find(new List<GearInstance>(inv.Gear), "b").Durability);

            InventorySaveData again = inv.ToSaveData();
            Assert.AreEqual("a", again.equippedWeaponId);
            Assert.AreEqual(3, again.gear.Count, "weapons a,b plus the armor made from armorTier 0");
        }

        [Test]
        public void ToSaveData_IsStable_ReSavingDoesNotGrowGear()
        {
            InventoryState inv = Loaded(OldInventoryJson);
            int count = inv.ToSaveData().gear.Count;
            for (int i = 0; i < 3; i++) inv.LoadFrom(JsonUtility.FromJson<InventorySaveData>(JsonUtility.ToJson(inv.ToSaveData())));
            Assert.AreEqual(count, inv.ToSaveData().gear.Count);
        }

        // ---- forge keeps gear and tiers together -------------------------------------------------------------------

        [Test]
        public void Forge_ReplacesEquippedPiece_SoReloadKeepsTheNewTier()
        {
            var inv = new InventoryState(false);
            GearTierDef next = ForgeCatalog.Next(GearSlot.Weapon, 0);
            inv.AddGold(10000);
            for (int i = 0; i < next.Materials.Length; i++) inv.AddItem(next.Materials[i].ItemId, next.Materials[i].Count);

            Assert.IsTrue(inv.TryForge(GearSlot.Weapon, RelationshipState.Neutral, out _, out _));
            Assert.AreEqual(1, inv.WeaponTier);
            Assert.AreEqual(GearDefs.IdFor(GearSlot.Weapon, 1), inv.GetEquippedGear(GearSlot.Weapon).DefId);
            Assert.AreEqual(2, inv.Gear.Count, "upgraded weapon + armor, old piece replaced");

            var back = new InventoryState(false);
            back.LoadFrom(JsonUtility.FromJson<InventorySaveData>(JsonUtility.ToJson(inv.ToSaveData())));
            Assert.AreEqual(1, back.WeaponTier);
            Assert.AreEqual(GearDefs.IdFor(GearSlot.Weapon, 1), back.GetEquippedGear(GearSlot.Weapon).DefId);
        }

        // ---- clamping and bad data ---------------------------------------------------------------------------------

        [Test]
        public void Load_ClampsDurabilityTierAndSkipsNullEntries()
        {
            var data = new InventorySaveData();
            data.gear.Add(null);
            data.gear.Add(new GearInstanceData { id = "w", defId = "weapon_forge_1", tier = 99, durability = 99999 });
            data.gear.Add(new GearInstanceData { id = "x", defId = "weapon_forge_1", tier = -4, durability = -50 });
            data.equippedWeaponId = "w";
            var inv = new InventoryState(false);
            inv.LoadFrom(data);

            GearInstance w = inv.GetEquippedGear(GearSlot.Weapon);
            Assert.AreEqual(GearDefs.Get("weapon_forge_1").DurabilityMax, w.Durability);
            Assert.AreEqual(TierTable.Count, w.Tier);
            GearInstance x = GearSaveRules.Find(new List<GearInstance>(inv.Gear), "x");
            Assert.AreEqual(0, x.Durability);
            Assert.AreEqual(1, x.Tier);
        }

        [Test]
        public void Load_UnknownDefId_FallsBackToStarterPiece_KeepingTheSlot()
        {
            var data = new InventorySaveData { weaponTier = 3 };
            data.gear.Add(new GearInstanceData { id = "w", defId = "sword_of_nonsense", tier = 4, durability = 50 });
            data.gear.Add(new GearInstanceData { id = "a", defId = "armor_of_nonsense", tier = 4, durability = 50 });
            data.equippedWeaponId = "w";
            data.equippedArmorId = "a";
            var inv = new InventoryState(false);
            inv.LoadFrom(data);

            Assert.AreEqual("weapon_forge_0", inv.GetEquippedGear(GearSlot.Weapon).DefId);
            Assert.AreEqual("armor_forge_0", inv.GetEquippedGear(GearSlot.Armor).DefId);
            Assert.AreEqual(1, inv.GetEquippedGear(GearSlot.Weapon).Tier);
            Assert.LessOrEqual(inv.GetEquippedGear(GearSlot.Weapon).Durability, GearDefs.Starter(GearSlot.Weapon).DurabilityMax);
        }

        [Test]
        public void Load_NullAndEmptyFields_AreSafe()
        {
            var data = new InventorySaveData { gear = null, equippedWeaponId = null, equippedArmorId = "" };
            var inv = new InventoryState(false);
            Assert.DoesNotThrow(() => inv.LoadFrom(data));
            Assert.IsNotNull(inv.GetEquippedGear(GearSlot.Weapon));
            Assert.IsNotNull(inv.GetEquippedGear(GearSlot.Armor));

            Assert.DoesNotThrow(() => inv.LoadFrom(JsonUtility.FromJson<InventorySaveData>("{}")));
            Assert.DoesNotThrow(() => inv.LoadFrom((InventorySaveData)null));
            Assert.AreEqual("weapon_forge_0", inv.GetEquippedGear(GearSlot.Weapon).DefId);
        }

        [Test]
        public void Load_EquippedIdThatIsMissingOrWrongKind_FallsBackToAMatchingPiece()
        {
            var data = new InventorySaveData();
            data.gear.Add(new GearInstanceData { id = "w", defId = "weapon_forge_2", tier = 3, durability = 10 });
            data.gear.Add(new GearInstanceData { id = "a", defId = "armor_forge_1", tier = 2, durability = 10 });
            data.equippedWeaponId = "ghost";
            data.equippedArmorId = "w";   // a weapon cannot be worn as armor
            var inv = new InventoryState(false);
            inv.LoadFrom(data);

            Assert.AreEqual("w", inv.EquippedWeaponId);
            Assert.AreEqual("a", inv.EquippedArmorId);
        }

        [Test]
        public void Load_DuplicateIds_GetUniqueIds_AndNothingIsDropped()
        {
            var data = new InventorySaveData();
            data.gear.Add(new GearInstanceData { id = "same", defId = "weapon_forge_0", tier = 1, durability = 5 });
            data.gear.Add(new GearInstanceData { id = "same", defId = "weapon_forge_1", tier = 2, durability = 6 });
            data.gear.Add(new GearInstanceData { id = "", defId = "weapon_forge_1", tier = 2, durability = 7 });
            var inv = new InventoryState(false);
            inv.LoadFrom(data);

            var ids = new HashSet<string>();
            foreach (GearInstance g in inv.Gear) Assert.IsTrue(ids.Add(g.Id), "duplicate id " + g.Id);
            Assert.GreaterOrEqual(inv.Gear.Count, 3);
        }

        [Test]
        public void Load_HugeGearList_IsCapped()
        {
            var data = new InventorySaveData();
            for (int i = 0; i < GearSaveRules.MaxGear * 3; i++)
                data.gear.Add(new GearInstanceData { id = "g" + i, defId = "weapon_forge_0", tier = 1, durability = 1 });
            var inv = new InventoryState(false);
            inv.LoadFrom(data);
            Assert.LessOrEqual(inv.Gear.Count, GearSaveRules.MaxGear + 1, "cap plus at most the armor made for the empty slot");
        }

        [Test]
        public void Load_OverlongIds_AreTrimmed()
        {
            var data = new InventorySaveData();
            data.gear.Add(new GearInstanceData { id = new string('z', 500), defId = "weapon_forge_0", tier = 1, durability = 1 });
            var inv = new InventoryState(false);
            inv.LoadFrom(data);
            Assert.LessOrEqual(inv.EquippedWeaponId.Length, GearSaveRules.MaxIdLength);
        }

        [Test]
        public void Load_ReplacesPreviousGear_NotMerges()
        {
            InventoryState inv = Loaded(OldInventoryJson);
            inv.LoadFrom(new InventorySaveData());
            Assert.AreEqual(2, inv.Gear.Count);
            Assert.AreEqual("weapon_forge_0", inv.EquippedWeaponId.Length > 0 ? inv.GetEquippedGear(GearSlot.Weapon).DefId : null);
        }

        // ---- cloud -------------------------------------------------------------------------------------------------

        [Test]
        public void Cloud_FarmSaveCarriesGearFields_AndAdoptReadsThem()
        {
            InventoryState src = Loaded(OldInventoryJson);
            src.GetEquippedGear(GearSlot.Weapon).Durability = 21;
            var cloud = new FarmSaveData { inventory = src.ToSaveData() };

            FarmSaveData wire = JsonUtility.FromJson<FarmSaveData>(JsonUtility.ToJson(cloud));
            var local = new InventoryState(false);
            local.LoadFrom(wire.inventory);   // what FrontierFarmManager.AdoptCloud does

            Assert.AreEqual(21, local.GetEquippedGear(GearSlot.Weapon).Durability);
            Assert.AreEqual(src.EquippedWeaponId, local.EquippedWeaponId);
            Assert.AreEqual(2, local.WeaponTier);
        }

        [Test]
        public void Cloud_OldCopyWithoutGear_AdoptsAsMigratedGear_AndOverwritesLocalGear()
        {
            var local = new InventoryState();   // starter gear
            FarmSaveData oldCloud = JsonUtility.FromJson<FarmSaveData>(
                "{\"version\":4,\"inventory\":" + OldInventoryJson + "}");
            local.LoadFrom(oldCloud.inventory);

            Assert.AreEqual(2, local.WeaponTier);
            Assert.AreEqual(GearDefs.IdFor(GearSlot.Weapon, 2), local.GetEquippedGear(GearSlot.Weapon).DefId);
            Assert.AreEqual(GearDefs.IdFor(GearSlot.Armor, 1), local.GetEquippedGear(GearSlot.Armor).DefId);
        }

        [Test]
        public void LocalOnlySlot_SaveShapeUnchanged_ForMissingGear()
        {
            // Slot 4 / signed-out saves go through the same inventory JSON; an old slot-4 file must load unchanged.
            var farm = JsonUtility.FromJson<FarmSaveData>("{\"version\":4,\"lastDay\":3,\"inventory\":" + OldInventoryJson + "}");
            Assert.AreEqual(3, farm.lastDay);
            Assert.AreEqual(120, farm.inventory.gold);
            Assert.AreEqual(0, farm.inventory.gear.Count);
        }
    }
}
