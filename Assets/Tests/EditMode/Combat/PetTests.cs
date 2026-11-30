using NUnit.Framework;
using ProjectFrontier.Farm;
using ProjectFrontier.Social;
using UnityEngine;

namespace ProjectFrontier.Combat.Tests
{
    public class PetCareTests
    {
        private static InventoryState RichInventory()
        {
            var inv = new InventoryState(seedStarterKit: false);
            inv.AddGold(1000);
            inv.AddItem(ItemCatalog.HerbMoonmint, 10);
            inv.AddItem(ItemCatalog.HerbSunpetal, 10);
            inv.AddItem(ItemCatalog.HerbEmberroot, 10);
            return inv;
        }

        private static PetState TamedFox(InventoryState inv, int day = 1)
        {
            var pet = new PetState();
            Assert.IsTrue(pet.TryTame(PetCatalog.Fernfox, inv, RelationshipState.Neutral, day, out _));
            return pet;
        }

        // ------------------------------------------------------------------ taming

        [Test]
        public void Tame_TakesFeeAndCrops_AndStartsFed()
        {
            var inv = RichInventory();
            var pet = new PetState();
            Assert.IsTrue(pet.TryTame(PetCatalog.Fernfox, inv, RelationshipState.Neutral, 3, out int cost));
            Assert.AreEqual(60, cost);
            Assert.AreEqual(940, inv.Gold);
            Assert.AreEqual(7, inv.GetCount(ItemCatalog.HerbMoonmint));
            Assert.IsTrue(pet.HasPet);
            Assert.AreEqual(PetState.TamedFullness, pet.Fullness);
            Assert.AreEqual(0, pet.Bond);
            Assert.IsTrue(pet.IsOutWithPlayer);
        }

        [Test]
        public void Tame_PipFriendDiscount_AndEnemyRefuses()
        {
            var inv = RichInventory();
            var pet = new PetState();
            Assert.IsTrue(pet.CanTame(PetCatalog.Fernfox, inv, RelationshipState.Friend, out int friendCost, out _));
            Assert.AreEqual(ItemCatalog.GetPipPrice(60, RelationshipState.Friend), friendCost);
            Assert.Less(friendCost, 60);
            Assert.IsFalse(pet.TryTame(PetCatalog.Fernfox, inv, RelationshipState.Enemy, 1, out _));
            Assert.AreEqual(1000, inv.Gold, "a refused tame takes nothing");
        }

        [Test]
        public void Tame_MissingCropsOrGold_TakesNothing()
        {
            var inv = new InventoryState(seedStarterKit: false);
            inv.AddGold(1000);
            var pet = new PetState();
            Assert.IsFalse(pet.TryTame(PetCatalog.Fernfox, inv, RelationshipState.Neutral, 1, out _));
            Assert.AreEqual(1000, inv.Gold);

            var poor = new InventoryState(seedStarterKit: false);
            poor.AddItem(ItemCatalog.HerbMoonmint, 5);
            Assert.IsFalse(pet.TryTame(PetCatalog.Fernfox, poor, RelationshipState.Neutral, 1, out _));
            Assert.AreEqual(5, poor.GetCount(ItemCatalog.HerbMoonmint));
            Assert.IsFalse(pet.HasPet);
        }

        [Test]
        public void Tame_OnlyOneCompanion()
        {
            var inv = RichInventory();
            var pet = TamedFox(inv);
            int gold = inv.Gold;
            Assert.IsFalse(pet.TryTame(PetCatalog.Thistlehog, inv, RelationshipState.Neutral, 1, out _));
            Assert.AreEqual(gold, inv.Gold);
            Assert.AreEqual(PetCatalog.Fernfox, pet.Species.Id);
        }

        // ------------------------------------------------------------------ feeding / hunger / bond

        [Test]
        public void Feed_AddsFullness_BondOncePerDay_FavouriteGivesMore()
        {
            var inv = RichInventory();
            var pet = TamedFox(inv);
            pet.CatchUpDays(3);   // hungry enough to eat twice
            Assert.IsTrue(pet.TryFeed(ItemCatalog.HerbSunpetal, inv, 3, out int bond1));   // fox favourite
            Assert.AreEqual(PetState.FeedBond + PetState.FavoriteBondBonus, bond1);
            Assert.IsTrue(pet.TryFeed(ItemCatalog.HerbMoonmint, inv, 3, out int bond2));
            Assert.AreEqual(0, bond2, "food bond counts once a day");
            Assert.AreEqual(bond1, pet.Bond);
            Assert.AreEqual(40 + 30, pet.Fullness);
        }

