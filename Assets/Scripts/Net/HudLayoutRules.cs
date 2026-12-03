using System;

namespace ProjectFrontier.Net
{
    /// <summary>
    /// Pure 1280x720 safe-area layout rules for the decluttered 3-cluster gameplay HUD (#197 step 5):
    /// top-left status cluster (Farmer Name, HP, Energy), top-right clock/day/gold box + PAUSE (+ optional buff badge),
    /// and bottom-centred 9-cell hotbar (8 tools + BAG). Coordinates use bottom-left safe-area origin so every check
    /// is EditMode-testable across 16:9 and ~20:9 screens without engine types.
    /// </summary>
    public static class HudLayoutRules
    {
        public readonly struct RectBox
        {
            public readonly float X;
            public readonly float Y;
            public readonly float Width;
            public readonly float Height;

            public float XMin => X;
            public float YMin => Y;
            public float XMax => X + Width;
            public float YMax => Y + Height;

            public RectBox(float x, float y, float width, float height)
            {
                X = x;
                Y = y;
                Width = width;
                Height = height;
            }
        }

        public const float ScreenMargin = UiKitMetrics.SectionGap; // 16
        public const float ClusterGap = UiKitMetrics.Gap;          // 8

        // Top-left unified status cluster (Farmer Name + HP bar + Energy bar).
        public const float TopLeftWidth = 280f;
        public const float TopLeftHeight = 112f;
        public const float TopLeftPadX = 14f;
        public const float TopLeftBarWidth = 140f;
        public const float TopLeftBarHeight = 18f;

        // Top-right cluster (Clock/Day/Gold box + PAUSE button, plus optional active potion buff badge below).
        public const float PauseWidth = 116f;
        public const float PauseHeight = UiKitMetrics.MinTouch;    // 84
        public const float InfoBoxWidth = 264f;
        public const float InfoBoxHeight = UiKitMetrics.MinTouch;  // 84
        public const float InfoBoxRightInset = ScreenMargin + PauseWidth + ClusterGap; // 140
        public const float BuffBadgeWidth = InfoBoxWidth + ClusterGap + PauseWidth;    // 388
        public const float BuffBadgeHeight = 32f;
        public const float BuffBadgeTopInset = ScreenMargin + InfoBoxHeight + ClusterGap; // 108

        // Bottom 9-cell hotbar (8 tool slots + BAG, owner decision #3).
        public const int HotbarToolSlots = 8;
        public const int HotbarCellCount = 9;
        public const float HotbarBottom = ScreenMargin;            // 16
        public const float HotbarGap = UiKitMetrics.Gap;           // 8
        public const float HotbarTrayPad = 6f;
        public const float HotbarSideReserve = 230f;               // clears TALK on both sides
        public const float HotbarMaxBarWidth = 856f;               // caps slot size at 88 so tray clears joystick rest ring

        // Floating joystick rest ring & bottom-right TALK button geometry from FrontierSceneBuilder (1280x720 safe area).
        public const float JoystickRestSize = 176f;
        public const float JoystickRestLeft = 150f;
        public const float JoystickRestBottom = 120f;
        public const float TalkRightInset = 36f;
        public const float TalkBottom = 44f;
        public const float TalkWidth = 148f;
        public const float TalkHeight = 92f;

        public static float HotbarAvailableWidth(float safeWidth)
            => Math.Min(Math.Max(0f, safeWidth - 2f * HotbarSideReserve), HotbarMaxBarWidth);

        public static float HotbarSlotSize(float safeWidth)
            => UiKitMetrics.HotbarSlotSize(HotbarAvailableWidth(safeWidth), HotbarCellCount);

        public static bool HotbarFits(float safeWidth)
            => UiKitMetrics.HotbarFits(HotbarAvailableWidth(safeWidth), HotbarCellCount);

        public static float HotbarStripWidth(float safeWidth)
        {
            float slot = HotbarSlotSize(safeWidth);
            return slot <= 0f ? 0f : HotbarCellCount * slot + (HotbarCellCount - 1) * HotbarGap;
        }

        public static float HotbarStripLeft(float safeWidth)
            => (safeWidth - HotbarStripWidth(safeWidth)) * 0.5f;

        public static RectBox HotbarCellRect(int index, float safeWidth, bool leftHand)
        {
            float slot = HotbarSlotSize(safeWidth);
            float rightHandX = HotbarStripLeft(safeWidth) + index * (slot + HotbarGap);
            float x = leftHand ? safeWidth - rightHandX - slot : rightHandX;
            return new RectBox(x, HotbarBottom, slot, slot);
        }

