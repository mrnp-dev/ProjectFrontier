using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using ProjectFrontier.Farm;

namespace ProjectFrontier.Farm.Tests
{
    public class RepairServiceTests
    {
        // Real GearDefs entries: Rusty Blade (weapon_forge_0) and Padded Vest (armor_forge_0).
        private const string WeaponId = "weapon_forge_0";
        private const string ArmorId = "armor_forge_0";

        // GearDefs has no tool entry yet, so the tool cases register a synthetic Tool def for the fixture.
        private const string ToolId = "tool_test_hoe";
        private const string UnknownId = "not_a_real_def";

        private static readonly FieldInfo ByIdField =
            typeof(GearDefs).GetField("ById", BindingFlags.NonPublic | BindingFlags.Static);

        [OneTimeSetUp]
        public void RegisterToolDef()
        {
            var byId = (Dictionary<string, GearDef>)ByIdField.GetValue(null);
            byId[ToolId] = new GearDef
            {
                Id = ToolId,
                Kind = ItemKind.Tool,
                Name = "Test Hoe",
                DurabilityMax = GearDefs.PlaceholderDurabilityMax
            };
        }

        [OneTimeTearDown]
        public void UnregisterToolDef()
        {
            var byId = (Dictionary<string, GearDef>)ByIdField.GetValue(null);
            byId.Remove(ToolId);
        }

        private static GearInstance Piece(string defId, int tier, int durability)
            => new GearInstance { DefId = defId, Tier = tier, Durability = durability };

        private static GearDef Def(string defId) => GearDefs.Get(defId);

        [Test]
        public void Quote_DamagedWeapon_CostMatchesRepairRules()
        {
            GearInstance gear = Piece(WeaponId, 1, 50);
            GearDef def = Def(WeaponId);

            RepairQuote quote = RepairService.Quote(gear, 1000);

            Assert.AreEqual(RepairRules.RepairCost(gear, def), quote.Cost);
            Assert.AreEqual(RepairRefusal.None, quote.Refusal);
            Assert.IsTrue(quote.Ok);
            Assert.IsTrue(quote.CanRepair);
            Assert.IsTrue(quote.CanAfford);
        }

        [Test]
        public void Quote_FullItem_NotDamagedWithZeroCost()
        {
            GearInstance gear = Piece(WeaponId, 1, GearDefs.PlaceholderDurabilityMax);

            RepairQuote quote = RepairService.Quote(gear, 1000);

            Assert.AreEqual(RepairRefusal.NotDamaged, quote.Refusal);
            Assert.AreEqual(0, quote.Cost);
            Assert.IsFalse(quote.Ok);
        }

        [Test]
        public void Quote_NullGear_NoItemZeroCost()
        {
            RepairQuote quote = RepairService.Quote(null, 100);

            Assert.AreEqual(RepairRefusal.NoItem, quote.Refusal);
            Assert.AreEqual(0, quote.Cost);
            Assert.IsFalse(quote.Ok);
            Assert.IsFalse(quote.CanRepair);
        }

        [Test]
        public void Quote_UnknownDefId_NoItem()
        {
            RepairQuote quote = RepairService.Quote(Piece(UnknownId, 1, 50), 1000);

            Assert.AreEqual(RepairRefusal.NoItem, quote.Refusal);
            Assert.AreEqual(0, quote.Cost);
            Assert.IsFalse(quote.Ok);
        }

        [Test]
        public void Quote_BrokenWeapon_BrokenNotRepairable()
        {
            GearInstance gear = Piece(WeaponId, 1, 0);

            RepairQuote quote = RepairService.Quote(gear, 1000);

            Assert.AreEqual(RepairRefusal.Broken, quote.Refusal);
            Assert.IsFalse(quote.CanRepair);
            Assert.AreEqual(0, quote.Cost);
            Assert.IsFalse(quote.Ok);
        }

        [Test]
        public void Quote_BrokenArmor_BrokenNotRepairable()
        {
            GearInstance gear = Piece(ArmorId, 1, 0);

            RepairQuote quote = RepairService.Quote(gear, 1000);

            Assert.AreEqual(RepairRefusal.Broken, quote.Refusal);
            Assert.IsFalse(quote.CanRepair);
            Assert.AreEqual(0, quote.Cost);
            Assert.IsFalse(quote.Ok);
        }

        [Test]
        public void Quote_BrokenTool_StillRepairable()
        {
            GearInstance gear = Piece(ToolId, 1, 0);
            GearDef def = Def(ToolId);

            RepairQuote quote = RepairService.Quote(gear, 1000);

            Assert.AreEqual(RepairRefusal.None, quote.Refusal);
            Assert.IsTrue(quote.Ok);
            Assert.IsTrue(quote.CanRepair);
            Assert.Greater(quote.Cost, 0);
            Assert.AreEqual(RepairRules.RepairCost(gear, def), quote.Cost);
        }

