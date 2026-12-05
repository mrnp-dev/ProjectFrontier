using System.Collections.Generic;
using NUnit.Framework;
using ProjectFrontier.Farm;
using UnityEngine;

namespace ProjectFrontier.Farm.Tests
{
    public class TreeGroveTests
    {
        private static TreeGrove Grove() => new TreeGrove(new[]
        {
            new TreeSpot(TreeKind.Oak, 0f, 0f),
            new TreeSpot(TreeKind.Pine, 5f, 0f),
        });

        private static void Swing(TreeGrove g, AxeState axe, int index, int times)
        {
            for (int i = 0; i < times; i++) g.Chop(index, axe);
        }

        [Test]
        public void Wood_And_Axe_AreInTheCatalog()
        {
            Assert.IsNotNull(ItemCatalog.GetItem(ItemCatalog.Wood));
            Assert.IsNotNull(ItemCatalog.GetItem(ItemCatalog.ToolAxe));
            Assert.AreEqual(ItemCategory.Tool, ItemCatalog.GetItem(ItemCatalog.ToolAxe).Category);
            Assert.AreEqual(ItemCategory.Material, ItemCatalog.GetItem(ItemCatalog.Wood).Category);
        }

        [Test]
        public void Axe_IsOnTheDefaultToolbar()
        {
            bool found = false;
            for (int i = 0; i < ToolbarState.SlotCount; i++) if (ToolbarState.ToolId(i) == ItemCatalog.ToolAxe) found = true;
            Assert.IsTrue(found);
        }

        [Test]
        public void Oak_FellsAfterFiveSwings_AndYieldsFourWood()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            Swing(g, axe, 0, TreeTable.OakHitsToFell - 1);
            Assert.IsFalse(g.State(0).Felled);
            GroveChop last = g.Chop(0, axe);
            Assert.AreEqual(ChopOutcome.Felled, last.Outcome);
            Assert.AreEqual(TreeTable.OakWoodYield, last.Wood);
            Assert.IsTrue(g.State(0).Felled);
        }

