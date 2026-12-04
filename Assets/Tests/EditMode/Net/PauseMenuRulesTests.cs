using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Tests
{
    public class PauseMenuRulesTests
    {
        // ---- tab sets

        [Test] public void InGame_ShowsFourTabsInOrder()
        {
            Assert.AreEqual(4, PauseMenuRules.TabCount(false));
            Assert.AreEqual(PauseTab.Resume, PauseMenuRules.TabAt(false, 0));
            Assert.AreEqual(PauseTab.Settings, PauseMenuRules.TabAt(false, 1));
            Assert.AreEqual(PauseTab.Account, PauseMenuRules.TabAt(false, 2));
            Assert.AreEqual(PauseTab.Quit, PauseMenuRules.TabAt(false, 3));
        }

        [Test] public void Home_ShowsOnlySettingsAndAccount()
        {
            Assert.AreEqual(2, PauseMenuRules.TabCount(true));
            Assert.AreEqual(PauseTab.Settings, PauseMenuRules.TabAt(true, 0));
            Assert.AreEqual(PauseTab.Account, PauseMenuRules.TabAt(true, 1));
            Assert.IsFalse(PauseMenuRules.IsAvailable(PauseTab.Resume, true));
            Assert.IsFalse(PauseMenuRules.IsAvailable(PauseTab.Quit, true));
            Assert.AreEqual(-1, PauseMenuRules.IndexOf(true, PauseTab.Quit));
        }

        [Test] public void InGame_AllTabsAvailable()
        {
            foreach (PauseTab t in System.Enum.GetValues(typeof(PauseTab)))
                Assert.IsTrue(PauseMenuRules.IsAvailable(t, false), t.ToString());
        }

        [Test] public void TabAt_OutOfRange_FallsBackToDefault()
        {
            Assert.AreEqual(PauseTab.Resume, PauseMenuRules.TabAt(false, -1));
            Assert.AreEqual(PauseTab.Resume, PauseMenuRules.TabAt(false, 4));
            Assert.AreEqual(PauseTab.Settings, PauseMenuRules.TabAt(true, 2));
        }

        // ---- default tab and clamping

        [Test] public void DefaultTab_ResumeInGame_SettingsFromHome()
        {
            Assert.AreEqual(PauseTab.Resume, PauseMenuRules.DefaultTab(false));
            Assert.AreEqual(PauseTab.Settings, PauseMenuRules.DefaultTab(true));
        }

        [Test] public void Clamp_KeepsAvailableTab()
        {
            Assert.AreEqual(PauseTab.Account, PauseMenuRules.Clamp(PauseTab.Account, false));
            Assert.AreEqual(PauseTab.Account, PauseMenuRules.Clamp(PauseTab.Account, true));
        }

        [Test] public void Clamp_HiddenTabFromHome_GoesToSettings()
        {
            Assert.AreEqual(PauseTab.Settings, PauseMenuRules.Clamp(PauseTab.Resume, true));
            Assert.AreEqual(PauseTab.Settings, PauseMenuRules.Clamp(PauseTab.Quit, true));
        }

        [Test] public void Clamp_UndefinedValue_GoesToDefault()
        {
            Assert.AreEqual(PauseTab.Resume, PauseMenuRules.Clamp((PauseTab)99, false));
            Assert.AreEqual(PauseTab.Settings, PauseMenuRules.Clamp((PauseTab)(-1), true));
        }

        // ---- switching

        [Test] public void Step_MovesAndClampsAtEnds_InGame()
        {
            Assert.AreEqual(PauseTab.Settings, PauseMenuRules.Step(PauseTab.Resume, 1, false));
            Assert.AreEqual(PauseTab.Quit, PauseMenuRules.Step(PauseTab.Account, 1, false));
            Assert.AreEqual(PauseTab.Quit, PauseMenuRules.Step(PauseTab.Quit, 1, false));
            Assert.AreEqual(PauseTab.Resume, PauseMenuRules.Step(PauseTab.Resume, -1, false));
            Assert.AreEqual(PauseTab.Quit, PauseMenuRules.Step(PauseTab.Resume, 99, false));
        }

        [Test] public void Step_FromHome_StaysWithinTwoTabs()
        {
            Assert.AreEqual(PauseTab.Account, PauseMenuRules.Step(PauseTab.Settings, 1, true));
            Assert.AreEqual(PauseTab.Account, PauseMenuRules.Step(PauseTab.Account, 1, true));
            Assert.AreEqual(PauseTab.Settings, PauseMenuRules.Step(PauseTab.Account, -1, true));
        }

        [Test] public void Step_FromHiddenTab_StartsAtDefault()
        {
            Assert.AreEqual(PauseTab.Account, PauseMenuRules.Step(PauseTab.Quit, 1, true));
            Assert.AreEqual(PauseTab.Settings, PauseMenuRules.Step(PauseTab.Quit, 0, true));
        }

        [Test] public void ArmedConfirms_ResetOnlyWhenTabChanges()
        {
            Assert.IsTrue(PauseMenuRules.ShouldResetConfirms(PauseTab.Account, PauseTab.Quit));
            Assert.IsFalse(PauseMenuRules.ShouldResetConfirms(PauseTab.Account, PauseTab.Account));
        }

        // ---- labels

        [Test] public void Labels_AreUpperCaseNames()
        {
            Assert.AreEqual("RESUME", PauseMenuRules.TabLabel(PauseTab.Resume));
            Assert.AreEqual("SETTINGS", PauseMenuRules.TabLabel(PauseTab.Settings));
            Assert.AreEqual("ACCOUNT", PauseMenuRules.TabLabel(PauseTab.Account));
            Assert.AreEqual("QUIT", PauseMenuRules.TabLabel(PauseTab.Quit));
        }

        [Test] public void FooterLabel_ResumeInGame_BackFromHome()
        {
            Assert.AreEqual("RESUME", PauseMenuRules.FooterLabel(false));
            Assert.AreEqual("BACK", PauseMenuRules.FooterLabel(true));
        }

        // ---- layout budget

        [Test] public void Buttons_MeetTouchMinimum() => Assert.GreaterOrEqual(PauseMenuRules.ButtonHeight, UiKitMetrics.MinTouch);

        [Test] public void EveryTabPage_FitsTheContentArea()
        {
            float h = PauseMenuRules.ContentHeight;
            Assert.LessOrEqual(PauseMenuRules.SettingsLeftHeight, h, "settings left");
            Assert.LessOrEqual(PauseMenuRules.SettingsRightHeight, h, "settings right (CUSTOM expanded)");
            Assert.LessOrEqual(PauseMenuRules.AccountNormalHeight, h, "account");
            Assert.LessOrEqual(PauseMenuRules.AccountConflictHeight, h, "account conflict");
            Assert.LessOrEqual(PauseMenuRules.QuitHeight, h, "quit");
        }

        [Test] public void ContentArea_IsInsideTheCard()
        {
            float used = PauseMenuRules.Pad + PauseMenuRules.ButtonHeight + PauseMenuRules.Gap + PauseMenuRules.ContentHeight
                         + PauseMenuRules.Gap + PauseMenuRules.ButtonHeight + PauseMenuRules.Pad;
            Assert.AreEqual(PauseMenuRules.CardHeight, used, 0.001f);
            Assert.Greater(PauseMenuRules.ColumnWidth, 0f);
            Assert.AreEqual(PauseMenuRules.ContentWidth, 2f * PauseMenuRules.ColumnWidth + PauseMenuRules.Pad, 0.001f);
        }

        [Test] public void SettingsColumn_HoldsTwoPresetButtonsAcross()
        {
            float cell = (PauseMenuRules.ColumnWidth - PauseMenuRules.Gap) * 0.5f;
            Assert.GreaterOrEqual(cell, UiKitMetrics.MinTouch);
        }

        [Test] public void MatchedCanvas_Is1280x720_On16by9()
        {
            Assert.AreEqual(1280f, PauseMenuRules.MatchedCanvasWidth(1280f, 720f), 0.01f);
            Assert.AreEqual(720f, PauseMenuRules.MatchedCanvasHeight(1280f, 720f), 0.01f);
        }

        [Test] public void MatchedCanvas_IsShorterOnWidePhones()
        {
            float h = PauseMenuRules.MatchedCanvasHeight(1560f, 720f);
            Assert.Less(h, 720f);
            Assert.AreEqual(652f, h, 1f);
            Assert.AreEqual(1413f, PauseMenuRules.MatchedCanvasWidth(1560f, 720f), 1f);
        }

        [Test] public void MatchedCanvas_BadSize_IsZero()
        {
            Assert.AreEqual(0f, PauseMenuRules.MatchedCanvasWidth(0f, 720f));
            Assert.AreEqual(0f, PauseMenuRules.MatchedCanvasHeight(1280f, 0f));
        }

        [Test] public void Card_Fits_1280x720()
        {
            Assert.IsTrue(PauseMenuRules.FitsScreen(1280f, 720f, 0f, 0f, 0f, 0f));
            Assert.AreEqual(1f, PauseMenuRules.FitScale(1280f, 720f));
        }

        [Test] public void Card_Fits_1560x720()
        {
            Assert.IsTrue(PauseMenuRules.FitsScreen(1560f, 720f, 0f, 0f, 0f, 0f));
        }

        [Test] public void Card_Fits_WithNotchSideInsets()
        {
            // landscape notch / rounded corners: ~48 canvas units each side, small bottom gesture inset
            Assert.IsTrue(PauseMenuRules.FitsScreen(1280f, 720f, 48f, 48f, 0f, 20f));
            Assert.IsTrue(PauseMenuRules.FitsScreen(1560f, 720f, 48f, 48f, 0f, 20f));
        }

        [Test] public void Card_DoesNotFit_WhenInsetsEatTheHeight()
        {
            Assert.IsFalse(PauseMenuRules.FitsScreen(1560f, 720f, 0f, 0f, 40f, 40f));
        }

        [Test] public void FitScale_ShrinksTheCardWhenItDoesNotFit()
        {
            float h = PauseMenuRules.MatchedCanvasHeight(1560f, 720f) - 80f;
            float s = PauseMenuRules.FitScale(1413f, h);
            Assert.Less(s, 1f);
            Assert.LessOrEqual(PauseMenuRules.CardHeight * s + 2f * PauseMenuRules.EdgeMargin, h + 0.01f);
        }

        [Test] public void FitScale_NeverGrowsOrCollapses()
        {
            Assert.AreEqual(1f, PauseMenuRules.FitScale(5000f, 5000f));
            Assert.GreaterOrEqual(PauseMenuRules.FitScale(0f, 0f), 0.1f);
        }
    }
}
