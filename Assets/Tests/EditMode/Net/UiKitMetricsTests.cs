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

        [Test] public void HomeStatusChipTextHasSymmetricVerticalAndHorizontalPadding()
        {
            Assert.Greater(HomeScreenRules.StatusPadX, 0f);
            Assert.Greater(HomeScreenRules.StatusPadY, 0f);
            Assert.Greater(HomeScreenRules.StatusInnerHeight, 0f);
            Assert.AreEqual(HomeScreenRules.StatusHeight - HomeScreenRules.StatusPadY * 2f, HomeScreenRules.StatusInnerHeight);
            Assert.Greater(HomeScreenRules.StatusWidth - HomeScreenRules.StatusPadX * 2f, 0f);
        }

        [Test] public void SignInButtonIsTouchSizedAndClearsBannerAndChip()
        {
            Assert.GreaterOrEqual(HomeScreenRules.SignInHeight, UiKitMetrics.MinTouch);
            Assert.GreaterOrEqual(HomeScreenRules.SignInGapToBanner(UiKitMetrics.ReferenceWidth), UiKitMetrics.Gap);   // corner button clears the logo plank sideways at the narrowest (16:9) width
            Assert.GreaterOrEqual(HomeScreenRules.SignInGapToBanner(1560f), UiKitMetrics.Gap);   // and on 20:9
            Assert.GreaterOrEqual(HomeScreenRules.SignInMargin, UiKitMetrics.Pad);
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

        [TestCase(1280f, 720f)]   // 16:9
        [TestCase(1413f, 652f)]   // ~20:9 (1560x720 at match 0.5)
        [TestCase(1287f, 596f)]   // ~20:9 with notch + gesture bar safe-area insets
        public void CreationCardFitsPhoneAndDesktopSafeAreas(float availWidth, float availHeight)
        {
            Assert.IsTrue(CharacterCreationRules.CardFits(availWidth, availHeight), $"{availWidth}x{availHeight}");
        }

        [Test] public void CreationCardRejectsTooSmallSafeArea()
        {
            Assert.IsFalse(CharacterCreationRules.CardFits(900f, 720f));
            Assert.IsFalse(CharacterCreationRules.CardFits(1280f, 540f));
        }

        [Test] public void CreationControlsMeetMinTouchStayInsideCardAndKeepGaps()
        {
            Assert.AreEqual(UiKitMetrics.MinTouch, CharacterCreationRules.NameFieldHeight);
            Assert.AreEqual(UiKitMetrics.MinTouch, CharacterCreationRules.LookRowHeight);
            Assert.AreEqual(UiKitMetrics.MinTouch, CharacterCreationRules.LookArrowWidth);
            Assert.AreEqual(UiKitMetrics.MinTouch, CharacterCreationRules.ActionButtonHeight);

            Assert.IsTrue(CharacterCreationRules.InsideInnerBounds(0f, CharacterCreationRules.TitleY, CharacterCreationRules.InnerWidth, CharacterCreationRules.TitleHeight));
            Assert.IsTrue(CharacterCreationRules.InsideInnerBounds(0f, CharacterCreationRules.DividerY, CharacterCreationRules.InnerWidth, CharacterCreationRules.DividerHeight));
            Assert.IsTrue(CharacterCreationRules.InsideInnerBounds(CharacterCreationRules.PreviewX, CharacterCreationRules.PreviewY, CharacterCreationRules.PreviewWidth, CharacterCreationRules.PreviewHeight));
            Assert.IsTrue(CharacterCreationRules.InsideInnerBounds(CharacterCreationRules.RightColX, CharacterCreationRules.NameLabelY, CharacterCreationRules.RightColWidth, CharacterCreationRules.LabelHeight));
            Assert.IsTrue(CharacterCreationRules.InsideInnerBounds(CharacterCreationRules.RightColX, CharacterCreationRules.NameFieldY, CharacterCreationRules.RightColWidth, CharacterCreationRules.NameFieldHeight));
            Assert.IsTrue(CharacterCreationRules.InsideInnerBounds(CharacterCreationRules.RightColX, CharacterCreationRules.MessageY, CharacterCreationRules.RightColWidth, CharacterCreationRules.MessageHeight));
            Assert.IsTrue(CharacterCreationRules.InsideInnerBounds(CharacterCreationRules.RightColX, CharacterCreationRules.LookLabelY, CharacterCreationRules.RightColWidth, CharacterCreationRules.LabelHeight));
            Assert.IsTrue(CharacterCreationRules.InsideInnerBounds(CharacterCreationRules.LookPrevX, CharacterCreationRules.LookRowY, CharacterCreationRules.LookArrowWidth, CharacterCreationRules.LookRowHeight));
            Assert.IsTrue(CharacterCreationRules.InsideInnerBounds(CharacterCreationRules.LookDisplayX, CharacterCreationRules.LookRowY, CharacterCreationRules.LookDisplayWidth, CharacterCreationRules.LookRowHeight));
            Assert.IsTrue(CharacterCreationRules.InsideInnerBounds(CharacterCreationRules.LookNextX, CharacterCreationRules.LookRowY, CharacterCreationRules.LookArrowWidth, CharacterCreationRules.LookRowHeight));
            Assert.IsTrue(CharacterCreationRules.InsideInnerBounds(CharacterCreationRules.BackX, CharacterCreationRules.BottomRowY, CharacterCreationRules.ActionButtonWidth, CharacterCreationRules.ActionButtonHeight));
            Assert.IsTrue(CharacterCreationRules.InsideInnerBounds(CharacterCreationRules.CreateX, CharacterCreationRules.BottomRowY, CharacterCreationRules.ActionButtonWidth, CharacterCreationRules.ActionButtonHeight));

            // Vertical gaps (>= UiKitMetrics.Gap)
            Assert.GreaterOrEqual(CharacterCreationRules.VerticalGap(CharacterCreationRules.TitleY, CharacterCreationRules.TitleHeight, CharacterCreationRules.DividerY, CharacterCreationRules.DividerHeight), UiKitMetrics.Gap);
            Assert.GreaterOrEqual(CharacterCreationRules.VerticalGap(CharacterCreationRules.DividerY, CharacterCreationRules.DividerHeight, CharacterCreationRules.PreviewY, CharacterCreationRules.PreviewHeight), UiKitMetrics.SectionGap);
            Assert.GreaterOrEqual(CharacterCreationRules.VerticalGap(CharacterCreationRules.DividerY, CharacterCreationRules.DividerHeight, CharacterCreationRules.NameLabelY, CharacterCreationRules.LabelHeight), UiKitMetrics.SectionGap);
            Assert.GreaterOrEqual(CharacterCreationRules.VerticalGap(CharacterCreationRules.NameLabelY, CharacterCreationRules.LabelHeight, CharacterCreationRules.NameFieldY, CharacterCreationRules.NameFieldHeight), UiKitMetrics.Gap);
            Assert.GreaterOrEqual(CharacterCreationRules.VerticalGap(CharacterCreationRules.NameFieldY, CharacterCreationRules.NameFieldHeight, CharacterCreationRules.MessageY, CharacterCreationRules.MessageHeight), UiKitMetrics.Gap);
            Assert.GreaterOrEqual(CharacterCreationRules.VerticalGap(CharacterCreationRules.MessageY, CharacterCreationRules.MessageHeight, CharacterCreationRules.LookLabelY, CharacterCreationRules.LabelHeight), UiKitMetrics.SectionGap);
            Assert.GreaterOrEqual(CharacterCreationRules.VerticalGap(CharacterCreationRules.LookLabelY, CharacterCreationRules.LabelHeight, CharacterCreationRules.LookRowY, CharacterCreationRules.LookRowHeight), UiKitMetrics.Gap);
            Assert.GreaterOrEqual(CharacterCreationRules.VerticalGap(CharacterCreationRules.PreviewY, CharacterCreationRules.PreviewHeight, CharacterCreationRules.BottomRowY, CharacterCreationRules.ActionButtonHeight), UiKitMetrics.SectionGap);
            Assert.GreaterOrEqual(CharacterCreationRules.VerticalGap(CharacterCreationRules.LookRowY, CharacterCreationRules.LookRowHeight, CharacterCreationRules.BottomRowY, CharacterCreationRules.ActionButtonHeight), UiKitMetrics.SectionGap);

            // Horizontal gaps (>= UiKitMetrics.Gap)
            Assert.GreaterOrEqual(CharacterCreationRules.HorizontalGap(CharacterCreationRules.PreviewX, CharacterCreationRules.PreviewWidth, CharacterCreationRules.RightColX, CharacterCreationRules.RightColWidth), UiKitMetrics.SectionGap);
            Assert.GreaterOrEqual(CharacterCreationRules.HorizontalGap(CharacterCreationRules.LookPrevX, CharacterCreationRules.LookArrowWidth, CharacterCreationRules.LookDisplayX, CharacterCreationRules.LookDisplayWidth), UiKitMetrics.Gap);
            Assert.GreaterOrEqual(CharacterCreationRules.HorizontalGap(CharacterCreationRules.LookDisplayX, CharacterCreationRules.LookDisplayWidth, CharacterCreationRules.LookNextX, CharacterCreationRules.LookArrowWidth), UiKitMetrics.Gap);
            Assert.GreaterOrEqual(CharacterCreationRules.HorizontalGap(CharacterCreationRules.BackX, CharacterCreationRules.ActionButtonWidth, CharacterCreationRules.CreateX, CharacterCreationRules.ActionButtonWidth), UiKitMetrics.SectionGap);
        }
    }
}
