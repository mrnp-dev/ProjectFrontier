using NUnit.Framework;

namespace ProjectFrontier.Combat.Tests
{
    public class FloorScalingTests
    {
        [Test]
        public void ForFloor_FloorOne_IsOnePointFive()
        {
            Assert.AreEqual(1.5f, FloorScaling.ForFloor(1));
        }

        [Test]
        public void ForFloor_FloorThree_IsTwo()
        {
            Assert.AreEqual(2f, FloorScaling.ForFloor(3));
        }

        [Test]
        public void ForFloor_FloorTwo_IsBetweenFloorOneAndFloorThree()
        {
            float two = FloorScaling.ForFloor(2);
            Assert.Greater(two, FloorScaling.ForFloor(1));
            Assert.Less(two, FloorScaling.ForFloor(3));
        }

        [Test]
        public void BossMultiplier_IsTwo_AndVolleyScalesToTwenty()
        {
            Assert.AreEqual(2f, FloorScaling.BossMultiplier);
            Assert.AreEqual(20, FloorScaling.Scale(10, FloorScaling.BossMultiplier));
        }

        [Test]
        public void Scale_RoundsHalvesAwayFromZero()
        {
            Assert.AreEqual(8, FloorScaling.Scale(5, 1.5f), "7.5 rounds away from zero");
        }

        [Test]
        public void Scale_NeverDropsBelowOne()
        {
            Assert.AreEqual(1, FloorScaling.Scale(1, 0.1f));
        }

        [Test]
        public void BrainReset_Scaled_AppliesMaxHpAndDamage()
        {
            var b = new EnemyBrain();
            b.Reset(EnemyRoster.Mossling, 1.5f, 1.5f);
            Assert.AreEqual(45, b.MaxHp);
            Assert.AreEqual(12, b.Damage);
        }

        [Test]
        public void BrainReset_Default_KeepsDefValues()
        {
            var b = new EnemyBrain();
            b.Reset(EnemyRoster.Mossling);
            Assert.AreEqual(30, b.MaxHp);
            Assert.AreEqual(8, b.Damage);
        }

        [Test]
        public void BrainReset_HpFraction_IsOne()
        {
            var b = new EnemyBrain();
            b.Reset(EnemyRoster.Mossling, 1.5f, 1.5f);
            Assert.AreEqual(1f, b.HpFraction);
        }
    }
}
