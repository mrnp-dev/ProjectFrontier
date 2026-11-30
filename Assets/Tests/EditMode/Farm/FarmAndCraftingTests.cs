using NUnit.Framework;
using ProjectFrontier.Farm;
using ProjectFrontier.Social;
using UnityEngine;

namespace ProjectFrontier.Farm.Tests
{
    public class FarmAndCraftingTests
    {
        private const long BaseTimeMs = 1_795_800_000_000L;

        [Test]
        public void FarmSave_RaidAftermathMarker_RoundTripsAndOldSavesLoadAsZero()
        {
            var d = new FarmSaveData { lastRaidAftermathKey = 4 };
            Assert.AreEqual(4, UnityEngine.JsonUtility.FromJson<FarmSaveData>(UnityEngine.JsonUtility.ToJson(d)).lastRaidAftermathKey);
            Assert.AreEqual(0, UnityEngine.JsonUtility.FromJson<FarmSaveData>("{\"version\":4,\"lastDay\":21}").lastRaidAftermathKey);   // #75: old save, no version bump
        }

        [Test]
        public void ChunkedGrid_AllocatesChunksLazilyAcrossBoundaries()
        {
            var grid = new ChunkedFarmGrid(chunksX: 2, chunksY: 1);
            Assert.AreEqual(8, grid.Width);
            Assert.AreEqual(4, grid.Height);
            Assert.AreEqual(0, grid.ActiveChunkCount);

            Assert.IsTrue(grid.Till(1, 2, 1, BaseTimeMs));
            Assert.AreEqual(1, grid.ActiveChunkCount);
            Assert.AreEqual(SoilState.Tilled, grid.GetCell(1, 2).Soil);

            Assert.IsTrue(grid.Till(5, 1, 1, BaseTimeMs));
            Assert.AreEqual(2, grid.ActiveChunkCount);
            Assert.AreEqual(SoilState.Tilled, grid.GetCell(5, 1).Soil);
            Assert.AreEqual(SoilState.Untilled, grid.GetCell(4, 0).Soil);
        }

        [Test]
        public void FullCropLifecycle_TillPlantWaterDaySkipHarvest()
        {
            var grid = new ChunkedFarmGrid();
            var inv = new InventoryState(seedStarterKit: true);
            int startSeeds = inv.GetCount(ItemCatalog.SeedMoonmint);

            var r1 = grid.SmartInteract(0, 0, inv, 1, BaseTimeMs);
            Assert.AreEqual(PlotActionKind.Till, r1.Action);
            Assert.IsTrue(r1.Succeeded);

            var r2 = grid.SmartInteract(0, 0, inv, 1, BaseTimeMs);
            Assert.AreEqual(PlotActionKind.Plant, r2.Action);
            Assert.IsTrue(r2.Succeeded);
            Assert.AreEqual(startSeeds - 1, inv.GetCount(ItemCatalog.SeedMoonmint));

            var r3 = grid.SmartInteract(0, 0, inv, 1, BaseTimeMs);
            Assert.AreEqual(PlotActionKind.Water, r3.Action);
            Assert.IsTrue(r3.Succeeded);
            Assert.AreEqual(SoilState.Watered, grid.GetCell(0, 0).Soil);

            // Day skip catch-up (Day 1 -> Day 2): 1-day Moonmint becomes Mature and soil dries to Tilled.
            int changed = grid.CatchUpAll(2, BaseTimeMs + 1000L);
            Assert.AreEqual(1, changed);
            PlotCell cell = grid.GetCell(0, 0);
            Assert.IsTrue(cell.IsMature);
            Assert.AreEqual(CropGrowthStage.Mature, cell.Stage);
            Assert.AreEqual(SoilState.Tilled, cell.Soil);

            // Repeated catch-up at same timestamp produces zero changes.
            Assert.AreEqual(0, grid.CatchUpAll(2, BaseTimeMs + 1000L));

            // Harvest yields 2 Moonmint and leaves soil Tilled.
            var r4 = grid.SmartInteract(0, 0, inv, 2, BaseTimeMs + 2000L);
            Assert.AreEqual(PlotActionKind.Harvest, r4.Action);
            Assert.IsTrue(r4.Succeeded);
            Assert.AreEqual(2, inv.GetCount(ItemCatalog.HerbMoonmint));
            Assert.IsFalse(grid.GetCell(0, 0).HasCrop);
            Assert.AreEqual(SoilState.Tilled, grid.GetCell(0, 0).Soil);
        }

