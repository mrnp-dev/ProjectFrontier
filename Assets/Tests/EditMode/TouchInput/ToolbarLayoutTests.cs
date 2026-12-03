using NUnit.Framework;
using ProjectFrontier.TouchInput;

namespace ProjectFrontier.TouchInput.Tests
{
    public class ToolbarLayoutTests
    {
        [Test]
        public void Toolbar_IsInsideTheCanvas_AndSitsBelowTheJoystickRestRing()
        {
            // 9 cells of >= 84 px cannot fit right of the 40% touch zone (#197 step 5), so the hotbar is bottom-centred and
            // sits under the floating stick's rest ring (cells keep winning raycasts as later siblings of the zone).
            Assert.GreaterOrEqual(ToolbarLayout.Left, 0f);
            Assert.LessOrEqual(ToolbarLayout.Right, CombatButtonLayout.CanvasWidth);
            Assert.LessOrEqual(ToolbarLayout.Bottom + ToolbarLayout.ButtonSize + ToolbarLayout.TrayPad, ToolbarLayout.JoystickRestBottom);
            Assert.Less(ToolbarLayout.Right, CombatButtonLayout.CanvasWidth - ToolbarLayout.TalkRightInset - ToolbarLayout.TalkWidth);
        }

        [Test]
        public void Hotbar_HasEightToolSlotsPlusBag()
        {
            Assert.AreEqual(9, ToolbarLayout.ButtonCount);
            Assert.GreaterOrEqual(ToolbarLayout.ButtonSize, 84f);
        }

        [TestCase(1280f)]
        [TestCase(1411f)]
        [TestCase(1560f)]
        public void SlotSize_StaysAtLeastMinTouch_AndCentresTheStrip(float safeWidth)
        {
            Assert.GreaterOrEqual(ToolbarLayout.SlotSize(safeWidth), 84f);
            Assert.LessOrEqual(ToolbarLayout.SlotSize(safeWidth), 96f);
            float left = ToolbarLayout.ButtonLeft(0, safeWidth, false);
            float right = ToolbarLayout.ButtonLeft(ToolbarLayout.ButtonCount - 1, safeWidth, false) + ToolbarLayout.SlotSize(safeWidth);
            Assert.AreEqual(safeWidth - right, left, 1e-3f);
        }

        [Test]
        public void Buttons_MeetMinTouchSize_AndDoNotOverlap()
        {
            Assert.GreaterOrEqual(ToolbarLayout.ButtonSize, CombatButtonLayout.MinTouchSize);
            for (int i = 1; i < ToolbarLayout.ButtonCount; i++)
                Assert.Greater(ToolbarLayout.ButtonLeft(i), ToolbarLayout.ButtonLeft(i - 1) + ToolbarLayout.ButtonSize - 0.01f + ToolbarLayout.Gap - 0.01f);
        }

        [Test]
        public void Toolbar_IsOnlyAShortBottomStrip()
        {
            Assert.LessOrEqual(ToolbarLayout.Bottom + ToolbarLayout.ButtonSize, CombatButtonLayout.CanvasHeight * CombatButtonLayout.MaxClusterHeightFraction);
        }
    }
}
