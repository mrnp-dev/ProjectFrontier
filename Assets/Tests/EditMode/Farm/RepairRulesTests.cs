using NUnit.Framework;
using ProjectFrontier.Farm;

namespace ProjectFrontier.Farm.Tests
{
    public class RepairRulesTests
    {
        private static GearDef Def(ItemKind kind, int max) => new GearDef { Kind = kind, DurabilityMax = max };

        private static GearInstance Inst(int tier, int durability) => new GearInstance { Tier = tier, Durability = durability };

        [Test] public void RepairCostTable_CountMatchesTierTable()
        {
            Assert.AreEqual(TierTable.Count, RepairCostTable.Count);
        }

        [Test] public void RepairCostTable_CostsArePositiveAndNonDecreasing()
        {
            float previous = 0f;
            for (int tier = 1; tier <= RepairCostTable.Count; tier++)
            {
                float cost = RepairCostTable.CostPerPoint(tier);
                Assert.Greater(cost, 0f, "tier " + tier);
                Assert.GreaterOrEqual(cost, previous, "tier " + tier);
                previous = cost;
            }
        }

        [Test] public void RepairCostTable_ClampsOutOfRangeTiers()
        {
            Assert.AreEqual(RepairCostTable.CostPerPoint(1), RepairCostTable.CostPerPoint(0), "tier 0 clamps to Common");
            Assert.AreEqual(RepairCostTable.CostPerPoint(RepairCostTable.Count), RepairCostTable.CostPerPoint(99), "tier 99 clamps to Legendary");
        }

        [Test] public void Missing_FullItemIsZero()
        {
            Assert.AreEqual(0, RepairRules.Missing(Inst(1, 100), Def(ItemKind.Weapon, 100)));
        }

        [Test] public void Missing_HalfBrokenEqualsHalfMax()
        {
            int max = 100;
            Assert.AreEqual(max / 2, RepairRules.Missing(Inst(1, max / 2), Def(ItemKind.Weapon, max)));
        }

        [Test] public void Missing_NegativeDurabilityCountsAsMaxMissing()
        {
            Assert.AreEqual(100, RepairRules.Missing(Inst(1, -10), Def(ItemKind.Weapon, 100)));
        }

        [Test] public void Missing_NullInputsGiveZero()
        {
            Assert.AreEqual(0, RepairRules.Missing(null, Def(ItemKind.Weapon, 100)));
            Assert.AreEqual(0, RepairRules.Missing(Inst(1, 50), null));
        }

        [Test] public void RepairCost_FullItemIsZero()
        {
            Assert.AreEqual(0, RepairRules.RepairCost(Inst(1, 100), Def(ItemKind.Weapon, 100)));
        }

        [Test] public void RepairCost_RoundsUpMissingTimesRate()
        {
            // Uncommon costs 2.5 per point; 3 missing = 7.5 -> ceil 8.
            Assert.AreEqual(8, RepairRules.RepairCost(Inst(2, 97), Def(ItemKind.Weapon, 100)));
        }

        [Test] public void RepairCost_OneMissingPointOnCommonIsTwo()
        {
            Assert.AreEqual(2, RepairRules.RepairCost(Inst(1, 99), Def(ItemKind.Weapon, 100)));
        }

        [Test] public void RepairCost_UsesInstanceTier()
        {
            GearDef def = Def(ItemKind.Weapon, 100);
            int common = RepairRules.RepairCost(Inst(1, 90), def);
            int legendary = RepairRules.RepairCost(Inst(RepairCostTable.Count, 90), def);
            Assert.Greater(legendary, common);
        }

        [Test] public void RepairCost_NullInputsGiveZero()
        {
            Assert.AreEqual(0, RepairRules.RepairCost(null, Def(ItemKind.Weapon, 100)));
            Assert.AreEqual(0, RepairRules.RepairCost(Inst(1, 50), null));
        }

        [Test] public void CanRepair_FullItemIsFalse()
        {
            Assert.IsFalse(RepairRules.CanRepair(Inst(1, 100), Def(ItemKind.Weapon, 100)));
        }

        [Test] public void CanRepair_BrokenWeaponIsFalse()
        {
            Assert.IsFalse(RepairRules.CanRepair(Inst(1, 0), Def(ItemKind.Weapon, 100)));
        }

        [Test] public void CanRepair_BrokenArmorIsFalse()
        {
            Assert.IsFalse(RepairRules.CanRepair(Inst(1, 0), Def(ItemKind.Armor, 100)));
        }

        [Test] public void CanRepair_BrokenToolIsTrue()
        {
            Assert.IsTrue(RepairRules.CanRepair(Inst(1, 0), Def(ItemKind.Tool, 100)));
        }

        [Test] public void CanRepair_DamagedWeaponIsTrue()
        {
            Assert.IsTrue(RepairRules.CanRepair(Inst(1, 99), Def(ItemKind.Weapon, 100)));
        }

        [Test] public void CanRepair_NullInputsAreFalse()
        {
            Assert.IsFalse(RepairRules.CanRepair(null, Def(ItemKind.Weapon, 100)));
            Assert.IsFalse(RepairRules.CanRepair(Inst(1, 50), null));
        }

