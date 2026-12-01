using NUnit.Framework;
using ProjectFrontier.Farm;

namespace ProjectFrontier.Farm.Tests
{
    public class HintRulesTests
    {
        [Test] public void NewProfile_NothingSeen_FirstIsMove()
        {
            Assert.AreEqual(HintRules.Move, HintRules.NextUnseen(0));
            Assert.IsFalse(HintRules.AllSeen(0));
        }

        [Test] public void MarkSeen_AdvancesInOrder_ThenDone()
        {
            int m = 0;
            for (int i = 0; i < HintRules.Count; i++) { Assert.AreEqual(i, HintRules.NextUnseen(m)); m = HintRules.MarkSeen(m, i); }
            Assert.AreEqual(-1, HintRules.NextUnseen(m));
            Assert.IsTrue(HintRules.AllSeen(m));
        }

        [Test] public void MarkSeen_IsIdempotent_AndIgnoresBadIndex()
        {
            int m = HintRules.MarkSeen(0, 1);
            Assert.AreEqual(m, HintRules.MarkSeen(m, 1));
            Assert.AreEqual(m, HintRules.MarkSeen(m, -1));
            Assert.AreEqual(m, HintRules.MarkSeen(m, 99));
            Assert.IsTrue(HintRules.IsSeen(m, 1));
            Assert.IsFalse(HintRules.IsSeen(m, 0));
        }

        [Test] public void Tips_WrapAndHandleEmpty()
        {
            var t = new[] { "a", "b" };
            Assert.AreEqual("a", HintRules.TipAt(t, 2));
            Assert.AreEqual("b", HintRules.TipAt(t, -1));
            Assert.AreEqual(string.Empty, HintRules.TipAt(null, 0));
            Assert.AreEqual(string.Empty, HintRules.TipAt(new string[0], 3));
        }

        [Test] public void Lists_AreFilled() { Assert.AreEqual(4, HintRules.Count); foreach (var s in HintRules.Hints) Assert.IsNotEmpty(s); Assert.IsNotEmpty(HintRules.Tips); }

        [Test] public void SlotKey_FormatsAndClampsSlot()
        {
            Assert.AreEqual("pf_hints_slot1", HintRules.SlotKey(0));
            Assert.AreEqual("pf_hints_slot1", HintRules.SlotKey(1));
            Assert.AreEqual("pf_hints_slot2", HintRules.SlotKey(2));
            Assert.AreEqual("pf_hints_slot3", HintRules.SlotKey(3));
            Assert.AreEqual("pf_hints_slot1", HintRules.SlotKey(-1));
            Assert.AreEqual("pf_hints_slot3", HintRules.SlotKey(99));
        }
    }
}