        [Test]
        public void TwoDayCrop_RequiresWateringOnSecondDay()
        {
            var grid = new ChunkedFarmGrid();
            var inv = new InventoryState(seedStarterKit: false);
            inv.AddItem(ItemCatalog.SeedEmberroot, 1);

            Assert.IsTrue(grid.Till(2, 1, 1, BaseTimeMs));
            Assert.IsTrue(grid.Plant(2, 1, ItemCatalog.SeedEmberroot, inv, 1, BaseTimeMs));
            Assert.IsTrue(grid.Water(2, 1, 1, BaseTimeMs));

            // Day 1 -> Day 2: 50% grown, dried back to Tilled.
            grid.CatchUpAll(2, BaseTimeMs + 1000L);
            PlotCell day2 = grid.GetCell(2, 1);
            Assert.IsFalse(day2.IsMature);
            Assert.AreEqual(0.5f, day2.GrowthProgress, 0.01f);
            Assert.AreEqual(SoilState.Tilled, day2.Soil);

            // Skipping Day 2 -> Day 3 without watering does NOT grow further.
            grid.CatchUpAll(3, BaseTimeMs + 2000L);
            Assert.AreEqual(0.5f, grid.GetCell(2, 1).GrowthProgress, 0.01f);

            // Watering on Day 3 and advancing to Day 4 completes growth.
            Assert.IsTrue(grid.Water(2, 1, 3, BaseTimeMs + 3000L));
            grid.CatchUpAll(4, BaseTimeMs + 4000L);
            Assert.IsTrue(grid.GetCell(2, 1).IsMature);
        }

        [Test]
        public void OfflineTimestampDelta_MaturesWateredCropWithoutDaySkip()
        {
            var grid = new ChunkedFarmGrid();
            var inv = new InventoryState(seedStarterKit: true);
            Assert.IsTrue(grid.Till(3, 0, 1, BaseTimeMs));
            Assert.IsTrue(grid.Plant(3, 0, ItemCatalog.SeedMoonmint, inv, 1, BaseTimeMs));
            Assert.IsTrue(grid.Water(3, 0, 1, BaseTimeMs));

            // 90 seconds offline (half of Moonmint's 180s offline growth).
            grid.CatchUpAll(1, BaseTimeMs + 90_000L);
            Assert.AreEqual(0.5f, grid.GetCell(3, 0).GrowthProgress, 0.02f);
            Assert.IsFalse(grid.GetCell(3, 0).IsMature);

            // Another 95 seconds offline -> Mature on the same day.
            grid.CatchUpAll(1, BaseTimeMs + 185_000L);
            Assert.IsTrue(grid.GetCell(3, 0).IsMature);
        }

