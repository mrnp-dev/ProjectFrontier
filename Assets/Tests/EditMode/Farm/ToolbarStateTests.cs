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

        [TestCase(4), TestCase(-1), TestCase(5), TestCase(99)]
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
            t.Select(4); Assert.AreEqual(0, n);   // slot 4 is the first empty slot (axe took slot 3 in #232)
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

        [TestCase(-5), TestCase(5), TestCase(6), TestCase(500)]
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

        [Test] public void HotbarHasEightToolSlots_FourFilledAndFourEmpty()
        {
            Assert.AreEqual(8, ToolbarState.SlotCount);
            Assert.IsFalse(ToolbarState.IsEmpty(0));
            Assert.IsFalse(ToolbarState.IsEmpty(1));
            Assert.IsFalse(ToolbarState.IsEmpty(2));
            Assert.IsFalse(ToolbarState.IsEmpty(3));   // axe (#232)
            for (int i = 4; i < ToolbarState.SlotCount; i++) Assert.IsTrue(ToolbarState.IsEmpty(i), "slot " + i);
        }

        [TestCase(0, ""), TestCase(1, "hoe"), TestCase(2, "watering can"), TestCase(3, "sickle")]
        public void OldFourSlotSaves_StillLoadTheSameTool(int saved, string expectedTool)
        {
            // Saved value = selected slot + 1 (0 = none); widening 4 -> 8 slots must not change what old saves mean.
            var t = new ToolbarState(); t.LoadSaved(saved);
            Assert.AreEqual(expectedTool, t.SelectedToolId);
        }

        [Test] public void EveryValidSlot_RoundTripsThroughToSavedAndLoadSaved()
        {
            for (int i = 0; i < ToolbarState.SlotCount; i++)
            {
                var a = new ToolbarState();
                bool selected = a.Select(i);
                var b = new ToolbarState(); b.LoadSaved(a.ToSaved());
                Assert.AreEqual(selected, b.HasSelection, "slot " + i);
                if (selected) Assert.AreEqual(i, b.SelectedSlot);
            }
        }

        [TestCase(9), TestCase(100), TestCase(int.MaxValue), TestCase(int.MinValue)]
        public void SavedValuesBeyondTheEightSlots_LoadAsNone(int saved)
        {
            var t = new ToolbarState(); t.LoadSaved(saved);
            Assert.IsFalse(t.HasSelection);
        }

        [Test] public void Slot3_IsTheAxe_AndCanBeSelected()
        {
            var t = new ToolbarState();
            Assert.IsTrue(t.Select(3));
            Assert.AreEqual(ItemCatalog.ToolAxe, t.SelectedToolId);
            var u = new ToolbarState(); u.LoadSaved(4);   // saved = slot + 1
            Assert.AreEqual(ItemCatalog.ToolAxe, u.SelectedToolId);
        }

        [Test] public void FourEmptySlots_CannotBeSelected()
        {
            var t = new ToolbarState();
            for (int i = 4; i < ToolbarState.SlotCount; i++) Assert.IsFalse(t.Select(i), "slot " + i);
            Assert.IsFalse(t.HasSelection);
        }
    }
}
