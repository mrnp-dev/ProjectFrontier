using NUnit.Framework;
using ProjectFrontier.TouchInput;
using UnityEngine;

namespace ProjectFrontier.TouchInput.Tests
{
    public class LeftHandLayoutTests
    {
        private static Rect FromLeft(CombatSlot slot, bool leftHand)
        {
            CombatButtonLayout.SlotRect s = CombatButtonLayout.Get(slot);
            float x = LeftHandLayout.CombatLeftEdge(s.Right, s.Width, leftHand);
            return new Rect(x, s.Bottom, s.Width, s.Height);
        }

        private static bool Overlaps(Rect a, Rect b) =>
            a.xMin < b.xMax && b.xMin < a.xMax && a.yMin < b.yMax && b.yMin < a.yMax;

        private static Rect JoystickZone(bool leftHand)
        {
            float xMin = CombatButtonLayout.CanvasWidth * LeftHandLayout.JoystickZoneAnchorMinX(leftHand);
            float xMax = CombatButtonLayout.CanvasWidth * LeftHandLayout.JoystickZoneAnchorMaxX(leftHand);
            return new Rect(xMin, 0f, xMax - xMin, CombatButtonLayout.CanvasHeight * 0.6f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CombatSlots_DoNotOverlap_MeetTouchSize_AndClearTheJoystick(bool leftHand)
        {
            Rect zone = JoystickZone(leftHand);
            for (int i = 0; i < CombatButtonLayout.SlotCount; i++)
            {
                var slot = (CombatSlot)i;
                Rect rect = FromLeft(slot, leftHand);
                Assert.GreaterOrEqual(rect.width, CombatButtonLayout.MinTouchSize, slot + " width");
                if (slot != CombatSlot.Companion)
                    Assert.GreaterOrEqual(rect.height, CombatButtonLayout.MinTouchSize, slot + " height");
                else
                    Assert.GreaterOrEqual(rect.height, 48f, slot + " height");
                Assert.IsFalse(Overlaps(rect, zone), slot + " overlaps the joystick zone");

                for (int j = i + 1; j < CombatButtonLayout.SlotCount; j++)
                {
                    Rect other = FromLeft((CombatSlot)j, leftHand);
                    Assert.IsFalse(Overlaps(rect, other), slot + " overlaps " + (CombatSlot)j);
                }
            }
        }

        [Test]
        public void LeftHandLayout_IsTheExactMirrorOfRightHand()
        {
            for (int i = 0; i < CombatButtonLayout.SlotCount; i++)
            {
                var slot = (CombatSlot)i;
                Rect left = FromLeft(slot, true);
                Rect right = FromLeft(slot, false);
                Assert.AreEqual(CombatButtonLayout.CanvasWidth, left.xMin + right.xMax, 1e-4f, slot + " mirrored x");
                Assert.AreEqual(right.width, left.width, 1e-4f, slot + " width");
                Assert.AreEqual(right.height, left.height, 1e-4f, slot + " height");
                Assert.AreEqual(right.yMin, left.yMin, 1e-4f, slot + " bottom");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Toolbar_StaysInsideCanvas_AboveMinSize_AndClearsTheJoystickRestRing(bool leftHand)
        {
            float ringLeft = leftHand ? CombatButtonLayout.CanvasWidth - ToolbarLayout.JoystickRestLeft - ToolbarLayout.JoystickRestSize : ToolbarLayout.JoystickRestLeft;
            var ring = new Rect(ringLeft, ToolbarLayout.JoystickRestBottom, ToolbarLayout.JoystickRestSize, ToolbarLayout.JoystickRestSize);
            float talkLeft = leftHand ? ToolbarLayout.TalkRightInset : CombatButtonLayout.CanvasWidth - ToolbarLayout.TalkRightInset - ToolbarLayout.TalkWidth;
            var talk = new Rect(talkLeft, ToolbarLayout.TalkBottom, ToolbarLayout.TalkWidth, ToolbarLayout.TalkHeight);
            for (int i = 0; i < ToolbarLayout.ButtonCount; i++)
            {
                float x = ToolbarLayout.ButtonLeft(i, leftHand);
                var rect = new Rect(x, ToolbarLayout.Bottom, ToolbarLayout.ButtonSize, ToolbarLayout.ButtonSize);
                Assert.GreaterOrEqual(rect.xMin, 0f, "button " + i + " left");
                Assert.LessOrEqual(rect.xMax, CombatButtonLayout.CanvasWidth, "button " + i + " right");
                Assert.GreaterOrEqual(rect.width, 76f, "button " + i + " width");
                Assert.IsFalse(Overlaps(rect, ring), "button " + i + " overlaps the joystick rest ring");
                Assert.IsFalse(Overlaps(rect, talk), "button " + i + " overlaps TALK");
                Assert.AreEqual(ToolbarLayout.ButtonLeft(i), ToolbarLayout.ButtonLeft(i, false), 1e-4f,
                    "right-hand button " + i + " is unchanged");
            }
        }

        [Test]
        public void Toolbar_LeftHandStrip_IsTheMirrorOfTheRightHandStrip()
        {
            for (int i = 0; i < ToolbarLayout.ButtonCount; i++)
            {
                float right = ToolbarLayout.ButtonLeft(i, false);
                float left = ToolbarLayout.ButtonLeft(i, true);
                Assert.AreEqual(CombatButtonLayout.CanvasWidth, left + ToolbarLayout.ButtonSize + right, 1e-4f,
                    "button " + i + " mirror");
            }
        }

        [TestCase(512f, 310f)]
        [TestCase(430f, 170f)]
        public void RingAnchoredPosition_LeftModeKeepsTheDistanceFromTheZoneEdge(float zoneWidth, float centreX)
        {
            var centre = new Vector2(centreX, 90f);
            Vector2 right = LeftHandLayout.RingAnchoredPosition(centre, zoneWidth, false);
            Vector2 left = LeftHandLayout.RingAnchoredPosition(centre, zoneWidth, true);

            Assert.AreEqual(centre, right);
            Assert.Less(left.x, 0f);
            Assert.AreEqual(centreX, zoneWidth + left.x, 1e-4f);
            Assert.AreEqual(centre.y, left.y, 1e-4f);
        }

        [Test]
        public void JoystickZone_AnchorsSwapSides_AndTheLeftZoneClearsEveryCombatSlot()
        {
            Assert.AreEqual(0f, LeftHandLayout.JoystickZoneAnchorMinX(false));
            Assert.AreEqual(0.4f, LeftHandLayout.JoystickZoneAnchorMaxX(false));
            Assert.AreEqual(0.6f, LeftHandLayout.JoystickZoneAnchorMinX(true));
            Assert.AreEqual(1f, LeftHandLayout.JoystickZoneAnchorMaxX(true));

            Rect zone = JoystickZone(true);
            for (int i = 0; i < CombatButtonLayout.SlotCount; i++)
            {
                var slot = (CombatSlot)i;
                Assert.IsFalse(Overlaps(FromLeft(slot, true), zone), slot + " overlaps the left-hand joystick zone");
            }
        }
    }
}