        [Test]
        public void Pine_FellsAfterThreeSwings()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            Swing(g, axe, 1, TreeTable.PineHitsToFell - 1);
            Assert.AreEqual(ChopOutcome.Felled, g.Chop(1, axe).Outcome);
        }

        [Test]
        public void EverySwingThatLands_CostsOneDurability()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            Swing(g, axe, 0, TreeTable.OakHitsToFell);
            Assert.AreEqual(AxeState.MaxDurability - TreeTable.OakHitsToFell, axe.Durability);
        }

        [Test]
        public void SwingingAtAStump_CostsNothing()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            Swing(g, axe, 0, TreeTable.OakHitsToFell);
            int after = axe.Durability;
            GroveChop extra = g.Chop(0, axe);
            Assert.IsFalse(extra.Landed);
            Assert.AreEqual(after, axe.Durability);
        }

        [Test]
        public void BrokenAxe_DoesNothing_AndSpendsNothing()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            axe.LoadSaved(0);
            GroveChop c = g.Chop(0, axe);
            Assert.IsTrue(c.AxeWasBroken);
            Assert.IsFalse(c.Landed);
            Assert.AreEqual(0, g.State(0).HitsTaken);
            Assert.AreEqual(0, axe.Durability);
        }

        [Test]
        public void LastPointOfDurability_BreaksTheAxe_ButTheSwingStillLands()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            axe.LoadSaved(1);
            GroveChop c = g.Chop(0, axe);
            Assert.IsTrue(c.Landed);
            Assert.IsTrue(c.AxeBrokeNow);
            Assert.IsTrue(axe.IsBroken);
        }

        [Test]
        public void Stump_RegrowsAfterTheTimer()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            Swing(g, axe, 1, TreeTable.PineHitsToFell);
            Assert.AreEqual(0, g.Advance(TreeTable.PineRegrowSec - 1f));
            Assert.IsTrue(g.State(1).Felled);
            Assert.AreEqual(1, g.Advance(2f));
            Assert.IsFalse(g.State(1).Felled);
        }

        [Test]
        public void FindNearest_SkipsStumps_AndRespectsRadius()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            Assert.IsTrue(g.TryFindNearest(0.5f, 0f, 1.7f, out int i));
            Assert.AreEqual(0, i);
            Assert.IsFalse(g.TryFindNearest(2.5f, 0f, 1.7f, out _));
            Swing(g, axe, 0, TreeTable.OakHitsToFell);
            Assert.IsFalse(g.TryFindNearest(0.5f, 0f, 1.7f, out _));
        }

        [Test]
        public void Save_RoundTrip_KeepsHitsStumpsAndAxe()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            Swing(g, axe, 0, 2);                                   // oak partly chopped
            Swing(g, axe, 1, TreeTable.PineHitsToFell);            // pine felled
            GroveSaveData data = g.ToSave(axe);
            Assert.AreEqual(2, data.trees.Count);

            TreeGrove g2 = Grove(); var axe2 = new AxeState();
            g2.LoadFrom(JsonUtility.FromJson<GroveSaveData>(JsonUtility.ToJson(data)), axe2, 0f);
            Assert.AreEqual(2, g2.State(0).HitsTaken);
            Assert.IsTrue(g2.State(1).Felled);
            Assert.AreEqual(TreeTable.PineRegrowSec, g2.State(1).RegrowRemainingSec, 0.01f);
            Assert.AreEqual(axe.Durability, axe2.Durability);
        }

        [Test]
        public void FullGrove_SavesNoTreeEntries()
        {
            Assert.AreEqual(0, Grove().ToSave(new AxeState()).trees.Count);
        }

        [Test]
        public void OldSave_WithoutGroveBlock_LoadsStandingTreesAndFullAxe()
        {
            // A save from before #232 has no "grove" key: JsonUtility leaves the field default.
            FarmSaveData old = JsonUtility.FromJson<FarmSaveData>("{\"version\":1,\"lastDay\":3}");
            Assert.IsNotNull(old.grove);
            TreeGrove g = Grove(); var axe = new AxeState();
            axe.LoadSaved(5);
            g.LoadFrom(old.grove, axe, 0f);
            Assert.IsFalse(g.State(0).Felled);
            Assert.AreEqual(0, g.State(0).HitsTaken);
            Assert.AreEqual(AxeState.MaxDurability, axe.Durability);
        }

        [Test]
        public void NullGroveBlock_IsTreatedAsOld()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            g.LoadFrom(null, axe, 100f);
            Assert.AreEqual(AxeState.MaxDurability, axe.Durability);
            Assert.IsFalse(g.State(0).Felled);
        }

        [Test]
        public void Load_ClampsBadValues_AndSkipsBadIndices()
        {
            var data = new GroveSaveData
            {
                axeDurability = 9999,
                trees = new List<TreeSaveEntry>
                {
                    new TreeSaveEntry { index = -1, hits = 2 },
                    new TreeSaveEntry { index = 99, hits = 2 },
                    new TreeSaveEntry { index = 0, hits = 999 },
                    new TreeSaveEntry { index = 1, felled = true, regrowSec = 999999f },
                    null,
                }
            };
            TreeGrove g = Grove(); var axe = new AxeState();
            g.LoadFrom(data, axe, 0f);
            Assert.AreEqual(AxeState.MaxDurability, axe.Durability);
            Assert.AreEqual(TreeTable.OakHitsToFell - 1, g.State(0).HitsTaken);
            Assert.IsTrue(g.State(1).Felled);
            Assert.AreEqual(TreeTable.PineRegrowSec, g.State(1).RegrowRemainingSec, 0.01f);
        }

        [Test]
        public void Load_FelledWithNoTimeLeft_StandsAgain()
        {
            var data = new GroveSaveData
            {
                axeDurability = 10,
                trees = new List<TreeSaveEntry> { new TreeSaveEntry { index = 0, felled = true, regrowSec = 0f } }
            };
            TreeGrove g = Grove(); var axe = new AxeState();
            g.LoadFrom(data, axe, 0f);
            Assert.IsFalse(g.State(0).Felled);
            Assert.AreEqual(10, axe.Durability);
        }

        [Test]
        public void Load_OfflineTime_RegrowsStumps()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            Swing(g, axe, 1, TreeTable.PineHitsToFell);
            GroveSaveData data = g.ToSave(axe);

            TreeGrove stillOut = Grove();
            stillOut.LoadFrom(data, new AxeState(), 60f);
            Assert.IsTrue(stillOut.State(1).Felled);
            Assert.AreEqual(TreeTable.PineRegrowSec - 60f, stillOut.State(1).RegrowRemainingSec, 0.01f);

            TreeGrove back = Grove();
            back.LoadFrom(data, new AxeState(), TreeTable.PineRegrowSec + 1f);
            Assert.IsFalse(back.State(1).Felled);
        }

        [Test]
        public void Load_ResetsPreviousState_SoCloudAdoptReplacesLocal()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            Swing(g, axe, 0, TreeTable.OakHitsToFell);              // local: oak felled
            g.LoadFrom(new GroveSaveData { axeDurability = 7 }, axe, 0f);   // cloud: nothing felled
            Assert.IsFalse(g.State(0).Felled);
            Assert.AreEqual(7, axe.Durability);
        }

        [Test]
        public void AxeState_NegativeSaved_MeansFull_AndZeroStaysBroken()
        {
            var axe = new AxeState();
            axe.LoadSaved(-1);
            Assert.AreEqual(AxeState.MaxDurability, axe.Durability);
            axe.LoadSaved(0);
            Assert.IsTrue(axe.IsBroken);
            Assert.IsFalse(axe.TryUse());
        }

        [Test]
        public void DefaultSpots_AreInRange_AndDoNotOverlapEachOther()
        {
            TreeSpot[] s = TreeGrove.DefaultSpots;
            Assert.GreaterOrEqual(s.Length, 4);
            for (int i = 0; i < s.Length; i++)
                for (int j = i + 1; j < s.Length; j++)
                {
                    float dx = s[i].X - s[j].X, dy = s[i].Y - s[j].Y;
                    Assert.Greater(dx * dx + dy * dy, 4f, "trees " + i + " and " + j + " too close");
                }
        }
    }
}