        [Test]
        public void Feed_RejectsNonFoodAndFullPet()
        {
            var inv = RichInventory();
            inv.AddItem(ItemCatalog.OreRuinIron, 2);
            var pet = TamedFox(inv);
            Assert.IsFalse(pet.CanFeed(ItemCatalog.OreRuinIron, inv));
            Assert.IsTrue(pet.TryFeed(ItemCatalog.HerbEmberroot, inv, 1, out _));   // 70 + 60 -> capped
            Assert.AreEqual(PetState.MaxFullness, pet.Fullness);
            int before = inv.GetCount(ItemCatalog.HerbMoonmint);
            Assert.IsFalse(pet.TryFeed(ItemCatalog.HerbMoonmint, inv, 1, out _));
            Assert.AreEqual(before, inv.GetCount(ItemCatalog.HerbMoonmint), "a full pet doesn't eat your herbs");
        }

        [Test]
        public void Hunger_NeverKillsOrLeaves_BondNeverDrops_HungryPetStaysHome()
        {
            var inv = RichInventory();
            var pet = TamedFox(inv, day: 1);
            pet.TryFeed(ItemCatalog.HerbSunpetal, inv, 1, out _);
            int bond = pet.Bond;
            Assert.AreEqual(30, pet.CatchUpDays(31));   // a month away
            Assert.IsTrue(pet.HasPet);
            Assert.AreEqual(0, pet.Fullness);
            Assert.AreEqual(bond, pet.Bond);
            Assert.IsTrue(pet.IsHungry);
            Assert.IsFalse(pet.IsOutWithPlayer);
            Assert.IsTrue(pet.TryFeed(ItemCatalog.HerbEmberroot, inv, 31, out _));
            Assert.IsFalse(pet.IsHungry);
            Assert.IsTrue(pet.IsOutWithPlayer);
        }

        [Test]
        public void CatchUp_SameOrEarlierDay_DoesNothing()
        {
            var inv = RichInventory();
            var pet = TamedFox(inv, day: 5);
            Assert.AreEqual(0, pet.CatchUpDays(5));
            Assert.AreEqual(0, pet.CatchUpDays(2));
            Assert.AreEqual(PetState.TamedFullness, pet.Fullness);
            Assert.AreEqual(5, pet.LastCareDay);
            Assert.AreEqual(1, pet.CatchUpDays(6));
            Assert.AreEqual(PetState.TamedFullness - PetState.DailyHunger, pet.Fullness);
        }

        [Test]
        public void Adventure_BondOncePerDay()
        {
            var pet = TamedFox(RichInventory());
            Assert.IsTrue(pet.RecordAdventure(2));
            Assert.IsFalse(pet.RecordAdventure(2));
            Assert.IsTrue(pet.RecordAdventure(3));
            Assert.AreEqual(PetState.AdventureBond * 2, pet.Bond);
        }

        [Test]
        public void StayInPen_NotOutWithPlayer()
        {
            var pet = TamedFox(RichInventory());
            pet.SetFollowing(false);
            Assert.IsFalse(pet.IsOutWithPlayer);
            pet.SetFollowing(true);
            Assert.IsTrue(pet.IsOutWithPlayer);
        }

        // ------------------------------------------------------------------ upgrades

        [Test]
        public void Upgrade_NeedsLootGoldAndBond_ThenRaisesStats()
        {
            var inv = RichInventory();
            var pet = TamedFox(inv);
            int dmg0 = pet.Damage, hp0 = pet.MaxHp;
            Assert.IsFalse(pet.CanUpgrade(inv, out _, out string missing));
            Assert.AreEqual("NEED LOOT", missing);
            inv.AddItem(ItemCatalog.PartMossHide, 2);
            int gold = inv.Gold;
            Assert.IsTrue(pet.TryUpgrade(inv, out PetUpgradeDef up));
            Assert.AreEqual(1, pet.UpgradeTier);
            Assert.AreEqual(gold - up.GoldCost, inv.Gold);
            Assert.AreEqual(0, inv.GetCount(ItemCatalog.PartMossHide));
            Assert.AreEqual(dmg0 + up.DamageBonus, pet.Damage);
            Assert.AreEqual(hp0 + up.HpBonus, pet.MaxHp);

            inv.AddItem(ItemCatalog.OreRuinIron, 4);
            inv.AddItem(ItemCatalog.PartBeetleShell, 2);
            Assert.IsFalse(pet.CanUpgrade(inv, out _, out missing), "tier 2 needs bond level 2");
            StringAssert.StartsWith("NEED BOND", missing);
        }

