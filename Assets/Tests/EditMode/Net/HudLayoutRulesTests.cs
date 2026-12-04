using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Net.Tests
{
    public class HudLayoutRulesTests
    {
        // 16:9 reference, a ~20:9 phone, and a notched 2.16:1 phone after safe-area insets (canvas units).
        private static readonly float[][] Screens =
        {
            new[] { 1280f, 720f },
            new[] { 1560f, 720f },
            new[] { 1411f, 653f },
            new[] { 1287f, 596f },
        };

        [Test]
        public void Hotbar_HasEightToolSlotsPlusBag() => Assert.AreEqual(9, HudLayoutRules.HotbarCellCount);

        [TestCase(1280f)]
        [TestCase(1411f)]
        [TestCase(1560f)]
        public void NineCells_FitAtMinTouchOrBigger(float safeWidth)
        {
            Assert.IsTrue(HudLayoutRules.HotbarFits(safeWidth));
            Assert.GreaterOrEqual(HudLayoutRules.HotbarSlotSize(safeWidth), UiKitMetrics.MinTouch);
            Assert.LessOrEqual(HudLayoutRules.HotbarSlotSize(safeWidth), UiKitMetrics.MaxHotbarSlot);
            for (int i = 0; i < HudLayoutRules.HotbarCellCount; i++)
                Assert.GreaterOrEqual(HudLayoutRules.HotbarCellRect(i, safeWidth, false).Width, UiKitMetrics.MinTouch);
        }

        [Test]
        public void NineCells_DoNotFitInANarrowSafeArea()
        {
            Assert.IsFalse(HudLayoutRules.HotbarFits(800f));
            Assert.IsFalse(HudLayoutRules.HotbarFits(0f));
        }

        [Test]
        public void Cells_AreCentred_AndDoNotOverlapEachOther()
        {
            foreach (float[] s in Screens)
            {
                for (int i = 1; i < HudLayoutRules.HotbarCellCount; i++)
                {
                    var a = HudLayoutRules.HotbarCellRect(i - 1, s[0], false);
                    var b = HudLayoutRules.HotbarCellRect(i, s[0], false);
                    Assert.IsFalse(HudLayoutRules.Overlaps(a, b), "cells " + (i - 1) + "/" + i + " at " + s[0]);
                    Assert.AreEqual(HudLayoutRules.HotbarGap, b.XMin - a.XMax, 1e-3f);
                }
                var first = HudLayoutRules.HotbarCellRect(0, s[0], false);
                var last = HudLayoutRules.HotbarCellRect(HudLayoutRules.HotbarCellCount - 1, s[0], false);
                Assert.AreEqual(s[0] - last.XMax, first.XMin, 1e-3f, "strip centred at " + s[0]);
            }
        }

        [Test]
        public void LeftHand_IsTheExactMirrorOfRightHand()
        {
            foreach (float[] s in Screens)
            {
                for (int i = 0; i < HudLayoutRules.HotbarCellCount; i++)
                {
                    var r = HudLayoutRules.HotbarCellRect(i, s[0], false);
                    var l = HudLayoutRules.HotbarCellRect(i, s[0], true);
                    Assert.AreEqual(s[0], l.XMin + r.XMax, 1e-3f, "cell " + i + " at " + s[0]);
                    Assert.AreEqual(r.YMin, l.YMin, 1e-3f);
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Hotbar_ClearsJoystickRestRingAndTalk_OnEveryAspect(bool leftHand)
        {
            foreach (float[] s in Screens)
                Assert.IsTrue(HudLayoutRules.HotbarClearsJoystickAndTalk(s[0], s[1], leftHand), s[0] + "x" + s[1] + " leftHand=" + leftHand);
        }

        [Test]
        public void Hotbar_Overlaps_WhenPushedIntoTheRestRing()
        {
            var ring = HudLayoutRules.JoystickRestRingRect(1280f, false);
            var cell = new HudLayoutRules.RectBox(ring.XMin + 10f, ring.YMin + 10f, 84f, 84f);
            Assert.IsTrue(HudLayoutRules.Overlaps(cell, ring));
        }

        [Test]
        public void TopClusters_StayInsideTheSafeArea_AndDoNotOverlap()
        {
            foreach (float[] s in Screens)
                Assert.IsTrue(HudLayoutRules.TopClustersFitAndClear(s[0], s[1]), s[0] + "x" + s[1]);
        }

        [Test]
        public void TopLeft_StaysInTheTopLeftCornerWithMargin()
        {
            foreach (float[] s in Screens)
            {
                var tl = HudLayoutRules.TopLeftRect(s[0], s[1]);
                Assert.AreEqual(HudLayoutRules.ScreenMargin, tl.XMin, 1e-3f);
                Assert.AreEqual(s[1] - HudLayoutRules.ScreenMargin, tl.YMax, 1e-3f);
                Assert.IsTrue(HudLayoutRules.InsideSafeArea(tl, s[0], s[1], HudLayoutRules.ScreenMargin));
            }
        }

        [Test]
        public void TopRight_PauseIsAtLeastMinTouchTall_AndSitsBesideTheInfoBox()
        {
            foreach (float[] s in Screens)
            {
                var pause = HudLayoutRules.PauseButtonRect(s[0], s[1]);
                var info = HudLayoutRules.TopRightInfoRect(s[0], s[1]);
                Assert.GreaterOrEqual(pause.Height, UiKitMetrics.MinTouch);
                Assert.GreaterOrEqual(pause.Width, UiKitMetrics.MinTouch);
                Assert.AreEqual(HudLayoutRules.ClusterGap, pause.XMin - info.XMax, 1e-3f);
                Assert.AreEqual(pause.YMin, info.YMin, 1e-3f);
            }
        }

        [Test]
        public void BuffBadge_SitsBelowTheInfoBoxAndPause_WithoutOverlap()
        {
            foreach (float[] s in Screens)
            {
                var buff = HudLayoutRules.BuffBadgeRect(s[0], s[1]);
                var info = HudLayoutRules.TopRightInfoRect(s[0], s[1]);
                var pause = HudLayoutRules.PauseButtonRect(s[0], s[1]);
                Assert.LessOrEqual(buff.YMax, info.YMin);
                Assert.IsFalse(HudLayoutRules.Overlaps(buff, info));
                Assert.IsFalse(HudLayoutRules.Overlaps(buff, pause));
            }
        }

        [Test]
        public void TopClusters_DoNotFit_WhenTheSafeAreaIsTooNarrow()
        {
            Assert.IsFalse(HudLayoutRules.TopClustersFitAndClear(600f, 720f));
        }

        [Test]
        public void TopLeftCluster_NeverReachesTheHotbarOrTalkZone()
        {
            foreach (float[] s in Screens)
            {
                var tl = HudLayoutRules.TopLeftRect(s[0], s[1]);
                var tray = HudLayoutRules.HotbarTrayRect(s[0]);
                Assert.IsFalse(HudLayoutRules.Overlaps(tl, tray), s[0] + "x" + s[1]);
            }
        }
    }
}
