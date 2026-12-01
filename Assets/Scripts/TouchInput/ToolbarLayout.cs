namespace ProjectFrontier.TouchInput
{
    /// <summary>
    /// Bottom toolbar placement (#96) in canvas reference pixels (1280x720), measured from the bottom-left corner of the
    /// safe area. It starts right of the left joystick zone and is hidden while the combat buttons show.
    /// </summary>
    public static class ToolbarLayout
    {
        public const float Left = CombatButtonLayout.JoystickZoneWidth + 8f;
        public const float Bottom = CombatButtonLayout.Margin;
        public const float ButtonSize = CombatButtonLayout.MinTouchSize;
        public const float Gap = 8f;
        /// <summary>Tool slots plus the BAG toggle as the last button.</summary>
        public const int ButtonCount = 5;

        public static float ButtonLeft(int index) => Left + index * (ButtonSize + Gap);
        /// <summary>From-left edge for the optional left-hand layout; right-hand mode is unchanged (#159).</summary>
        public static float ButtonLeft(int index, bool leftHand) =>
            LeftHandLayout.MirrorLeftEdge(ButtonLeft(index), ButtonSize, leftHand);
        public static float Right => ButtonLeft(ButtonCount - 1) + ButtonSize;
        public static float Width => Right - Left;
    }
}
