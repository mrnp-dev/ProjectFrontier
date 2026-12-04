using NUnit.Framework;
using ProjectFrontier.Farm;

namespace ProjectFrontier.Farm.Tests
{
    public class GearRulesTests
    {
        private static GearDef Def(int durabilityMax) => new GearDef { DurabilityMax = durabilityMax };

        private static GearInstance Instance(int durability) => new GearInstance { Durability = durability };

        [Test] public void TierTable_HasFiveRows_WithCommonToLegendaryNames()
        {
            Assert.AreEqual(5, TierTable.Count);
            string[] names = { "Common", "Uncommon", "Rare", "Epic", "Legendary" };
            for (int tier = 1; tier <= TierTable.Count; tier++)
                Assert.AreEqual(names[tier - 1], TierTable.Row(tier).Name);
        }

        [Test] public void TierTable_RowsExposeSkillCounts_AndStatScale()
        {
            int[] counts = { 1, 1, 2, 2, 3 };
            for (int tier = 1; tier <= TierTable.Count; tier++)
            {
                Assert.AreEqual(counts[tier - 1], TierTable.Row(tier).SkillCount);
                Assert.Greater(TierTable.Row(tier).StatScale, 0f);
            }
        }

        [Test] public void TierTable_ClampsOutOfRangeTiers()
        {
            Assert.AreEqual(TierTable.Row(1).Name, TierTable.Row(0).Name);
            Assert.AreEqual(TierTable.Row(1).Name, TierTable.Row(-3).Name);
            Assert.AreEqual(TierTable.Row(TierTable.Count).Name, TierTable.Row(99).Name);
            Assert.AreEqual(TierTable.Row(1).SkillCount, TierTable.Row(-3).SkillCount);
            Assert.AreEqual(TierTable.Row(TierTable.Count).SkillCount, TierTable.Row(99).SkillCount);
        }

        [Test] public void SkillCount_PerTier_MatchesTableAndNeverExceedsHudSlots()
        {
            for (int tier = 1; tier <= TierTable.Count; tier++)
            {
                int count = GearRules.SkillCount(tier);
                Assert.AreEqual(TierTable.Row(tier).SkillCount, count);
                Assert.LessOrEqual(count, TierTable.MaxSkillButtons);
            }
        }

        [Test] public void SkillCount_BadTier_DoesNotThrow_AndClamps()
        {
            Assert.DoesNotThrow(() => GearRules.SkillCount(-99));
            Assert.DoesNotThrow(() => GearRules.SkillCount(999));
            Assert.AreEqual(GearRules.SkillCount(1), GearRules.SkillCount(-99));
            Assert.AreEqual(GearRules.SkillCount(TierTable.Count), GearRules.SkillCount(999));
        }

        [Test] public void ApplyWear_SubtractsAndUpdatesInstance()
        {
            GearInstance instance = Instance(10);
            int result = GearRules.ApplyWear(instance, Def(10), 3);
            Assert.AreEqual(7, result);
            Assert.AreEqual(7, instance.Durability);
        }

        [Test] public void ApplyWear_ClampsAtZero_AndReturnsSameValue()
        {
            GearInstance instance = Instance(4);
            int result = GearRules.ApplyWear(instance, Def(10), 50);
            Assert.AreEqual(0, result);
            Assert.AreEqual(0, instance.Durability);
        }

        [Test] public void ApplyWear_NegativeAmount_DoesNotExceedMax()
        {
            GearInstance instance = Instance(10);
            int result = GearRules.ApplyWear(instance, Def(6), -5);
            Assert.AreEqual(6, result);
            Assert.AreEqual(6, instance.Durability);
        }

        [Test] public void ApplyWear_ZeroAmount_LeavesValueUnchanged()
        {
            GearInstance instance = Instance(6);
            int result = GearRules.ApplyWear(instance, Def(10), 0);
            Assert.AreEqual(6, result);
            Assert.AreEqual(6, instance.Durability);
        }

        [Test] public void ApplyWear_NullInstance_ReturnsZero()
        {
            Assert.AreEqual(0, GearRules.ApplyWear(null, Def(10), 3));
        }