        [Test]
        public void Level_FollowsBondThresholds()
        {
            var inv = RichInventory();
            var pet = TamedFox(inv);
            Assert.AreEqual(1, pet.Level);
            for (int d = 2; pet.Bond < PetState.Level2Bond; d++) pet.RecordAdventure(d);
            Assert.AreEqual(2, pet.Level);
        }

        // ------------------------------------------------------------------ save

        [Test]
        public void Save_RoundTrips()
        {
            var inv = RichInventory();
            var pet = TamedFox(inv, day: 4);
            pet.TryFeed(ItemCatalog.HerbSunpetal, inv, 4, out _);
            pet.RecordAdventure(4);
            pet.SetFollowing(false);
            pet.TryUseFind(4);
            PetSaveData data = JsonUtility.FromJson<PetSaveData>(JsonUtility.ToJson(pet.ToSaveData()));

            var loaded = new PetState();
            loaded.LoadFrom(data);
            Assert.AreEqual(PetCatalog.Fernfox, loaded.Species.Id);
            Assert.AreEqual(pet.Fullness, loaded.Fullness);
            Assert.AreEqual(pet.Bond, loaded.Bond);
            Assert.IsFalse(loaded.Following);
            Assert.AreEqual(4, loaded.LastCareDay);
            Assert.IsFalse(loaded.RecordAdventure(4), "per-day flags survive a reload");
            Assert.AreEqual(pet.FindsLeftToday(4), loaded.FindsLeftToday(4));
        }

        [Test]
        public void Save_OldFarmSaveWithoutPet_LoadsAsNoPet()
        {
            Assert.AreEqual(4, FarmSaveData.CurrentVersion, "pets bumped the farm save to v4");
            const string v3 = "{\"version\":3,\"savedAtUnixMs\":1000,\"lastDay\":3,\"inventory\":{\"version\":1,\"gold\":30},\"plots\":[]}";
            var farm = JsonUtility.FromJson<FarmSaveData>(v3);
            Assert.AreEqual(3, farm.version);
            Assert.AreEqual(30, farm.inventory.gold);
            var pet = new PetState();
            pet.LoadFrom(farm.pet);
            Assert.IsFalse(pet.HasPet);
            pet.LoadFrom(null);
            Assert.IsFalse(pet.HasPet);
        }

        [Test]
        public void Save_ClampsBadValues()
        {
            var pet = new PetState();
            pet.LoadFrom(new PetSaveData { speciesId = PetCatalog.Thistlehog, fullness = 999, bond = -5, upgradeTier = 42 });
            Assert.AreEqual(PetState.MaxFullness, pet.Fullness);
            Assert.AreEqual(0, pet.Bond);
            Assert.AreEqual(PetCatalog.MaxUpgradeTier, pet.UpgradeTier);
        }

        // ------------------------------------------------------------------ foraging

        [Test]
        public void Forage_DailyFindsCap_ResetsNextDay_ForagerFindsMore()
        {
            var inv = RichInventory();
            var fox = TamedFox(inv);
            int cap = fox.DailyFinds;
            for (int i = 0; i < cap; i++) Assert.IsTrue(fox.TryUseFind(7));
            Assert.IsFalse(fox.TryUseFind(7));
            Assert.AreEqual(cap, fox.FindsLeftToday(8));

            var hog = new PetState();
            hog.TryTame(PetCatalog.Thistlehog, inv, RelationshipState.Neutral, 1, out _);
            Assert.AreEqual(cap + 1, hog.DailyFinds);
        }

        [Test]
        public void Forage_PickSpots_DistinctInRangeAndDeterministic()
        {
            var a = new int[4];
            var b = new int[4];
            for (int day = 0; day < 40; day++)
            {
                int n = PetForage.PickSpots(day, 12, 4, a);
                Assert.AreEqual(4, n);
                PetForage.PickSpots(day, 12, 4, b);
                CollectionAssert.AreEqual(a, b);
                CollectionAssert.AllItemsAreUnique(a);
                foreach (int i in a) Assert.That(i, Is.InRange(0, 11));
            }
            Assert.AreEqual(0, PetForage.PickSpots(1, 0, 4, a));
        }