        [Test] public void Repair_DamagedItemBecomesMax()
        {
            GearInstance instance = Inst(1, 40);
            GearDef def = Def(ItemKind.Weapon, 100);
            Assert.IsTrue(RepairRules.Repair(instance, def));
            Assert.AreEqual(100, instance.Durability);
        }

        [Test] public void Repair_FullItemIsFalseAndUnchanged()
        {
            GearInstance instance = Inst(1, 100);
            Assert.IsFalse(RepairRules.Repair(instance, Def(ItemKind.Weapon, 100)));
            Assert.AreEqual(100, instance.Durability);
        }

        [Test] public void Repair_BrokenWeaponIsFalseAndStaysZero()
        {
            GearInstance instance = Inst(1, 0);
            Assert.IsFalse(RepairRules.Repair(instance, Def(ItemKind.Weapon, 100)));
            Assert.AreEqual(0, instance.Durability);
        }

        [Test] public void Repair_BrokenToolBecomesMax()
        {
            GearInstance instance = Inst(1, 0);
            GearDef def = Def(ItemKind.Tool, 100);
            Assert.IsTrue(RepairRules.Repair(instance, def));
            Assert.AreEqual(100, instance.Durability);
        }

        [Test] public void Repair_NeverExceedsMax()
        {
            GearInstance instance = Inst(1, 49);
            GearDef def = Def(ItemKind.Weapon, 50);
            Assert.IsTrue(RepairRules.Repair(instance, def));
            Assert.AreEqual(def.DurabilityMax, instance.Durability);
            Assert.LessOrEqual(instance.Durability, def.DurabilityMax);
        }

        [Test] public void WarningLevel_ToolAlwaysNoneEvenAtZero()
        {
            Assert.AreEqual(RepairWarning.None, RepairRules.WarningLevel(Inst(1, 0), Def(ItemKind.Tool, 100)));
        }

        [Test] public void WarningLevel_WeaponAtTwentyPercentIsLow()
        {
            Assert.AreEqual(RepairWarning.Low, RepairRules.WarningLevel(Inst(1, 20), Def(ItemKind.Weapon, 100)));
        }

        [Test] public void WarningLevel_WeaponAboveTwentyPercentIsNone()
        {
            Assert.AreEqual(RepairWarning.None, RepairRules.WarningLevel(Inst(1, 21), Def(ItemKind.Weapon, 100)));
        }

        [Test] public void WarningLevel_WeaponAtFivePercentIsCritical()
        {
            Assert.AreEqual(RepairWarning.Critical, RepairRules.WarningLevel(Inst(1, 5), Def(ItemKind.Weapon, 100)));
        }

        [Test] public void WarningLevel_WeaponAboveFivePercentIsLow()
        {
            Assert.AreEqual(RepairWarning.Low, RepairRules.WarningLevel(Inst(1, 6), Def(ItemKind.Weapon, 100)));
        }

        [Test] public void WarningLevel_WeaponAtZeroIsCritical()
        {
            Assert.AreEqual(RepairWarning.Critical, RepairRules.WarningLevel(Inst(1, 0), Def(ItemKind.Weapon, 100)));
        }

        [Test] public void WarningLevel_FullItemIsNone()
        {
            Assert.AreEqual(RepairWarning.None, RepairRules.WarningLevel(Inst(1, 100), Def(ItemKind.Weapon, 100)));
        }

        [Test] public void WarningLevel_ExactTwentyPercentOnSmallMaxIsLow()
        {
            Assert.AreEqual(RepairWarning.Low, RepairRules.WarningLevel(Inst(1, 8), Def(ItemKind.Weapon, 40)));
        }

        [Test] public void WarningLevel_NullInputsAreNone()
        {
            Assert.AreEqual(RepairWarning.None, RepairRules.WarningLevel(null, Def(ItemKind.Weapon, 100)));
            Assert.AreEqual(RepairWarning.None, RepairRules.WarningLevel(Inst(1, 50), null));
        }

        [Test] public void WarningLevel_ZeroMaxIsNone()
        {
            Assert.AreEqual(RepairWarning.None, RepairRules.WarningLevel(Inst(1, 0), Def(ItemKind.Weapon, 0)));
        }

        [Test] public void RepairRules_DoNotAllocate()
        {
            // GetAllocatedBytesForCurrentThread is always 0 on Unity Mono, so GetTotalMemory is used instead.
            GearDef def = Def(ItemKind.Weapon, 100);
            GearInstance damaged = Inst(1, 40);

            // Warm up the JIT and static initialisers before measuring.
            RepairRules.Missing(damaged, def);
            RepairRules.RepairCost(damaged, def);
            RepairRules.CanRepair(damaged, def);
            RepairRules.WarningLevel(damaged, def);

            long before = System.GC.GetTotalMemory(false);
            for (int i = 0; i < 100000; i++)
            {
                RepairRules.RepairCost(damaged, def);
                RepairRules.CanRepair(damaged, def);
                RepairRules.WarningLevel(damaged, def);
            }
            long delta = System.GC.GetTotalMemory(false) - before;

            Assert.Less(delta, 65536L);
        }
    }
}
