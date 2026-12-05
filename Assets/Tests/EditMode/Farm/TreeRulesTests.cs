using NUnit.Framework;
using ProjectFrontier.Farm;

namespace ProjectFrontier.Farm.Tests
{
    public class TreeRulesTests
    {
        private static void Fell(TreeState state, TreeDef def)
        {
            for (int i = 0; i < def.HitsToFell; i++)
                TreeRules.Chop(state, def, def.MinToolTier);
        }

        [Test]
        public void Oak_ChopsToFell_OnTheLastHit()
        {
            var state = new TreeState();
            TreeDef def = TreeTable.Oak;

            for (int i = 0; i < def.HitsToFell - 1; i++)
            {
                ChopResult hit = TreeRules.Chop(state, def, def.MinToolTier);
                Assert.AreEqual(ChopOutcome.Hit, hit.Outcome);
                Assert.AreEqual(0, hit.WoodYielded);
            }

            ChopResult felled = TreeRules.Chop(state, def, def.MinToolTier);
            Assert.AreEqual(ChopOutcome.Felled, felled.Outcome);
            Assert.AreEqual(def.WoodYield, felled.WoodYielded);
            Assert.IsTrue(state.Felled);
            Assert.AreEqual(0, state.HitsTaken);
            Assert.AreEqual(def.RegrowSec, state.RegrowRemainingSec);
        }

        [Test]
        public void WeakTool_IsRefused_WithoutRecordingAHit()
        {
            var state = new TreeState();
            TreeDef def = TreeTable.Oak;

            ChopResult result = TreeRules.Chop(state, def, 0);
            Assert.AreEqual(ChopOutcome.ToolTooWeak, result.Outcome);
            Assert.AreEqual(0, result.WoodYielded);
            Assert.AreEqual(0, state.HitsTaken);
            Assert.IsFalse(TreeRules.IsChoppable(state, def, 0));
        }

        [Test]
        public void Pine_Felled_YieldsPineWood_AndSecondChopDoesNothing()
        {
            var state = new TreeState();
            TreeDef def = TreeTable.Pine;

            for (int i = 0; i < def.HitsToFell - 1; i++)
                TreeRules.Chop(state, def, def.MinToolTier);

            ChopResult felled = TreeRules.Chop(state, def, def.MinToolTier);
            Assert.AreEqual(ChopOutcome.Felled, felled.Outcome);
            Assert.AreEqual(def.WoodYield, felled.WoodYielded);

            ChopResult again = TreeRules.Chop(state, def, def.MinToolTier);
            Assert.AreEqual(ChopOutcome.None, again.Outcome);
            Assert.AreEqual(0, again.WoodYielded);
        }

        [Test]
        public void Regrows_AcrossOfflineTime()
        {
            var state = new TreeState();
            TreeDef def = TreeTable.Oak;
            Fell(state, def);

            TreeRules.Advance(state, def, def.RegrowSec - 1f);
            Assert.IsTrue(state.Felled);

            TreeRules.Advance(state, def, 1f);
            Assert.IsFalse(state.Felled);
            Assert.IsTrue(TreeRules.IsChoppable(state, def, def.MinToolTier));
        }

        [Test]
        public void OneAdvance_HandlesSevenDaysOffline()
        {
            var state = new TreeState();
            TreeDef def = TreeTable.Oak;
            Fell(state, def);

            TreeRules.Advance(state, def, 7f * 86400f);
            Assert.IsFalse(state.Felled);
            Assert.AreEqual(0f, state.RegrowRemainingSec);
        }

        [Test]
        public void Advance_ClampsAndSanitizesInput()
        {
            var state = new TreeState();
            TreeDef def = TreeTable.Oak;
            Fell(state, def);
            float before = state.RegrowRemainingSec;

            TreeRules.Advance(state, def, -100f);
            Assert.AreEqual(before, state.RegrowRemainingSec);

            TreeRules.Advance(state, def, float.NaN);
            Assert.AreEqual(before, state.RegrowRemainingSec);
            Assert.IsTrue(state.Felled);

            Assert.DoesNotThrow(() => TreeRules.Advance(state, def, float.MaxValue));
            Assert.IsFalse(state.Felled);
        }

        [Test]
        public void FelledTree_IsNotChoppableUntilRegrown()
        {
            var state = new TreeState();
            TreeDef def = TreeTable.Oak;
            Fell(state, def);

            Assert.IsFalse(TreeRules.IsChoppable(state, def, def.MinToolTier));
            Assert.AreEqual(ChopOutcome.None, TreeRules.Chop(state, def, def.MinToolTier).Outcome);

            TreeRules.Advance(state, def, def.RegrowSec * 0.5f);
            Assert.IsFalse(TreeRules.IsChoppable(state, def, def.MinToolTier));
        }

        [Test]
        public void PartialAdvances_Accumulate()
        {
            var state = new TreeState();
            TreeDef def = TreeTable.Oak;
            Fell(state, def);

            float half = def.RegrowSec / 2f;
            TreeRules.Advance(state, def, half);
            Assert.IsTrue(state.Felled);

            TreeRules.Advance(state, def, half);
            Assert.IsFalse(state.Felled);
        }

        [Test]
        public void NullStateOrDef_IsHandledGracefully()
        {
            var state = new TreeState();
            TreeDef def = TreeTable.Oak;

            ChopResult nullState = TreeRules.Chop(null, def, def.MinToolTier);
            Assert.AreEqual(ChopOutcome.None, nullState.Outcome);
            Assert.AreEqual(0, nullState.WoodYielded);

            ChopResult nullDef = TreeRules.Chop(state, null, 1);
            Assert.AreEqual(ChopOutcome.None, nullDef.Outcome);
            Assert.AreEqual(0, nullDef.WoodYielded);

            Assert.DoesNotThrow(() => TreeRules.Advance(null, def, 10f));
            Assert.DoesNotThrow(() => TreeRules.Advance(state, null, 10f));

            Assert.IsFalse(TreeRules.IsChoppable(null, def, 1));
            Assert.IsFalse(TreeRules.IsChoppable(state, null, 1));
        }

        [Test]
        public void Get_ReturnsKnownTrees_AndNullForUnknown()
        {
            Assert.AreSame(TreeTable.Oak, TreeTable.Get(TreeKind.Oak));
            Assert.AreSame(TreeTable.Pine, TreeTable.Get(TreeKind.Pine));
            Assert.IsNull(TreeTable.Get((TreeKind)99));
            Assert.IsFalse(string.IsNullOrEmpty(TreeTable.Oak.Id));
        }

        [Test]
        public void Advance_DoesNotAllocate()
        {
            var state = new TreeState();
            TreeDef def = TreeTable.Oak;

            // Warm up one-time JIT/static init before measuring.
            TreeRules.Chop(state, def, def.MinToolTier);

            // Keep the tree felled for the whole loop so Advance only does arithmetic.
            state.Felled = true;
            state.RegrowRemainingSec = 1e9f;

            // GC.GetTotalMemory is used instead of GetAllocatedBytesForCurrentThread because the
            // latter always returns 0 on Unity's Mono runtime, so it cannot detect allocations.
            long before = System.GC.GetTotalMemory(false);
            for (int i = 0; i < 100000; i++)
                TreeRules.Advance(state, def, 1f);
            long delta = System.GC.GetTotalMemory(false) - before;

            Assert.Less(delta, 65536L);
        }
    }
}