        [Test]
        public void CraftingAndPipShop_EnforceRecipesGoldAndRelationshipPricing()
        {
            var inv = new InventoryState(seedStarterKit: true);
            Assert.AreEqual(50, inv.Gold);
            Assert.IsTrue(inv.IsRecipeUnlocked(ItemCatalog.RecipeMoonmintSalve));
            Assert.IsFalse(inv.IsRecipeUnlocked(ItemCatalog.RecipeSunpetalTea));

            // Default recipe crafts Moonmint Salve from 2 Moonmint.
            inv.AddItem(ItemCatalog.HerbMoonmint, 2);
            Assert.IsTrue(inv.TryCraft(ItemCatalog.RecipeMoonmintSalve, out ItemDef salve));
            Assert.AreEqual(ItemCatalog.PotionMoonmintSalve, salve.Id);
            Assert.AreEqual(0, inv.GetCount(ItemCatalog.HerbMoonmint));
            Assert.AreEqual(1, inv.GetCount(ItemCatalog.PotionMoonmintSalve));

            // Locked recipe cannot be crafted before buying from Pip.
            inv.AddItem(ItemCatalog.HerbMoonmint, 1);
            inv.AddItem(ItemCatalog.HerbSunpetal, 2);
            Assert.IsFalse(inv.TryCraft(ItemCatalog.RecipeSunpetalTea, out _));

            // Friend discount with Pip: Sunpetal Tea recipe base 25g -> 20g.
            Assert.AreEqual(25, ItemCatalog.GetPipPrice(25, RelationshipState.Neutral));
            Assert.AreEqual(20, ItemCatalog.GetPipPrice(25, RelationshipState.Friend));
            Assert.AreEqual(31, ItemCatalog.GetPipPrice(25, RelationshipState.Enemy));

            Assert.IsTrue(inv.TryBuyRecipe(ItemCatalog.RecipeSunpetalTea, RelationshipState.Friend, out int recipeCost));
            Assert.AreEqual(20, recipeCost);
            Assert.AreEqual(30, inv.Gold);
            Assert.IsTrue(inv.IsRecipeUnlocked(ItemCatalog.RecipeSunpetalTea));

            // Now craft Sunpetal Tea and drink it -> active Swiftness buff.
            Assert.IsTrue(inv.TryCraft(ItemCatalog.RecipeSunpetalTea, out ItemDef tea));
            Assert.AreEqual(ItemCatalog.PotionSunpetalTea, tea.Id);
            Assert.IsTrue(inv.TryUsePotion(ItemCatalog.PotionSunpetalTea, BaseTimeMs, out _));
            Assert.AreEqual(0.20f, inv.GetBuffBonus(BuffKind.Swiftness, BaseTimeMs + 10_000L), 0.001f);
            Assert.IsTrue(inv.PruneExpiredBuffs(BaseTimeMs + 65_000L));
            Assert.AreEqual(0f, inv.GetBuffBonus(BuffKind.Swiftness, BaseTimeMs + 65_000L), 0.001f);

            // Buy seed & sell herb.
            Assert.IsTrue(inv.TryBuySeed(ItemCatalog.SeedMoonmint, 1, RelationshipState.Friend, out int seedCost));
            Assert.AreEqual(8, seedCost);
            inv.AddItem(ItemCatalog.HerbEmberroot, 1);
            Assert.IsTrue(inv.TrySellItem(ItemCatalog.HerbEmberroot, 1, out int earned));
            Assert.AreEqual(22, earned);
            Assert.AreEqual(30 - 8 + 22, inv.Gold);
        }

        [Test]
        public void SaveLoadRoundTrip_PreservesPlotsInventoryAndOfflineCatchUp()
        {
            var grid = new ChunkedFarmGrid();
            var inv = new InventoryState(seedStarterKit: true);
            inv.AddGold(25);
            grid.Till(6, 2, 1, BaseTimeMs);
            grid.Plant(6, 2, ItemCatalog.SeedSunpetal, inv, 1, BaseTimeMs);
            grid.Water(6, 2, 1, BaseTimeMs);

            var save = new FarmSaveData
            {
                savedAtUnixMs = BaseTimeMs,
                lastDay = 1,
                inventory = inv.ToSaveData()
            };
            grid.WriteToSaveData(save.plots);
            string json = JsonUtility.ToJson(save);

            var restoredSave = JsonUtility.FromJson<FarmSaveData>(json);
            var restoredInv = new InventoryState(seedStarterKit: false);
            restoredInv.LoadFrom(restoredSave.inventory);
            var restoredGrid = new ChunkedFarmGrid();
            restoredGrid.LoadFromSaveData(restoredSave.plots);

            Assert.AreEqual(75, restoredInv.Gold);
            Assert.AreEqual(0, restoredInv.GetCount(ItemCatalog.SeedSunpetal));

            // Simulate returning 5 minutes later offline -> Sunpetal (240s) is Mature!
            restoredGrid.CatchUpAll(1, BaseTimeMs + 300_000L);
            Assert.IsTrue(restoredGrid.GetCell(6, 2).IsMature);
        }

        // ------------------------------------------------------------------ #33: growth cap per watering, save format v2

