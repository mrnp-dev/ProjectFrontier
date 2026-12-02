using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Net.Tests
{
    public class UiKitMetricsTests
    {
        [Test] public void GameplayHudVisible_OnlyWhileRunningOrPaused()
        {
            Assert.IsTrue(MenuPages.GameplayHudVisible(true, false));
            Assert.IsTrue(MenuPages.GameplayHudVisible(false, true));
            Assert.IsTrue(MenuPages.GameplayHudVisible(true, true));
            Assert.IsFalse(MenuPages.GameplayHudVisible(false, false));
        }

        // 8 tools + BAG = 9 cells (owner decision #197: hotbar keeps 8 tools).
        [TestCase(1280f, 1280f, 720f, 0f, 0f)]    // 16:9, no notch
        [TestCase(1600f, 2400f, 1080f, 96f, 48f)] // ~20:9 with a left notch inset in canvas units
        [TestCase(1334f, 2400f, 1080f, 96f, 48f)] // 18:9 style width with notch
        public void HotbarOfNineFitsPhoneWidths(float _, float sw, float sh, float left, float right)
        {
            float canvas = UiKitMetrics.CanvasWidth(sw, sh);
            float avail = UiKitMetrics.AvailableWidth(canvas, left, right);
            Assert.IsTrue(UiKitMetrics.HotbarFits(avail, 9), $"avail {avail}");
            Assert.LessOrEqual(UiKitMetrics.HotbarSlotSize(avail, 9), UiKitMetrics.MaxHotbarSlot);
        }

        [Test] public void HomeButtonsMeetTouchMinimumAndKeepAGap()
        {
            Assert.GreaterOrEqual(HomeScreenRules.PlayHeight, UiKitMetrics.MinTouch);
            Assert.GreaterOrEqual(HomeScreenRules.SecondaryHeight, UiKitMetrics.MinTouch);
            Assert.GreaterOrEqual(HomeScreenRules.StackGap(HomeScreenRules.PlayAnchorY, HomeScreenRules.PlayHeight, HomeScreenRules.SettingsAnchorY, HomeScreenRules.SecondaryHeight), UiKitMetrics.Gap);
            Assert.GreaterOrEqual(HomeScreenRules.StackGap(HomeScreenRules.SettingsAnchorY, HomeScreenRules.SecondaryHeight, HomeScreenRules.QuitAnchorY, HomeScreenRules.SecondaryHeight), UiKitMetrics.Gap);
        }

        [Test] public void HomeStatusChipClearsPlayButton()
        {
            float playTop = HomeScreenRules.PlayAnchorY * HomeScreenRules.ReferenceHeight + HomeScreenRules.PlayHeight * 0.5f;
            float chipBottom = HomeScreenRules.StatusAnchorY * HomeScreenRules.ReferenceHeight - HomeScreenRules.StatusHeight * 0.5f;
            Assert.GreaterOrEqual(chipBottom - playTop, UiKitMetrics.Gap);
        }

        [Test] public void HomeStatusChipClearsBanner()
        {
            float bannerBottom = HomeScreenRules.BannerAnchorY * HomeScreenRules.ReferenceHeight - HomeScreenRules.BannerHeight * 0.5f;
            float chipTop = HomeScreenRules.StatusAnchorY * HomeScreenRules.ReferenceHeight + HomeScreenRules.StatusHeight * 0.5f;
            Assert.GreaterOrEqual(bannerBottom - chipTop, UiKitMetrics.Gap * 0.5f);
        }

        [Test] public void NarrowWidthDoesNotFit() => Assert.IsFalse(UiKitMetrics.HotbarFits(600f, 9));
        [Test] public void SlotSizeIsCapped() => Assert.AreEqual(UiKitMetrics.MaxHotbarSlot, UiKitMetrics.HotbarSlotSize(5000f, 4));
        [Test] public void DegenerateInputsGiveZero()
        {
            Assert.AreEqual(0f, UiKitMetrics.HotbarSlotSize(0f, 8));
            Assert.AreEqual(0f, UiKitMetrics.HotbarSlotSize(800f, 0));
            Assert.AreEqual(0f, UiKitMetrics.CanvasWidth(100f, 0f));
        }

        [Test] public void TouchHeightRaisesSmallControls()
        {
            Assert.AreEqual(UiKitMetrics.MinTouch, UiKitMetrics.TouchHeight(38f));
            Assert.AreEqual(120f, UiKitMetrics.TouchHeight(120f));
        }
    }
}
