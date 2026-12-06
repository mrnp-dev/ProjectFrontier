using System.Collections.Generic;
using NUnit.Framework;

namespace ProjectFrontier.Farm.Tests
{
    /// <summary>Bram's repair panel rows and the confirm path (#236). Prices come from the merged RepairService, not hard-coded.</summary>
    public class RepairPanelModelTests
    {
        private static InventoryState NewInv(int gold)
        {
            var inv = new InventoryState(seedStarterKit: true);
            int diff = gold - inv.Gold;
            if (diff > 0) inv.AddGold(diff);
            else if (diff < 0) inv.TrySpendGold(-diff);
            return inv;
        }

        private static GearInstance Weapon(InventoryState inv) => inv.GetEquippedGear(GearSlot.Weapon);

        private static List<RepairRow> Rows(InventoryState inv)
        {
            var rows = new List<RepairRow>();
            RepairPanelModel.Build(inv.Gear, inv.Gold, rows);
            return rows;
        }

        [Test]
        public void StarterGear_AtFullDurability_ListsNothing()
        {
            Assert.AreEqual(0, Rows(NewInv(500)).Count);
        }

        [Test]
        public void NullGear_ListsNothing()
        {
            var rows = new List<RepairRow> { new RepairRow() };
            RepairPanelModel.Build(null, 100, rows);
            Assert.AreEqual(0, rows.Count);
        }

        [Test]
        public void DamagedWeapon_IsListed_WithQuoteTextAndPriceOnTheButton()
        {
            InventoryState inv = NewInv(1000);
            GearInstance w = Weapon(inv);
            w.Durability = 40;
            List<RepairRow> rows = Rows(inv);
            Assert.AreEqual(1, rows.Count);
            RepairQuote q = RepairService.Quote(w, inv.Gold);
            Assert.IsTrue(rows[0].CanConfirm);
            Assert.AreEqual(RepairRefusal.None, rows[0].Refusal);
            Assert.AreEqual(RepairServiceText.QuoteText(w), rows[0].Detail);
            StringAssert.Contains(q.Cost + "G", rows[0].ButtonLabel);
            StringAssert.Contains("40/", rows[0].Title);
        }

        [Test]
        public void BrokenWeapon_IsListed_ButRefused_AndNeverShowsAZeroGPrice()
        {
            InventoryState inv = NewInv(1000);
            GearInstance w = Weapon(inv);
            w.Durability = 0;
            List<RepairRow> rows = Rows(inv);
            Assert.AreEqual(1, rows.Count);
            Assert.IsFalse(rows[0].CanConfirm);
            Assert.AreEqual(RepairRefusal.Broken, rows[0].Refusal);
            Assert.AreEqual(RepairServiceText.RefusalText(RepairRefusal.Broken), rows[0].Detail);
            StringAssert.DoesNotContain("0G", rows[0].Detail);
        }

        [Test]
        public void NotEnoughGold_IsRefused_WithRefusalText_AndNothingChanges()
        {
            InventoryState inv = NewInv(0);
            GearInstance w = Weapon(inv);
            w.Durability = 10;
            List<RepairRow> rows = Rows(inv);
            Assert.AreEqual(1, rows.Count);
            Assert.IsFalse(rows[0].CanConfirm);
            Assert.AreEqual(RepairRefusal.NotEnoughGold, rows[0].Refusal);
            Assert.AreEqual(RepairServiceText.RefusalText(RepairRefusal.NotEnoughGold), rows[0].Detail);
            Assert.AreEqual(RepairRefusal.NotEnoughGold, inv.RepairGear(w));
            Assert.AreEqual(10, w.Durability);
            Assert.AreEqual(0, inv.Gold);
        }

        [Test]
        public void MakeRow_OnAFullItem_ShowsNotDamagedRefusal_NotAZeroGQuote()
        {
            InventoryState inv = NewInv(100);
            GearInstance w = Weapon(inv);
            RepairRow row = RepairPanelModel.MakeRow(w, GearDefs.Get(w.DefId), inv.Gold);
            Assert.IsFalse(row.CanConfirm);
            Assert.AreEqual(RepairRefusal.NotDamaged, row.Refusal);
            Assert.AreEqual(RepairServiceText.RefusalText(RepairRefusal.NotDamaged), row.Detail);
        }

        [Test]
        public void Confirm_RepairsOnce_DeductsQuotedGoldOnce_AndTheListRefreshes()
        {
            InventoryState inv = NewInv(1000);
            GearInstance w = Weapon(inv);
            w.Durability = 30;
            int cost = RepairService.Quote(w, inv.Gold).Cost;
            Assert.Greater(cost, 0);
            int changed = 0;
            inv.Changed += () => changed++;

            Assert.AreEqual(RepairRefusal.None, inv.RepairGear(w));
            Assert.AreEqual(GearDefs.Get(w.DefId).DurabilityMax, w.Durability);
            Assert.AreEqual(1000 - cost, inv.Gold);
            Assert.AreEqual(1, changed);
            Assert.AreEqual(0, Rows(inv).Count);

            // A second confirm (double tap) is refused and costs nothing.
            Assert.AreEqual(RepairRefusal.NotDamaged, inv.RepairGear(w));
            Assert.AreEqual(1000 - cost, inv.Gold);
            Assert.AreEqual(1, changed);
        }

        [Test]
        public void Refused_Repair_DoesNotFireChanged()
        {
            InventoryState inv = NewInv(1000);
            GearInstance w = Weapon(inv);
            w.Durability = 0;
            int changed = 0;
            inv.Changed += () => changed++;
            Assert.AreEqual(RepairRefusal.Broken, inv.RepairGear(w));
            Assert.AreEqual(0, changed);
            Assert.AreEqual(1000, inv.Gold);
        }

        [Test]
        public void GearNotOwnedByTheInventory_IsRefusedAsNoItem()
        {
            InventoryState inv = NewInv(1000);
            var stranger = new GearInstance { DefId = Weapon(inv).DefId, Durability = 5 };
            Assert.AreEqual(RepairRefusal.NoItem, inv.RepairGear(stranger));
            Assert.AreEqual(RepairRefusal.NoItem, inv.RepairGear(null));
            Assert.AreEqual(5, stranger.Durability);
            Assert.AreEqual(1000, inv.Gold);
        }

        [Test]
        public void Build_ClearsPreviousRows_AndListsWeaponAndArmor()
        {
            InventoryState inv = NewInv(1000);
            Weapon(inv).Durability = 50;
            inv.GetEquippedGear(GearSlot.Armor).Durability = 20;
            var rows = new List<RepairRow>();
            RepairPanelModel.Build(inv.Gear, inv.Gold, rows);
            Assert.AreEqual(2, rows.Count);
            RepairPanelModel.Build(inv.Gear, inv.Gold, rows);
            Assert.AreEqual(2, rows.Count);
        }
    }
}
