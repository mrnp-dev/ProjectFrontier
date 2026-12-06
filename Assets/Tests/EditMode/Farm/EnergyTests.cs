using NUnit.Framework;
using ProjectFrontier.Farm;
using UnityEngine;

namespace ProjectFrontier.Farm.Tests
{
    public class EnergyTests
    {
        [Test]
        public void Costs_FarmingAndSwingCost_WalkingAndTalkingAreFree()
        {
            foreach (EnergyAction a in System.Enum.GetValues(typeof(EnergyAction)))
                Assert.Greater(EnergyRules.Cost(a), 0);
            Assert.Less(EnergyRules.Cost(EnergyAction.CombatSwing), EnergyRules.Cost(EnergyAction.Till) + 1);   // combat stays small
        }

        [Test]
        public void Spend_FloorsAtZero_AndNeverBlocks()
        {
            var e = new EnergyState();
            for (int i = 0; i < 500; i++) e.Spend(EnergyAction.Harvest);
            Assert.AreEqual(0, e.Current);
            Assert.IsTrue(e.IsTired);
            e.Spend(EnergyAction.Till);   // still allowed, no throw, stays 0
            Assert.AreEqual(0, e.Current);
        }

        [Test]
        public void Chop_CostsTwoEnergy_MatchingTillAndHarvest()
        {
            Assert.AreEqual(2, EnergyRules.Cost(EnergyAction.Chop));
            Assert.AreEqual(EnergyRules.Cost(EnergyAction.Till), EnergyRules.Cost(EnergyAction.Chop));
            Assert.AreEqual(EnergyRules.Cost(EnergyAction.Harvest), EnergyRules.Cost(EnergyAction.Chop));

            var e = new EnergyState();
            e.Spend(EnergyAction.Chop);
            Assert.AreEqual(EnergyRules.MaxEnergy - 2, e.Current);
        }

        [Test]
        public void Chop_NeverBlocksAtZeroEnergy()
        {
            var e = new EnergyState();
            e.LoadFrom(0);
            Assert.AreEqual(0, EnergyRules.AfterSpend(0, EnergyAction.Chop));
            e.Spend(EnergyAction.Chop);
            Assert.AreEqual(0, e.Current);
            Assert.IsTrue(e.IsTired);

            var grove = new TreeGrove(new[] { new TreeSpot(TreeKind.Oak, 0f, 0f) });
            GroveChop chop = grove.Chop(0, new AxeState());
            Assert.IsTrue(chop.Landed);
        }

        [Test]
        public void BecameTired_FiresOnceOnTheDropToZero()
        {
            var e = new EnergyState();
            int fired = 0; e.BecameTired += () => fired++;
            e.LoadFrom(3);
            e.Spend(EnergyAction.Till);   // 3 -> 1
            Assert.AreEqual(0, fired);
            e.Spend(EnergyAction.Till);   // 1 -> 0
            e.Spend(EnergyAction.Till);   // already 0
            Assert.AreEqual(1, fired);
            e.Restore(10); e.LoadFrom(1); e.Spend(EnergyAction.Plant);
            Assert.AreEqual(2, fired);
        }

        [Test]
        public void TiredIsSlower_NotStopped()
        {
            Assert.AreEqual(1f, EnergyRules.SpeedMultiplier(1));
            float tired = EnergyRules.SpeedMultiplier(0);
            Assert.Less(tired, 1f);
            Assert.Greater(tired, 0.5f);
        }

        [Test]
        public void SleepRestoresFully_FoodRestoresAPortion_CappedAtMax()
        {
            var e = new EnergyState();
            e.LoadFrom(0);
            e.Restore(EnergyRules.FoodRestore(ItemCategory.Herb));
            Assert.AreEqual(EnergyRules.CropRestore, e.Current);
            Assert.Less(e.Current, EnergyRules.MaxEnergy);
            Assert.AreEqual(0, EnergyRules.FoodRestore(ItemCategory.Seed));
            e.RestoreFull();
            Assert.AreEqual(EnergyRules.MaxEnergy, e.Current);
            e.Restore(50);
            Assert.AreEqual(EnergyRules.MaxEnergy, e.Current);
        }

        [Test]
        public void Save_RoundTrips_AndOldSavesLoadFull()
        {
            var d = new FarmSaveData { energy = 37 };
            var back = JsonUtility.FromJson<FarmSaveData>(JsonUtility.ToJson(d));
            var e = new EnergyState(); e.LoadFrom(back.energy);
            Assert.AreEqual(37, e.Current);

            var old = JsonUtility.FromJson<FarmSaveData>("{\"version\":4,\"lastDay\":21}");   // no energy field
            e.LoadFrom(old.energy);
            Assert.AreEqual(EnergyRules.MaxEnergy, e.Current);

            e.LoadFrom(9999); Assert.AreEqual(EnergyRules.MaxEnergy, e.Current);   // corrupt high clamps
            e.LoadFrom(0); Assert.AreEqual(0, e.Current);                          // a real zero stays zero
        }

        [Test]
        public void BarMath_FillFraction_ClampsAndHandlesZeroMax()
        {
            Assert.AreEqual(0.5f, EnergyBarMath.FillFraction(50, 100), 1e-6f);
            Assert.AreEqual(0f, EnergyBarMath.FillFraction(-10, 100), 1e-6f);
            Assert.AreEqual(1f, EnergyBarMath.FillFraction(250, 100), 1e-6f);
            Assert.AreEqual(0f, EnergyBarMath.FillFraction(50, 0), 1e-6f);
        }

        [Test]
        public void BarMath_FillWidth_ScalesAndClamps()
        {
            Assert.AreEqual(30f, EnergyBarMath.FillWidth(60f, 0.5f), 1e-4f);
            Assert.AreEqual(60f, EnergyBarMath.FillWidth(60f, 2f), 1e-4f);
            Assert.AreEqual(0f, EnergyBarMath.FillWidth(60f, -1f), 1e-4f);
        }

        [Test]
        public void BarMath_FillColor_TiredGreyLowAmberOtherwiseGreen()
        {
            Assert.AreEqual(new Color(0.6f, 0.6f, 0.6f), EnergyBarMath.FillColor(true, 0.9f));
            Assert.AreEqual(new Color(0.95f, 0.75f, 0.3f), EnergyBarMath.FillColor(false, 0.2f));
            Assert.AreEqual(new Color(0.45f, 0.85f, 0.4f), EnergyBarMath.FillColor(false, 0.25f));
        }
    }
}