        [Test]
        public void Forage_Roll_GivesRealItems_OnlyForagersFindOre()
        {
            for (int day = 0; day < 200; day++)
            for (int s = 0; s < 4; s++)
            {
                PetFind g = PetForage.Roll(PetRole.Guardian, day, s);
                Assert.IsNotNull(ItemCatalog.GetItem(g.ItemId), g.ItemId);
                Assert.Greater(g.Count, 0);
                Assert.AreNotEqual(ItemCatalog.OreRuinIron, g.ItemId);
                PetFind f = PetForage.Roll(PetRole.Forager, day, s);
                Assert.IsNotNull(ItemCatalog.GetItem(f.ItemId), f.ItemId);
            }
            Assert.AreEqual(PetForage.Roll(PetRole.Forager, 9, 2).ItemId, PetForage.Roll(PetRole.Forager, 9, 2).ItemId);
        }

        [Test]
        public void Catalog_UpgradeMaterialsAndFoodAreRealItems()
        {
            foreach (PetSpeciesDef sp in PetCatalog.AllSpecies)
            {
                Assert.Greater(PetCatalog.FoodValue(sp.FavoriteHerbId), 0, sp.Id);
                foreach (var t in sp.TameItems) Assert.IsNotNull(ItemCatalog.GetItem(t.ItemId), t.ItemId);
            }
            foreach (PetUpgradeDef up in PetCatalog.Upgrades)
                foreach (var m in up.Materials) Assert.IsNotNull(ItemCatalog.GetItem(m.ItemId), m.ItemId);
        }
    }

    public class PetCompanionTests
    {
        [Test]
        public void Stance_GuardianFights_ForagerHolds_HurtPetsBackOff()
        {
            Assert.AreEqual(AllyStance.Fight, PetCompanion.Stance(PetRole.Guardian, 1f));
            Assert.AreEqual(AllyStance.Hold, PetCompanion.Stance(PetRole.Guardian, 0.1f));
            Assert.AreEqual(AllyStance.Hold, PetCompanion.Stance(PetRole.Forager, 1f));
            Assert.AreEqual(AllyStance.Panic, PetCompanion.Stance(PetRole.Forager, 0.1f));
        }

        [Test]
        public void Overworld_FollowIdleWarp()
        {
            Assert.AreEqual(PetOverworldAction.Idle, PetCompanion.ChooseOverworld(1f, false, 0f, true));
            Assert.AreEqual(PetOverworldAction.Follow, PetCompanion.ChooseOverworld(4f, false, 0f, true));
            Assert.AreEqual(PetOverworldAction.Warp, PetCompanion.ChooseOverworld(PetCompanion.WarpDistance + 1f, true, 0.1f, true));
        }

        [Test]
        public void Overworld_DigsNearbySpots_OnlyWithFindsLeftAndOnLeash()
        {
            Assert.AreEqual(PetOverworldAction.GoToDig, PetCompanion.ChooseOverworld(3f, true, 2f, true));
            Assert.AreEqual(PetOverworldAction.Dig, PetCompanion.ChooseOverworld(3f, true, 0.2f, true));
            Assert.AreEqual(PetOverworldAction.Follow, PetCompanion.ChooseOverworld(3f, true, 0.2f, false));
            Assert.AreEqual(PetOverworldAction.Follow, PetCompanion.ChooseOverworld(PetCompanion.DigLeash + 1f, true, 0.2f, true));
        }

        [Test]
        public void Repath_OnlyWhenGoalMovedAndCooledDown()
        {
            Assert.IsTrue(PetCompanion.NeedsRepath(Vector2.zero, Vector2.zero, false, 1f), "no path yet");
            Assert.IsFalse(PetCompanion.NeedsRepath(Vector2.zero, Vector2.zero, false, 0.1f), "cooldown");
            Assert.IsFalse(PetCompanion.NeedsRepath(Vector2.zero, new Vector2(0.5f, 0f), true, 1f));
            Assert.IsTrue(PetCompanion.NeedsRepath(Vector2.zero, new Vector2(3f, 0f), true, 1f));
        }
    }
}