        [Test]
        public void Quote_NotEnoughGold()
        {
            GearInstance gear = Piece(WeaponId, 1, 50);
            int cost = RepairRules.RepairCost(gear, Def(WeaponId));

            RepairQuote quote = RepairService.Quote(gear, cost - 1);

            Assert.AreEqual(RepairRefusal.NotEnoughGold, quote.Refusal);
            Assert.IsFalse(quote.CanAfford);
            Assert.Greater(quote.Cost, cost - 1);
            Assert.IsFalse(quote.Ok);
        }

        [Test]
        public void Quote_ExactlyEnoughGold_IsOk()
        {
            GearInstance gear = Piece(WeaponId, 1, 50);
            int cost = RepairRules.RepairCost(gear, Def(WeaponId));

            RepairQuote quote = RepairService.Quote(gear, cost);

            Assert.IsTrue(quote.CanAfford);
            Assert.IsTrue(quote.Ok);
            Assert.AreEqual(cost, quote.Cost);
        }

        [Test]
        public void Quote_NegativeGold_TreatedAsZero()
        {
            GearInstance gear = Piece(WeaponId, 1, 50);

            RepairQuote quote = RepairService.Quote(gear, -25);

            Assert.IsFalse(quote.CanAfford);
            Assert.AreEqual(RepairRefusal.NotEnoughGold, quote.Refusal);
            Assert.IsFalse(quote.Ok);
        }

        [Test]
        public void Repair_Success_DeductsCostAndRestoresDurability()
        {
            GearInstance gear = Piece(WeaponId, 1, 50);
            GearDef def = Def(WeaponId);
            int cost = RepairRules.RepairCost(gear, def);
            int gold = 1000;

            RepairRefusal result = RepairService.Repair(gear, ref gold);

            Assert.AreEqual(RepairRefusal.None, result);
            Assert.AreEqual(1000 - cost, gold);
            Assert.AreEqual(def.DurabilityMax, gear.Durability);
        }

        [Test]
        public void Repair_DeductsExactlyOnce_SecondCallNotDamaged()
        {
            GearInstance gear = Piece(WeaponId, 1, 50);
            int gold = 1000;
            RepairService.Repair(gear, ref gold);
            int afterFirst = gold;

            RepairRefusal second = RepairService.Repair(gear, ref gold);

            Assert.AreEqual(RepairRefusal.NotDamaged, second);
            Assert.AreEqual(afterFirst, gold);
        }

        [Test]
        public void Repair_BrokenWeapon_RefusedAndUnchanged()
        {
            GearInstance gear = Piece(WeaponId, 1, 0);
            int gold = 1000;

            RepairRefusal result = RepairService.Repair(gear, ref gold);

            Assert.AreEqual(RepairRefusal.Broken, result);
            Assert.AreEqual(0, gear.Durability);
            Assert.AreEqual(1000, gold);
        }

        [Test]
        public void Repair_BrokenArmor_RefusedAndUnchanged()
        {
            GearInstance gear = Piece(ArmorId, 1, 0);
            int gold = 1000;

            RepairRefusal result = RepairService.Repair(gear, ref gold);

            Assert.AreEqual(RepairRefusal.Broken, result);
            Assert.AreEqual(0, gear.Durability);
            Assert.AreEqual(1000, gold);
        }

        [Test]
        public void Repair_NotEnoughGold_RefusedAndUnchanged()
        {
            GearInstance gear = Piece(WeaponId, 1, 50);
            int cost = RepairRules.RepairCost(gear, Def(WeaponId));
            int gold = cost - 1;

            RepairRefusal result = RepairService.Repair(gear, ref gold);

            Assert.AreEqual(RepairRefusal.NotEnoughGold, result);
            Assert.AreEqual(50, gear.Durability);
            Assert.AreEqual(cost - 1, gold);
        }

        [Test]
        public void Repair_NullGear_NoItemAndNoThrow()
        {
            int gold = 100;

            RepairRefusal result = RepairService.Repair(null, ref gold);

            Assert.AreEqual(RepairRefusal.NoItem, result);
            Assert.AreEqual(100, gold);
        }

        [Test]
        public void Repair_FullItem_NotDamagedAndUnchanged()
        {
            GearInstance gear = Piece(WeaponId, 1, GearDefs.PlaceholderDurabilityMax);
            int gold = 100;

            RepairRefusal result = RepairService.Repair(gear, ref gold);

            Assert.AreEqual(RepairRefusal.NotDamaged, result);
            Assert.AreEqual(100, gold);
            Assert.AreEqual(GearDefs.PlaceholderDurabilityMax, gear.Durability);
        }

