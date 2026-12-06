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
            ItemDef axe = ItemCatalog.GetItem(ItemCatalog.ToolAxe);
            Assert.IsNotNull(axe);
            Assert.AreEqual(ItemCategory.Tool, axe.Category);
            Assert.AreEqual(ItemCategory.Material, ItemCatalog.GetItem(ItemCatalog.Wood).Category);
            StringAssert.Contains("Energy", axe.Description);
            StringAssert.DoesNotContain("Wears", axe.Description);
        }

        [Test]
        public void Axe_IsOnTheDefaultToolbar()
        {
            bool found = false;
            for (int i = 0; i < ToolbarState.SlotCount; i++) if (ToolbarState.ToolId(i) == ItemCatalog.ToolAxe) found = true;
            Assert.IsTrue(found);
        }

        [Test]
        public void Axe_StartsAtWoodTierOne()
        {
            var axe = new AxeState();
            Assert.AreEqual(1, AxeState.StarterTier);
            Assert.AreEqual(AxeState.StarterTier, axe.Tier);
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
        public void Axe_NeverBreaks_AfterMoreThanFiftySwings()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            int landedSwings = 0;
            int totalWood = 0;
            // 12 oaks x 5 hits = 60 landed swings (well past old 40-durability cap and 50+ requirement).
            for (int cycle = 0; cycle < 12; cycle++)
            {
                for (int hit = 0; hit < TreeTable.OakHitsToFell; hit++)
                {
                    GroveChop c = g.Chop(0, axe);
                    Assert.IsTrue(c.Landed, "swing " + (landedSwings + 1) + " should land");
                    landedSwings++;
                    totalWood += c.Wood;
                }
                Assert.IsTrue(g.State(0).Felled);
                g.Advance(TreeTable.OakRegrowSec + 1f);
                Assert.IsFalse(g.State(0).Felled);
            }
            Assert.GreaterOrEqual(landedSwings, 60);
            Assert.AreEqual(12 * TreeTable.OakWoodYield, totalWood);
            Assert.AreEqual(AxeState.StarterTier, axe.Tier);
        }

        [Test]
        public void SwingingAtAStump_DoesNotLand()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            Swing(g, axe, 0, TreeTable.OakHitsToFell);
            GroveChop extra = g.Chop(0, axe);
            Assert.IsFalse(extra.Landed);
            Assert.AreEqual(ChopOutcome.None, extra.Outcome);
            Assert.AreEqual(0, extra.Wood);
        }

        [Test]
        public void OldGroveSave_WithZeroAxeDurability_LoadsCleanly_AndAllowsChopping()
        {
            GroveSaveData old = JsonUtility.FromJson<GroveSaveData>("{\"axeDurability\":0,\"trees\":[]}");
            Assert.AreEqual(0, old.axeDurability);
            TreeGrove g = Grove(); var axe = new AxeState();
            g.LoadFrom(old, axe, 0f);
            Assert.AreEqual(AxeState.StarterTier, axe.Tier);
            GroveChop first = g.Chop(0, axe);
            Assert.IsTrue(first.Landed);
            Assert.AreEqual(ChopOutcome.Hit, first.Outcome);
            Assert.AreEqual(1, g.State(0).HitsTaken);
        }

        [Test]
        public void OldGroveSave_WithNegativeOrHugeAxeDurability_LoadsCleanly_AndAllowsChopping()
        {
            int[] legacyValues = { -5, 0, 9999 };
            for (int i = 0; i < legacyValues.Length; i++)
            {
                var data = new GroveSaveData { axeDurability = legacyValues[i] };
                TreeGrove g = Grove(); var axe = new AxeState();
                g.LoadFrom(data, axe, 0f);
                GroveChop c = g.Chop(0, axe);
                Assert.IsTrue(c.Landed, "axeDurability=" + legacyValues[i] + " should not block chopping");
            }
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
        public void Save_RoundTrip_KeepsHitsAndStumps_WithoutVersionBump()
        {
            Assert.AreEqual(4, FarmSaveData.CurrentVersion);
            TreeGrove g = Grove(); var axe = new AxeState();
            Swing(g, axe, 0, 2);                                   // oak partly chopped
            Swing(g, axe, 1, TreeTable.PineHitsToFell);            // pine felled
            GroveSaveData data = g.ToSave(axe);
            Assert.AreEqual(2, data.trees.Count);
            Assert.AreEqual(-1, data.axeDurability);

            TreeGrove g2 = Grove(); var axe2 = new AxeState();
            g2.LoadFrom(JsonUtility.FromJson<GroveSaveData>(JsonUtility.ToJson(data)), axe2, 0f);
            Assert.AreEqual(2, g2.State(0).HitsTaken);
            Assert.IsTrue(g2.State(1).Felled);
            Assert.AreEqual(TreeTable.PineRegrowSec, g2.State(1).RegrowRemainingSec, 0.01f);
            Assert.IsTrue(g2.Chop(0, axe2).Landed);
        }

        [Test]
        public void FullGrove_SavesNoTreeEntries()
        {
            Assert.AreEqual(0, Grove().ToSave(new AxeState()).trees.Count);
        }

        [Test]
        public void OldSave_WithoutGroveBlock_LoadsStandingTrees_AndAllowsChopping()
        {
            // A save from before #232 has no "grove" key: JsonUtility leaves the field default.
            FarmSaveData old = JsonUtility.FromJson<FarmSaveData>("{\"version\":1,\"lastDay\":3}");
            Assert.IsNotNull(old.grove);
            TreeGrove g = Grove(); var axe = new AxeState();
            g.LoadFrom(old.grove, axe, 0f);
            Assert.IsFalse(g.State(0).Felled);
            Assert.AreEqual(0, g.State(0).HitsTaken);
            Assert.IsTrue(g.Chop(0, axe).Landed);
        }

        [Test]
        public void NullGroveBlock_IsTreatedAsOld()
        {
            TreeGrove g = Grove(); var axe = new AxeState();
            g.LoadFrom(null, axe, 100f);
            Assert.IsFalse(g.State(0).Felled);
            Assert.IsTrue(g.Chop(0, axe).Landed);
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
            Assert.AreEqual(TreeTable.OakHitsToFell - 1, g.State(0).HitsTaken);
            Assert.IsTrue(g.State(1).Felled);
            Assert.AreEqual(TreeTable.PineRegrowSec, g.State(1).RegrowRemainingSec, 0.01f);
            Assert.AreEqual(ChopOutcome.Felled, g.Chop(0, axe).Outcome);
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
            Assert.IsTrue(g.Chop(0, axe).Landed);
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
            Assert.IsTrue(g.Chop(0, axe).Landed);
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
