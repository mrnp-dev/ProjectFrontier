using UnityEngine;

namespace ProjectFrontier.TouchInput
{
    /// <summary>
    /// Pure, allocation-free mirror rules for the optional left-hand touch layout (#159). The right-hand layout is the
    /// existing one; left-hand mode mirrors the whole touch HUD (joystick zone, combat cluster, toolbar, TALK button)
    /// from the lower-left/lower-right to the opposite side while the top-left energy module stays put.
    /// All values are canvas reference pixels (1280x720) measured from the bottom-left of the safe area unless noted.
    /// </summary>
    public static class LeftHandLayout
    {
        public const float CanvasWidth = CombatButtonLayout.CanvasWidth;

        /// <summary>Mirrors a rect stored as a from-left edge. Right-hand mode returns it unchanged.</summary>
        public static float MirrorLeftEdge(float leftEdge, float width, bool leftHand)
            => leftHand ? CanvasWidth - leftEdge - width : leftEdge;

        /// <summary>
        /// Converts a combat rect stored as an offset from the RIGHT edge into its from-left edge. In left-hand mode
        /// the same rect sits at its old right offset measured from the left edge.
        /// </summary>
        public static float CombatLeftEdge(float rightOffset, float width, bool leftHand)
            => leftHand ? rightOffset : CanvasWidth - rightOffset - width;

        /// <summary>
        /// Ring position relative to the zone's anchor. The ring anchors to the zone's bottom-left in right-hand mode
        /// and to its bottom-right in left-hand mode, so the mirrored x is negative for a non-centred ring.
        /// </summary>
        public static Vector2 RingAnchoredPosition(Vector2 centreFromLeftCorner, float zoneWidth, bool leftHand)
            => leftHand ? new Vector2(-(zoneWidth - centreFromLeftCorner.x), centreFromLeftCorner.y) : centreFromLeftCorner;

        /// <summary>Left edge of the joystick zone anchor (lower 40% of the width in right-hand mode).</summary>
        public static float JoystickZoneAnchorMinX(bool leftHand) => leftHand ? 0.6f : 0f;

        /// <summary>Right edge of the joystick zone anchor (lower 40% of the width in right-hand mode).</summary>
        public static float JoystickZoneAnchorMaxX(bool leftHand) => leftHand ? 1f : 0.4f;
    }
}