        public static RectBox HotbarTrayRect(float safeWidth)
        {
            float slot = HotbarSlotSize(safeWidth);
            float w = HotbarStripWidth(safeWidth) + HotbarTrayPad * 2f;
            float h = slot + HotbarTrayPad * 2f;
            return new RectBox((safeWidth - w) * 0.5f, HotbarBottom - HotbarTrayPad, w, h);
        }

        public static RectBox TopLeftRect(float safeWidth, float safeHeight)
            => new RectBox(ScreenMargin, safeHeight - ScreenMargin - TopLeftHeight, TopLeftWidth, TopLeftHeight);

        public static RectBox PauseButtonRect(float safeWidth, float safeHeight)
            => new RectBox(safeWidth - ScreenMargin - PauseWidth, safeHeight - ScreenMargin - PauseHeight, PauseWidth, PauseHeight);

        public static RectBox TopRightInfoRect(float safeWidth, float safeHeight)
            => new RectBox(safeWidth - InfoBoxRightInset - InfoBoxWidth, safeHeight - ScreenMargin - InfoBoxHeight, InfoBoxWidth, InfoBoxHeight);

        public static RectBox BuffBadgeRect(float safeWidth, float safeHeight)
            => new RectBox(safeWidth - ScreenMargin - BuffBadgeWidth, safeHeight - BuffBadgeTopInset - BuffBadgeHeight, BuffBadgeWidth, BuffBadgeHeight);

        public static RectBox JoystickRestRingRect(float safeWidth, bool leftHand)
        {
            float x = leftHand ? safeWidth - JoystickRestLeft - JoystickRestSize : JoystickRestLeft;
            return new RectBox(x, JoystickRestBottom, JoystickRestSize, JoystickRestSize);
        }

        public static RectBox TalkButtonRect(float safeWidth, bool leftHand)
        {
            float x = leftHand ? TalkRightInset : safeWidth - TalkRightInset - TalkWidth;
            return new RectBox(x, TalkBottom, TalkWidth, TalkHeight);
        }

        public static bool Overlaps(RectBox a, RectBox b)
            => a.XMin < b.XMax && b.XMin < a.XMax && a.YMin < b.YMax && b.YMin < a.YMax;

        public static bool InsideSafeArea(RectBox r, float safeWidth, float safeHeight, float margin = 0f)
            => r.Width > 0f && r.Height > 0f
                && r.XMin >= margin && r.XMax <= safeWidth - margin
                && r.YMin >= margin && r.YMax <= safeHeight - margin;

        public static bool TopClustersFitAndClear(float safeWidth, float safeHeight)
        {
            RectBox tl = TopLeftRect(safeWidth, safeHeight);
            RectBox info = TopRightInfoRect(safeWidth, safeHeight);
            RectBox pause = PauseButtonRect(safeWidth, safeHeight);
            RectBox buff = BuffBadgeRect(safeWidth, safeHeight);
            return InsideSafeArea(tl, safeWidth, safeHeight, ScreenMargin)
                && InsideSafeArea(info, safeWidth, safeHeight, ScreenMargin)
                && InsideSafeArea(pause, safeWidth, safeHeight, ScreenMargin)
                && InsideSafeArea(buff, safeWidth, safeHeight, ScreenMargin)
                && !Overlaps(tl, info)
                && !Overlaps(tl, pause)
                && !Overlaps(tl, buff)
                && !Overlaps(info, pause)
                && !Overlaps(info, buff)
                && !Overlaps(pause, buff)
                && (info.XMin - tl.XMax) >= UiKitMetrics.SectionGap;
        }

        public static bool HotbarClearsJoystickAndTalk(float safeWidth, float safeHeight, bool leftHand)
        {
            if (!HotbarFits(safeWidth)) return false;
            RectBox tray = HotbarTrayRect(safeWidth);
            if (!InsideSafeArea(tray, safeWidth, safeHeight, 0f)) return false;
            RectBox joy = JoystickRestRingRect(safeWidth, leftHand);
            RectBox talk = TalkButtonRect(safeWidth, leftHand);
            if (Overlaps(tray, joy) || Overlaps(tray, talk)) return false;
            for (int i = 0; i < HotbarCellCount; i++)
            {
                RectBox cell = HotbarCellRect(i, safeWidth, leftHand);
                if (!InsideSafeArea(cell, safeWidth, safeHeight, 0f)) return false;
                if (Overlaps(cell, joy) || Overlaps(cell, talk)) return false;
            }
            return true;
        }
    }
}
