using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Net.Tests
{
    public class MenuStageRulesTests
    {
        // ----- #207: the notice line (sign-in failure, "press back again") has its own slot -----

        private static float Top(float anchor, float h) => anchor * HomeScreenRules.ReferenceHeight + h * 0.5f;
        private static float Bottom(float anchor, float h) => anchor * HomeScreenRules.ReferenceHeight - h * 0.5f;

        [Test] public void Notice_ClearsQuit_Settings_Play()
        {
            float noticeBottom = Bottom(HomeScreenRules.NoticeAnchorY, HomeScreenRules.NoticeHeight);
            Assert.GreaterOrEqual(noticeBottom - Top(HomeScreenRules.PlayAnchorY, HomeScreenRules.PlayHeight), UiKitMetrics.Gap);
            Assert.GreaterOrEqual(noticeBottom - Top(HomeScreenRules.SettingsAnchorY, HomeScreenRules.SecondaryHeight), UiKitMetrics.Gap);
            Assert.GreaterOrEqual(noticeBottom - Top(HomeScreenRules.QuitAnchorY, HomeScreenRules.SecondaryHeight), UiKitMetrics.Gap);
        }

        [Test] public void Notice_ClearsStatusChip_AndLogoPlank()
        {
            float noticeBottom = Bottom(HomeScreenRules.NoticeAnchorY, HomeScreenRules.NoticeHeight);
            float noticeTop = Top(HomeScreenRules.NoticeAnchorY, HomeScreenRules.NoticeHeight);
            Assert.GreaterOrEqual(noticeBottom - Top(HomeScreenRules.StatusAnchorY, HomeScreenRules.StatusHeight), UiKitMetrics.Gap);
            Assert.GreaterOrEqual(Bottom(HomeScreenRules.BannerAnchorY, HomeScreenRules.BannerHeight) - noticeTop, UiKitMetrics.Gap);
        }

        [Test] public void Notice_ClearsSignIn_Sideways()
        {
            // SIGN IN is anchored top-right; the notice is centred. Worst case is the narrowest canvas (16:9 = 1280).
            float w = UiKitMetrics.ReferenceWidth;
            float noticeRight = w * 0.5f + HomeScreenRules.NoticeWidth * 0.5f;
            float signInLeft = w - HomeScreenRules.SignInMargin - HomeScreenRules.SignInWidth;
            Assert.GreaterOrEqual(signInLeft - noticeRight, UiKitMetrics.Gap);
        }

        [Test] public void Notice_TopOfStackBelowBanner_AllPositive()
        {
            Assert.Greater(HomeScreenRules.BannerAnchorY, HomeScreenRules.NoticeAnchorY);
            Assert.Greater(HomeScreenRules.NoticeAnchorY, HomeScreenRules.StatusAnchorY);
            Assert.Greater(HomeScreenRules.StatusAnchorY, HomeScreenRules.PlayAnchorY);
            Assert.Less(Top(HomeScreenRules.BannerAnchorY, HomeScreenRules.BannerHeight), HomeScreenRules.ReferenceHeight);   // plank stays inside the safe area
        }

        // ----- Stage visibility / world -----

        [Test] public void Stage_ShowsAtMenu_WorldAsleep()
        {
            Assert.IsTrue(MenuStageRules.StageVisible(true));
            Assert.IsFalse(MenuStageRules.WorldLive(true));
        }

        [Test] public void Stage_HidesInRun_WorldLive()
        {
            Assert.IsFalse(MenuStageRules.StageVisible(false));
            Assert.IsTrue(MenuStageRules.WorldLive(false));
        }

        [Test] public void Stage_MatchesMenuPagesHomeContent_NeverBothStageAndHud()
        {
            foreach (bool atMenu in new[] { true, false })
                Assert.AreNotEqual(MenuStageRules.StageVisible(atMenu), MenuPages.GameplayHudVisible(!atMenu, false));
        }

        // ----- Art slots -----

        [Test] public void ArtSlots_AreDistinctNonEmpty_AndResolveUnderTheResourcesFolder()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (string s in MenuStageRules.ArtSlotNames)
            {
                Assert.IsFalse(string.IsNullOrEmpty(s));
                Assert.IsTrue(seen.Add(s), "duplicate slot " + s);
                Assert.AreEqual("MenuArt/" + s, MenuStageRules.ResourcePath(s));
            }
            Assert.AreEqual(7, MenuStageRules.ArtSlotNames.Length);
            CollectionAssert.Contains(MenuStageRules.ArtSlotNames, MenuStageRules.ArtLogo);
            CollectionAssert.Contains(MenuStageRules.ArtSlotNames, MenuStageRules.ArtButtonFrame);
            CollectionAssert.Contains(MenuStageRules.ArtSlotNames, MenuStageRules.ArtPanelFrame);
        }

        // ----- Sky -----

        [Test] public void Sky_EndsMatchConstants_AndClamps()
        {
            MenuStageRules.SkyAt(1f, out float r, out float g, out float b);
            Assert.AreEqual(MenuStageRules.SkyTopR, r, 1e-5f); Assert.AreEqual(MenuStageRules.SkyTopG, g, 1e-5f); Assert.AreEqual(MenuStageRules.SkyTopB, b, 1e-5f);
            MenuStageRules.SkyAt(0f, out r, out g, out b);
            Assert.AreEqual(MenuStageRules.SkyBottomR, r, 1e-5f); Assert.AreEqual(MenuStageRules.SkyBottomB, b, 1e-5f);
            MenuStageRules.SkyAt(5f, out float r2, out _, out _);
            Assert.AreEqual(MenuStageRules.SkyTopR, r2, 1e-5f);
            MenuStageRules.SkyAt(-5f, out float r3, out _, out _);
            Assert.AreEqual(MenuStageRules.SkyBottomR, r3, 1e-5f);
        }

        // ----- Clouds -----

        [Test] public void Cloud_DriftsRight_AndWrapsWithinSpan()
        {
            float w = 1280f;
            for (int i = 0; i < MenuStageRules.CloudCount; i++)
            {
                float span = MenuStageRules.CloudSpan(w, MenuStageRules.CloudWidth * MenuStageRules.CloudSizeScale(i));
                float lo = -MenuStageRules.CloudWidth * MenuStageRules.CloudSizeScale(i) * 0.5f;
                float prev = MenuStageRules.CloudX(i, 0f, w, MenuStageRules.CloudWidth);
                bool wrapped = false;
                for (float t = 0.5f; t < 400f; t += 0.5f)
                {
                    float x = MenuStageRules.CloudX(i, t, w, MenuStageRules.CloudWidth);
                    Assert.GreaterOrEqual(x, lo - 0.01f);
                    Assert.Less(x, lo + span + 0.01f);
                    if (x < prev) wrapped = true;
                    prev = x;
                }
                Assert.IsTrue(wrapped, "cloud " + i + " never wrapped in 400 s");
            }
        }

        [Test] public void Cloud_YInUpperSky_AndIndexWraps()
        {
            for (int i = 0; i < MenuStageRules.CloudCount; i++)
            {
                Assert.Greater(MenuStageRules.CloudYFraction(i), 0.55f);
                Assert.Less(MenuStageRules.CloudYFraction(i), 1f);
            }
            Assert.AreEqual(MenuStageRules.CloudYFraction(0), MenuStageRules.CloudYFraction(MenuStageRules.CloudCount));
            Assert.AreEqual(MenuStageRules.CloudYFraction(MenuStageRules.CloudCount - 1), MenuStageRules.CloudYFraction(-1));
        }

        [Test] public void Cloud_NegativeAndNonsenseTimeNeverNaN()
        {
            Assert.IsFalse(float.IsNaN(MenuStageRules.CloudX(0, -10f, 1280f, 220f)));
            Assert.IsFalse(float.IsNaN(MenuStageRules.CloudX(0, 0f, 0f, 220f)));
            Assert.Greater(MenuStageRules.CloudSpan(0f, 0f), 0f);
        }

        // ----- Hills -----

        [Test] public void Hills_StayWithinBounds_BothLayers()
        {
            for (int layer = 0; layer < MenuStageRules.HillLayers; layer++)
                for (int i = 0; i <= 200; i++)
                {
                    float h = MenuStageRules.HillHeight01(layer, i / 200f);
                    Assert.GreaterOrEqual(h, MenuStageRules.HillMin);
                    Assert.LessOrEqual(h, MenuStageRules.HillMax);
                }
        }

        [Test] public void Hills_NearLayerIsShorterOnScreen_AndLayersDiffer()
        {
            Assert.Greater(MenuStageRules.HillScreenFraction(0), MenuStageRules.HillScreenFraction(1));
            Assert.AreNotEqual(MenuStageRules.HillHeight01(0, 0.3f), MenuStageRules.HillHeight01(1, 0.3f));
            Assert.AreEqual(MenuStageRules.HillHeight01(0, 0f), MenuStageRules.HillHeight01(0, -3f));   // clamped input
        }

        [Test] public void PanelScrim_LeavesTheBackdropVisible() { Assert.Greater(MenuStageRules.PanelScrimAlpha, 0.2f); Assert.Less(MenuStageRules.PanelScrimAlpha, 0.7f); }

        // ----- #224: the world is inert at the menu stage -----

        [Test] public void Sleep_NotAllowedAtMenuStage_OrWhenNotRunning()
        {
            // loop present, not running (Ready = menu stage, Paused, Won, Lost...): no sleep.
            Assert.IsFalse(MenuStageRules.SleepAllowed(hasLoop: true, running: false));
            Assert.IsTrue(MenuStageRules.SleepAllowed(hasLoop: true, running: true));
        }

        [Test] public void Sleep_AllowedWithNoLoop_SoIsolatedComponentsAndTestsStillWork()
        {
            Assert.IsTrue(MenuStageRules.SleepAllowed(hasLoop: false, running: false));
        }

        [Test] public void Raid_TicksOnlyWhenTheWorldIsLive()
        {
            Assert.IsFalse(MenuStageRules.RaidMayTick(atMenu: true));
            Assert.IsTrue(MenuStageRules.RaidMayTick(atMenu: false));
        }

        [Test] public void Raid_And_World_Agree_AtEveryStage()
        {
            foreach (bool atMenu in new[] { true, false })
                Assert.AreEqual(MenuStageRules.WorldLive(atMenu), MenuStageRules.RaidMayTick(atMenu));
        }
    }
}