        private static ChunkedFarmGrid PlantWateredEmberroot(int gx, int gy)
        {
            var grid = new ChunkedFarmGrid();
            var inv = new InventoryState(seedStarterKit: false);
            inv.AddItem(ItemCatalog.SeedEmberroot, 1);
            Assert.IsTrue(grid.Till(gx, gy, 1, BaseTimeMs));
            Assert.IsTrue(grid.Plant(gx, gy, ItemCatalog.SeedEmberroot, inv, 1, BaseTimeMs));
            Assert.IsTrue(grid.Water(gx, gy, 1, BaseTimeMs));
            return grid;
        }

        [Test]
        public void CatchUp_OneWatering_GrantsAtMostOneDayStep_EvenWhenEvaluatedBeforeRollover()
        {
            // Emberroot: 2 days, 420s offline. A phase change at +300s grants the time-based step (capped at 0.5)...
            var grid = PlantWateredEmberroot(0, 0);
            grid.CatchUpAll(1, BaseTimeMs + 300_000L);
            Assert.AreEqual(0.5f, grid.GetCell(0, 0).GrowthProgress, 0.001f);

            // ...and the overnight rollover of the SAME watering must not grant a second step (was: Mature).
            grid.CatchUpAll(2, BaseTimeMs + 301_000L);
            PlotCell cell = grid.GetCell(0, 0);
            Assert.AreEqual(0.5f, cell.GrowthProgress, 0.001f);
            Assert.IsFalse(cell.IsMature);
            Assert.AreEqual(SoilState.Tilled, cell.Soil, "rollover still dries the soil");
        }

        [Test]
        public void CatchUp_ManyEvaluations_EqualOneEvaluation()
        {
            var often = PlantWateredEmberroot(1, 0);
            var once = PlantWateredEmberroot(1, 0);

            for (int s = 60; s <= 600; s += 60) often.CatchUpAll(1, BaseTimeMs + s * 1000L);   // 10 phase/interaction checks
            once.CatchUpAll(1, BaseTimeMs + 600_000L);

            Assert.AreEqual(once.GetCell(1, 0).GrowthProgress, often.GetCell(1, 0).GrowthProgress, 0.0001f);
            Assert.AreEqual(0.5f, often.GetCell(1, 0).GrowthProgress, 0.001f, "was 1.0: each evaluation had its own cap");

            // Same for a partial window: 3 x 50s == 150s once.
            var a = PlantWateredEmberroot(2, 0);
            var b = PlantWateredEmberroot(2, 0);
            a.CatchUpAll(1, BaseTimeMs + 50_000L);
            a.CatchUpAll(1, BaseTimeMs + 100_000L);
            a.CatchUpAll(1, BaseTimeMs + 150_000L);
            b.CatchUpAll(1, BaseTimeMs + 150_000L);
            Assert.AreEqual(b.GetCell(2, 0).GrowthProgress, a.GetCell(2, 0).GrowthProgress, 0.0001f);
            Assert.AreEqual(150f / 420f, a.GetCell(2, 0).GrowthProgress, 0.001f);
        }

        [Test]
        public void CatchUp_AfterLoadFromSaveData_DoesNotRegrantTheSameWatering()
        {
            var grid = PlantWateredEmberroot(3, 0);
            grid.CatchUpAll(1, BaseTimeMs + 300_000L);   // 0.5 granted, soil still watered

            var save = new FarmSaveData { savedAtUnixMs = BaseTimeMs + 300_000L };
            grid.WriteToSaveData(save.plots);
            var restored = new ChunkedFarmGrid();
            restored.LoadFromSaveData(JsonUtility.FromJson<FarmSaveData>(JsonUtility.ToJson(save)).plots);

            // Relaunch the next day: the same watering already granted its step.
            restored.CatchUpAll(2, BaseTimeMs + 90_000_000L);
            Assert.AreEqual(0.5f, restored.GetCell(3, 0).GrowthProgress, 0.001f);
            Assert.IsFalse(restored.GetCell(3, 0).IsMature);

            // Watering again after the reload still completes the crop.
            Assert.IsTrue(restored.Water(3, 0, 2, BaseTimeMs + 90_000_000L));
            restored.CatchUpAll(3, BaseTimeMs + 90_001_000L);
            Assert.IsTrue(restored.GetCell(3, 0).IsMature);
        }