        [Test]
        public void Repair_ToolAtZero_RestoredAndCharged()
        {
            GearInstance gear = Piece(ToolId, 1, 0);
            GearDef def = Def(ToolId);
            int cost = RepairRules.RepairCost(gear, def);
            int gold = 1000;

            RepairRefusal result = RepairService.Repair(gear, ref gold);

            Assert.AreEqual(RepairRefusal.None, result);
            Assert.AreEqual(def.DurabilityMax, gear.Durability);
            Assert.AreEqual(1000 - cost, gold);
        }

        [Test]
        public void Repair_LowGoldNeverGoesNegative()
        {
            GearInstance gear = Piece(WeaponId, 1, 50);
            int gold = 10;
            for (int i = 0; i < 10; i++)
            {
                RepairService.Repair(gear, ref gold);
                Assert.GreaterOrEqual(gold, 0);
            }
            Assert.AreEqual(10, gold);

            GearInstance exact = Piece(WeaponId, 1, 50);
            int exactGold = RepairRules.RepairCost(exact, Def(WeaponId));
            RepairService.Repair(exact, ref exactGold);
            for (int i = 0; i < 10; i++)
            {
                RepairService.Repair(exact, ref exactGold);
                Assert.GreaterOrEqual(exactGold, 0);
            }
            Assert.AreEqual(0, exactGold);
        }

        [Test]
        public void Repair_DurabilityNeverAboveMax()
        {
            GearInstance gear = Piece(WeaponId, 1, 50);
            GearDef def = Def(WeaponId);
            int gold = 1000;

            RepairService.Repair(gear, ref gold);

            Assert.AreEqual(def.DurabilityMax, gear.Durability);
            Assert.LessOrEqual(gear.Durability, def.DurabilityMax);
        }

        [Test]
        public void Repair_ExactGoldLeavesZero()
        {
            GearInstance gear = Piece(WeaponId, 1, 50);
            int gold = RepairRules.RepairCost(gear, Def(WeaponId));

            RepairRefusal result = RepairService.Repair(gear, ref gold);

            Assert.AreEqual(RepairRefusal.None, result);
            Assert.AreEqual(0, gold);
        }

        [Test]
        public void Repair_UnknownDef_NoItemAndNoChange()
        {
            GearInstance gear = Piece(UnknownId, 1, 50);
            int gold = 100;

            RepairRefusal result = RepairService.Repair(gear, ref gold);

            Assert.AreEqual(RepairRefusal.NoItem, result);
            Assert.AreEqual(50, gear.Durability);
            Assert.AreEqual(100, gold);
        }

        [Test]
        public void QuoteText_ContainsNameAndCost()
        {
            GearInstance gear = Piece(WeaponId, 1, 50);
            GearDef def = Def(WeaponId);
            int cost = RepairRules.RepairCost(gear, def);

            string text = RepairServiceText.QuoteText(gear);

            Assert.That(text, Does.Contain(def.Name));
            Assert.That(text, Does.EndWith(cost + "G"));
        }

        [Test]
        public void QuoteText_NullGear_NothingToFix()
        {
            Assert.AreEqual("Repair: nothing to fix", RepairServiceText.QuoteText(null));
        }

        [Test]
        public void QuoteText_UnknownDef_UsesItemFallback()
        {
            string text = RepairServiceText.QuoteText(Piece(UnknownId, 1, 50));

            Assert.AreEqual("Repair Item: 0G", text);
        }

        [Test]
        public void RefusalText_EachNonNoneRefusalIsNonEmpty()
        {
            RepairRefusal[] refusals =
            {
                RepairRefusal.NoItem,
                RepairRefusal.Broken,
                RepairRefusal.NotDamaged,
                RepairRefusal.NotEnoughGold
            };

            for (int i = 0; i < refusals.Length; i++)
                Assert.IsNotEmpty(RepairServiceText.RefusalText(refusals[i]));
        }

        [Test]
        public void RefusalText_NoneIsEmpty()
        {
            Assert.AreEqual("", RepairServiceText.RefusalText(RepairRefusal.None));
        }

        [Test]
        public void Quote_DoesNotAllocate()
        {
            GearInstance gear = Piece(WeaponId, 1, 50);
            for (int i = 0; i < 1000; i++) RepairService.Quote(gear, 1000);

            // GetAllocatedBytesForCurrentThread reports 0 on Unity Mono, so GetTotalMemory is used.
            // RepairQuote is a struct and Quote performs no allocations, so this should pass.
            long before = System.GC.GetTotalMemory(false);
            for (int i = 0; i < 100000; i++) RepairService.Quote(gear, 1000);
            long delta = System.GC.GetTotalMemory(false) - before;

            Assert.Less(delta, 65536L);
        }
    }
}
