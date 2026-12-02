using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Net.Tests
{
    public class MapSelectRulesTests
    {
        [TestCase(1280f, 720f)]   // 16:9
        [TestCase(1413f, 652f)]   // ~20:9 (1560x720 at match 0.5)
        [TestCase(1287f, 596f)]   // ~20:9 with notch + gesture bar safe-area insets
        public void MapCardFitsPhoneAndDesktopSafeAreas(float availWidth, float availHeight)
        {
            Assert.IsTrue(MapSelectRules.CardFits(availWidth, availHeight), $"{availWidth}x{availHeight}");
        }

        [TestCase(900f, 720f)]
        [TestCase(1280f, 540f)]
        [TestCase(975f, 596f)]
        [TestCase(1287f, 555f)]
        [TestCase(0f, 0f)]
        public void MapCardRejectsTooSmallSafeAreas(float availWidth, float availHeight)
        {
            Assert.IsFalse(MapSelectRules.CardFits(availWidth, availHeight), $"{availWidth}x{availHeight}");
        }

        [Test] public void InteractiveControlsMeetMinTouchSizes()
        {
            Assert.GreaterOrEqual(MapSelectRules.AreaCardHeight, UiKitMetrics.MinTouch);
            Assert.GreaterOrEqual(MapSelectRules.AreaCardWidth, UiKitMetrics.MinTouch);
            Assert.GreaterOrEqual(MapSelectRules.AreaCardWidthFor(AreaCatalog.All.Length), UiKitMetrics.MinTouch);
            Assert.GreaterOrEqual(MapSelectRules.BackButtonHeight, UiKitMetrics.MinTouch);
            Assert.GreaterOrEqual(MapSelectRules.BackButtonWidth, UiKitMetrics.MinTouch);
        }

        [Test] public void ControlsStayInsideOuterCardAndKeepGapsWithoutOverlap()
        {
            Assert.IsTrue(MapSelectRules.InsideInnerBounds(0f, MapSelectRules.TitleY, MapSelectRules.InnerWidth, MapSelectRules.TitleHeight));
            Assert.IsTrue(MapSelectRules.InsideInnerBounds(0f, MapSelectRules.DividerY, MapSelectRules.InnerWidth, MapSelectRules.DividerHeight));
            Assert.IsTrue(MapSelectRules.InsideInnerBounds(MapSelectRules.BackX, MapSelectRules.BackY, MapSelectRules.BackButtonWidth, MapSelectRules.BackButtonHeight));

            int n = AreaCatalog.All.Length;
            float w = MapSelectRules.AreaCardWidthFor(n);
            Assert.AreEqual(3, n);
            for (int i = 0; i < n; i++)
            {
                float x = MapSelectRules.AreaCardX(i, n);
                Assert.IsTrue(MapSelectRules.InsideInnerBounds(x, MapSelectRules.AreaCardY, w, MapSelectRules.AreaCardHeight), $"Area card {i}");
                if (i > 0)
                {
                    float prevX = MapSelectRules.AreaCardX(i - 1, n);
                    float hGap = MapSelectRules.HorizontalGap(prevX, w, x, w);
                    Assert.GreaterOrEqual(hGap, UiKitMetrics.SectionGap);
                    Assert.GreaterOrEqual(hGap, UiKitMetrics.Gap);
                }
            }

            // Vertical gaps: header -> divider (>= Gap), divider -> cards (>= SectionGap), cards -> back (>= SectionGap).
            Assert.GreaterOrEqual(MapSelectRules.VerticalGap(MapSelectRules.TitleY, MapSelectRules.TitleHeight, MapSelectRules.DividerY, MapSelectRules.DividerHeight), UiKitMetrics.Gap);
            Assert.GreaterOrEqual(MapSelectRules.VerticalGap(MapSelectRules.DividerY, MapSelectRules.DividerHeight, MapSelectRules.AreaCardY, MapSelectRules.AreaCardHeight), UiKitMetrics.SectionGap);
            Assert.GreaterOrEqual(MapSelectRules.VerticalGap(MapSelectRules.AreaCardY, MapSelectRules.AreaCardHeight, MapSelectRules.BackY, MapSelectRules.BackButtonHeight), UiKitMetrics.SectionGap);
        }

        [Test] public void AreaCardChildrenStayInsideCardBoundsAndKeepGaps()
        {
            Assert.IsTrue(MapSelectRules.InsideAreaCardBounds(0f, MapSelectRules.AreaVignetteY, MapSelectRules.AreaVignetteWidth, MapSelectRules.AreaVignetteHeight));
            Assert.IsTrue(MapSelectRules.InsideAreaCardBounds(0f, MapSelectRules.AreaNameY, MapSelectRules.AreaNameWidth, MapSelectRules.AreaNameHeight));
            Assert.IsTrue(MapSelectRules.InsideAreaCardBounds(0f, MapSelectRules.AreaStatusY, MapSelectRules.AreaStatusWidth, MapSelectRules.AreaStatusHeight));

            Assert.GreaterOrEqual(MapSelectRules.VerticalGap(MapSelectRules.AreaVignetteY, MapSelectRules.AreaVignetteHeight, MapSelectRules.AreaNameY, MapSelectRules.AreaNameHeight), UiKitMetrics.Gap);
            Assert.GreaterOrEqual(MapSelectRules.VerticalGap(MapSelectRules.AreaNameY, MapSelectRules.AreaNameHeight, MapSelectRules.AreaStatusY, MapSelectRules.AreaStatusHeight), UiKitMetrics.Gap);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void AreaCardRowIsSymmetricOrderedAndWithinInnerWidth(int count)
        {
            float w = MapSelectRules.AreaCardWidthFor(count);
            Assert.GreaterOrEqual(w, UiKitMetrics.MinTouch);
            for (int i = 0; i < count; i++)
            {
                float x = MapSelectRules.AreaCardX(i, count);
                Assert.IsTrue(MapSelectRules.InsideInnerBounds(x, MapSelectRules.AreaCardY, w, MapSelectRules.AreaCardHeight));
                if (i > 0)
                {
                    float prevX = MapSelectRules.AreaCardX(i - 1, count);
                    Assert.GreaterOrEqual(MapSelectRules.HorizontalGap(prevX, w, x, w), UiKitMetrics.Gap);
                }
            }
            Assert.AreEqual(0f, MapSelectRules.AreaCardX(0, count) + MapSelectRules.AreaCardX(count - 1, count), 0.01f);
        }

        [Test] public void StatusTextMatchesAreaCatalogUnlockAndHintRules()
        {
            Assert.AreEqual(MapSelectRules.UnlockedActionLabel, MapSelectRules.StatusText(AreaCatalog.Find("farm"), 1));
            Assert.AreEqual("Coming soon", MapSelectRules.StatusText(AreaCatalog.Find("dungeon"), 1));
            Assert.AreEqual("Coming soon", MapSelectRules.StatusText(AreaCatalog.Find("woods"), 999));

            var dayGated = new AreaCatalog.Area("ruins", "RUINS", true, 5, "Coming soon");
            Assert.AreEqual("Reach day 5", MapSelectRules.StatusText(dayGated, 2));
            Assert.AreEqual(MapSelectRules.UnlockedActionLabel, MapSelectRules.StatusText(dayGated, 5));

            Assert.IsEmpty(MapSelectRules.StatusText(null, 1));
        }
    }
}