        [Test]
        public void V1PlotWithoutWateringWindow_LoadsAndGrowsFromItsLastEvaluation()
        {
            // A v1 save written before #33: no waterDay/waterUnixMs/waterGain, no cloudBaselineAt.
            string v1Json = "{\"version\":1,\"savedAtUnixMs\":" + BaseTimeMs + ",\"lastDay\":1,\"inventory\":{\"version\":1,\"gold\":30}," +
                "\"plots\":[{\"x\":0,\"y\":0,\"soil\":2,\"cropId\":\"" + ItemCatalog.CropEmberroot + "\",\"growth\":0.2,\"lastDay\":1,\"lastUnixMs\":" + BaseTimeMs + "}]}";
            var v1 = JsonUtility.FromJson<FarmSaveData>(v1Json);
            Assert.AreEqual(1, v1.version);
            Assert.AreEqual(0L, v1.cloudBaselineAt, "v1 saves load as never synced");
            Assert.AreEqual(0L, v1.cloudLastAttemptAt, "pre-#55 saves load with no attempt recorded");

            var grid = new ChunkedFarmGrid();
            grid.LoadFromSaveData(v1.plots);
            PlotCell loaded = grid.GetCell(0, 0);
            Assert.AreEqual(SoilState.Watered, loaded.Soil);
            Assert.AreEqual(BaseTimeMs, loaded.WateredUnixMs, "window starts at the last evaluation");

            grid.CatchUpAll(1, BaseTimeMs + 420_000L);
            grid.CatchUpAll(2, BaseTimeMs + 421_000L);
            Assert.AreEqual(0.7f, grid.GetCell(0, 0).GrowthProgress, 0.001f, "0.2 + one capped step (0.5), once");
        }

        [Test]
        public void FarmSaveData_JsonRoundTrip_PreservesInventoryPlotsWateringAndBaseline()
        {
            var grid = PlantWateredEmberroot(4, 1);
            grid.CatchUpAll(1, BaseTimeMs + 105_000L);   // 0.25 granted
            var inv = new InventoryState(seedStarterKit: true);
            inv.AddGold(17);
            inv.AddItem(ItemCatalog.HerbMoonmint, 3);

            var save = new FarmSaveData
            {
                savedAtUnixMs = BaseTimeMs + 105_000L,
                cloudBaselineAt = BaseTimeMs,
                cloudLastAttemptAt = BaseTimeMs + 105_000L,
                lastDay = 1,
                inventory = inv.ToSaveData()
            };
            grid.WriteToSaveData(save.plots);

            var back = JsonUtility.FromJson<FarmSaveData>(JsonUtility.ToJson(save));
            Assert.AreEqual(FarmSaveData.CurrentVersion, back.version);
            Assert.AreEqual(BaseTimeMs + 105_000L, back.savedAtUnixMs);
            Assert.AreEqual(BaseTimeMs, back.cloudBaselineAt);
            Assert.AreEqual(BaseTimeMs + 105_000L, back.cloudLastAttemptAt, "the push attempt stamp round-trips (#55)");

            var inv2 = new InventoryState(seedStarterKit: false);
            inv2.LoadFrom(back.inventory);
            Assert.AreEqual(inv.Gold, inv2.Gold);
            Assert.AreEqual(3, inv2.GetCount(ItemCatalog.HerbMoonmint));

            var grid2 = new ChunkedFarmGrid();
            grid2.LoadFromSaveData(back.plots);
            PlotCell a = grid.GetCell(4, 1), b = grid2.GetCell(4, 1);
            Assert.AreEqual(a.Soil, b.Soil);
            Assert.AreEqual(a.CropId, b.CropId);
            Assert.AreEqual(a.GrowthProgress, b.GrowthProgress, 0.0001f);
            Assert.AreEqual(a.WateredDay, b.WateredDay);
            Assert.AreEqual(a.WateredUnixMs, b.WateredUnixMs);
            Assert.AreEqual(a.WateredGain, b.WateredGain, 0.0001f);
        }
    }
}
