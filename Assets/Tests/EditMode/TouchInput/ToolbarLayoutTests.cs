using NUnit.Framework;
using ProjectFrontier.TouchInput;

namespace ProjectFrontier.TouchInput.Tests
{
    public class ToolbarLayoutTests
    {
        [Test]
        public void Toolbar_StaysRightOfTheJoystickZone_AndInsideTheCanvas()
        {
            Assert.GreaterOrEqual(ToolbarLayout.Left, CombatButtonLayout.JoystickZoneWidth);
            Assert.LessOrEqual(ToolbarLayout.Right, CombatButtonLayout.CanvasWidth);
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
