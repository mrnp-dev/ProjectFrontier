using System;

namespace ProjectFrontier.TouchInput
{
    /// <summary>
    /// Bottom hotbar placement (#96, updated for #197 step 5 owner decision #3: 8 tool slots + BAG = 9 cells)
    /// in canvas reference pixels (1280x720), bottom-centred inside the safe area so all 9 cells stay >= 84 px (48 dp)
    /// and clear both the floating joystick rest ring (y >= 120) and the bottom-right TALK button in both hands.
    /// Hidden while the combat buttons show.
    /// </summary>
    public static class ToolbarLayout
    {
        /// <summary>Tool slots (8) plus the BAG toggle as the 9th button.</summary>
        public const int ButtonCount = 9;
        public const float Bottom = CombatButtonLayout.Margin; // 16
        public const float Gap = 8f;
        public const float MinTouchSize = 84f;                 // matches UiKitMetrics.MinTouch
        public const float MaxButtonSize = 96f;                // matches UiKitMetrics.MaxHotbarSlot
        public const float TrayPad = 6f;
        public const float SideReserve = 230f;                 // clears TALK on both sides
        public const float MaxBarWidth = 856f;                 // caps slot size at 88 so tray clears joystick rest ring

        public const float ButtonSize = MinTouchSize;          // exact 1280-wide reference cell size
        public const float Left = (CombatButtonLayout.CanvasWidth - (ButtonCount * ButtonSize + (ButtonCount - 1) * Gap)) * 0.5f;

        // Rest ring and TALK geometry for EditMode clearance checks.
        public const float JoystickRestSize = 176f;
        public const float JoystickRestLeft = 150f;
        public const float JoystickRestBottom = 120f;
        public const float TalkRightInset = 36f;
        public const float TalkBottom = 44f;
        public const float TalkWidth = 148f;
        public const float TalkHeight = 92f;

        public static float SlotSize(float safeWidth)
        {
            float avail = Math.Min(Math.Max(0f, safeWidth - 2f * SideReserve), MaxBarWidth);
            if (avail <= 0f) return 0f;
            float fit = (avail - Gap * (ButtonCount - 1)) / ButtonCount;
            return Math.Max(0f, Math.Min(MaxButtonSize, fit));
        }

        public static float StripWidth(float safeWidth)
        {
            float size = SlotSize(safeWidth);
            return size <= 0f ? 0f : ButtonCount * size + (ButtonCount - 1) * Gap;
        }

        public static float StripLeft(float safeWidth) => (safeWidth - StripWidth(safeWidth)) * 0.5f;

        public static float ButtonLeft(int index) => Left + index * (ButtonSize + Gap);

        /// <summary>From-left edge for the optional left-hand layout; right-hand mode is unchanged (#159).</summary>
        public static float ButtonLeft(int index, bool leftHand) =>
            LeftHandLayout.MirrorLeftEdge(ButtonLeft(index), ButtonSize, leftHand);

        /// <summary>From-left edge for an arbitrary safe-area width (16:9 or ~20:9).</summary>
        public static float ButtonLeft(int index, float safeWidth, bool leftHand)
        {
            float size = SlotSize(safeWidth);
            float right = StripLeft(safeWidth) + index * (size + Gap);
            return leftHand ? safeWidth - right - size : right;
        }

        public static float Right => ButtonLeft(ButtonCount - 1) + ButtonSize;
        public static float Width => Right - Left;
    }
}
