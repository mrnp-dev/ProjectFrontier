using NUnit.Framework;
using ProjectFrontier.Farm;

namespace ProjectFrontier.Farm.Tests
{
    public class ToolbarStateTests
    {
        [Test] public void StartsWithNothingSelected()
        {
            var t = new ToolbarState();
            Assert.IsFalse(t.HasSelection);
            Assert.AreEqual(string.Empty, t.SelectedToolId);
        }

        [Test] public void Select_HoldsTool_AndTapAgainClears()
        {
            var t = new ToolbarState();
            Assert.IsTrue(t.Select(1));
            Assert.AreEqual("watering can", t.SelectedToolId);
            Assert.IsTrue(t.Select(1));
            Assert.IsFalse(t.HasSelection);
        }

        [Test] public void Select_AnotherSlot_ReplacesSelection()
        {
            var t = new ToolbarState();
            t.Select(0); t.Select(2);
            Assert.AreEqual(2, t.SelectedSlot);
        }

        [TestCase(3), TestCase(-1), TestCase(4), TestCase(99)]
        public void EmptyOrInvalidSlot_CannotBeSelected(int slot)
        {
            var t = new ToolbarState();
            t.Select(0);
            Assert.IsFalse(t.Select(slot));
            Assert.AreEqual(0, t.SelectedSlot);
        }

        [Test] public void Changed_FiresOnlyOnRealChange()
        {
            var t = new ToolbarState(); int n = 0; t.Changed += () => n++;
            t.Select(3); Assert.AreEqual(0, n);
            t.Select(0); Assert.AreEqual(1, n);
        }

        [Test] public void SaveRoundTrip_AndOldSaveLoadsNone()
        {
            var t = new ToolbarState(); t.Select(2);
            var u = new ToolbarState(); u.LoadSaved(t.ToSaved());
            Assert.AreEqual(2, u.SelectedSlot);
            var old = new ToolbarState(); old.LoadSaved(0);   // field missing in old saves
            Assert.IsFalse(old.HasSelection);
        }

        [TestCase(-5), TestCase(4), TestCase(5), TestCase(500)]
        public void LoadSaved_ClampsGarbageToNone(int saved)
        {
            var t = new ToolbarState(); t.LoadSaved(saved);
            Assert.IsFalse(t.HasSelection);
        }

        [Test] public void InventorySave_CarriesSelection_AndDefaultsToNone()
        {
            var inv = new InventoryState(seedStarterKit: true);
            inv.Toolbar.Select(1);
            var data = inv.ToSaveData();
            Assert.AreEqual(2, data.selectedToolSlot);
            var inv2 = new InventoryState(seedStarterKit: true);
            inv2.LoadFrom(data);
            Assert.AreEqual(1, inv2.Toolbar.SelectedSlot);
            var inv3 = new InventoryState(seedStarterKit: true);
            inv3.LoadFrom(new InventorySaveData());   // old save without the field
            Assert.IsFalse(inv3.Toolbar.HasSelection);
        }
    }
}