        [Test] public void IsBroken_ZeroAndNegativeTrue_PositiveFalse_NullFalse()
        {
            Assert.IsTrue(GearRules.IsBroken(Instance(0)));
            Assert.IsTrue(GearRules.IsBroken(Instance(-2)));
            Assert.IsFalse(GearRules.IsBroken(Instance(1)));
            Assert.IsFalse(GearRules.IsBroken(null));
        }

        [Test] public void BreaksPermanently_WeaponAndArmorTrue_ToolFalse()
        {
            Assert.IsTrue(GearRules.BreaksPermanently(ItemKind.Weapon));
            Assert.IsTrue(GearRules.BreaksPermanently(ItemKind.Armor));
            Assert.IsFalse(GearRules.BreaksPermanently(ItemKind.Tool));
        }

        [Test] public void Clamp_ClampsTierIntoTableRange()
        {
            GearInstance low = Instance(5);
            low.Tier = 0;
            GearRules.Clamp(low, Def(5));
            Assert.AreEqual(1, low.Tier);

            GearInstance high = Instance(5);
            high.Tier = 9;
            GearRules.Clamp(high, Def(5));
            Assert.AreEqual(TierTable.Count, high.Tier);
        }

        [Test] public void Clamp_ClampsDurabilityToZeroAndMax()
        {
            GearInstance low = Instance(-5);
            GearRules.Clamp(low, Def(10));
            Assert.AreEqual(0, low.Durability);

            GearInstance high = Instance(50);
            GearRules.Clamp(high, Def(10));
            Assert.AreEqual(10, high.Durability);
        }

        [Test] public void Clamp_NullDef_KeepsDurabilityNonNegative()
        {
            GearInstance negative = Instance(-4);
            GearRules.Clamp(negative, null);
            Assert.AreEqual(0, negative.Durability);

            GearInstance positive = Instance(7);
            GearRules.Clamp(positive, null);
            Assert.AreEqual(7, positive.Durability);
        }

        [Test] public void Clamp_NullInstance_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => GearRules.Clamp(null, Def(10)));
            Assert.DoesNotThrow(() => GearRules.Clamp(null, null));
        }

        [Test] public void ArmorMaterialTable_ClothMultipliers()
        {
            ArmorMaterialTable.ArmorMaterialRow row = ArmorMaterialTable.Get(ArmorMaterial.Cloth);
            Assert.AreEqual(0.8f, row.Durability, 1e-5f);
            Assert.AreEqual(1.00f, row.Attack, 1e-5f);
            Assert.AreEqual(1.20f, row.SkillOutput, 1e-5f);
        }

        [Test] public void ArmorMaterialTable_LeatherMultipliers()
        {
            ArmorMaterialTable.ArmorMaterialRow row = ArmorMaterialTable.Get(ArmorMaterial.Leather);
            Assert.AreEqual(1.0f, row.Durability, 1e-5f);
            Assert.AreEqual(1.05f, row.Attack, 1e-5f);
            Assert.AreEqual(1.00f, row.SkillOutput, 1e-5f);
        }

        [Test] public void ArmorMaterialTable_MetalMultipliers()
        {
            ArmorMaterialTable.ArmorMaterialRow row = ArmorMaterialTable.Get(ArmorMaterial.Metal);
            Assert.AreEqual(1.3f, row.Durability, 1e-5f);
            Assert.AreEqual(0.95f, row.Attack, 1e-5f);
            Assert.AreEqual(0.90f, row.SkillOutput, 1e-5f);
        }

        [Test] public void ArmorMaterialTable_UnknownMaterial_FallsBackToLeather()
        {
            ArmorMaterialTable.ArmorMaterialRow leather = ArmorMaterialTable.Get(ArmorMaterial.Leather);
            ArmorMaterialTable.ArmorMaterialRow unknown = ArmorMaterialTable.Get((ArmorMaterial)99);
            Assert.AreEqual(leather.Durability, unknown.Durability, 1e-5f);
            Assert.AreEqual(leather.Attack, unknown.Attack, 1e-5f);
            Assert.AreEqual(leather.SkillOutput, unknown.SkillOutput, 1e-5f);
        }
    }
}
