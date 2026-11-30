using NUnit.Framework;
using ProjectFrontier.TouchInput;

namespace ProjectFrontier.TouchInput.Tests
{
    public class CombatButtonLayoutTests
    {
        [Test]
        public void NoSlotsOverlap()
        {
            for (int i = 0; i < CombatButtonLayout.SlotCount; i++)
                for (int j = i + 1; j < CombatButtonLayout.SlotCount; j++)
                    Assert.IsFalse(CombatButtonLayout.Overlaps(CombatButtonLayout.Get((CombatSlot)i), CombatButtonLayout.Get((CombatSlot)j)),
                        (CombatSlot)i + " overlaps " + (CombatSlot)j);
        }

        [Test]
        public void TouchTargets_AreAtLeastMinimum_ExceptTheWideCompanionToggleHeight()
        {
            for (int i = 0; i < CombatButtonLayout.SlotCount; i++)
            {
                var s = CombatButtonLayout.Get((CombatSlot)i);
                Assert.GreaterOrEqual(s.Width, CombatButtonLayout.MinTouchSize, (CombatSlot)i + " width");
                if ((CombatSlot)i != CombatSlot.Companion) Assert.GreaterOrEqual(s.Height, CombatButtonLayout.MinTouchSize, (CombatSlot)i + " height");
            }
            Assert.GreaterOrEqual(CombatButtonLayout.Get(CombatSlot.Companion).Height, 48f);
        }

        [Test]
        public void Cluster_StaysInTheCornerAndOutOfTheJoystickAndView()
        {
            Assert.LessOrEqual(CombatButtonLayout.ClusterHeight(), CombatButtonLayout.CanvasHeight * CombatButtonLayout.MaxClusterHeightFraction);
            // Leftmost edge (measured from the right) must leave the joystick zone (lower-left 40% of width) untouched.
            Assert.LessOrEqual(CombatButtonLayout.ClusterWidth(), CombatButtonLayout.CanvasWidth - CombatButtonLayout.JoystickZoneWidth);
        }

        [Test]
        public void EverySlotIsInsideTheSafeAreaMargin()
        {
            for (int i = 0; i < CombatButtonLayout.SlotCount; i++)
            {
                var s = CombatButtonLayout.Get((CombatSlot)i);
                Assert.GreaterOrEqual(s.Right, CombatButtonLayout.Margin);
                Assert.GreaterOrEqual(s.Bottom, CombatButtonLayout.Margin);
            }
        }

        [Test]
        public void ReservesAttackDodgeAndFourSkillSlots_InAReachableOrder()
        {
            Assert.AreEqual(4, CombatButtonLayout.SkillSlotCount);
            var attack = CombatButtonLayout.Get(CombatSlot.Attack);
            var dodge = CombatButtonLayout.Get(CombatSlot.Dodge);
            Assert.Less(attack.Right, dodge.Right);   // Attack is in the corner, nearest the thumb
            float prev = dodge.Left;
            for (int i = 0; i < 4; i++)
            {
                var s = CombatButtonLayout.Get(CombatButtonLayout.SkillSlot(i));
                Assert.GreaterOrEqual(s.Right, prev);
                prev = s.Left;
            }
            Assert.AreEqual(CombatSlot.Skill4, CombatButtonLayout.SkillSlot(99));
            Assert.AreEqual(CombatSlot.Skill1, CombatButtonLayout.SkillSlot(-3));
        }

        [Test]
        public void InteractSlot_IsAboveTheSkillRow_RightOfCompanion_AndClearOfEverything()
        {
            var t = CombatButtonLayout.Get(CombatSlot.Interact);
            Assert.AreEqual(148f, t.Width); Assert.AreEqual(92f, t.Height);
            Assert.AreEqual(350f, t.Right); Assert.AreEqual(102f, t.Bottom);
            var comp = CombatButtonLayout.Get(CombatSlot.Companion);
            Assert.GreaterOrEqual(t.Right, comp.Left);   // right of the companion toggle, not over it
            for (int i = 0; i < CombatButtonLayout.SlotCount; i++)
            {
                if ((CombatSlot)i == CombatSlot.Interact) continue;
                Assert.IsFalse(CombatButtonLayout.Overlaps(t, CombatButtonLayout.Get((CombatSlot)i)), "interact overlaps " + (CombatSlot)i);
            }
            Assert.AreEqual(76f, CombatButtonLayout.MinTouchSize);
        }
    }
}
