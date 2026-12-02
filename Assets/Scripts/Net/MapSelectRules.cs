using System;

namespace ProjectFrontier.Net
{
    /// <summary>
    /// Pure card-local layout constants and fit helpers for MapSelectPanel (#197).
    /// Every interactive control sits inside the fixed-size framed card (parented under UiKit.SafeRoot), so geometry is
    /// aspect-independent across 16:9 (1280x720) and ~20:9 (1560x720) without mixing screen percent anchors and fixed widths.
    /// </summary>
    public static class MapSelectRules
    {
        public const float CardWidth = 960f;
        public const float CardHeight = 540f;
        public const float CardPad = 32f;
        public const float InnerWidth = CardWidth - CardPad * 2f;
        public const float InnerHeight = CardHeight - CardPad * 2f;

        public const float TitleY = 216f;
        public const float TitleHeight = 44f;
        public const float DividerY = 184f;
        public const float DividerHeight = 4f;

        // Three side-by-side location cards across InnerWidth (3 * 280 + 2 * 28 = 896).
        public const float AreaCardWidth = 280f;
        public const float AreaCardHeight = 296f;
        public const float AreaCardGap = 28f;
        public const float AreaCardY = 14f;

        // Per-card child layout in card-local coordinates (-148..+148 vertical, -140..+140 horizontal).
        public const float AreaVignetteWidth = 236f;
        public const float AreaVignetteHeight = 120f;
        public const float AreaVignetteY = 68f;
        public const float IconMaxWidth = 144f;
        public const float IconMaxHeight = 96f;

        public const float AreaNameWidth = 248f;
        public const float AreaNameHeight = 40f;
        public const float AreaNameY = -24f;

        public const float AreaStatusWidth = 236f;
        public const float AreaStatusHeight = 72f;
        public const float AreaStatusY = -92f;

        public const float BackButtonWidth = 240f;
        public const float BackButtonHeight = UiKitMetrics.MinTouch;
        public const float BackX = 0f;
        public const float BackY = -InnerHeight * 0.5f + BackButtonHeight * 0.5f;

        public const string TitleText = "CHOOSE A MAP";
        public const string BackLabel = "BACK";
        public const string UnlockedActionLabel = "ENTER";

        /// <summary>Width of each location card when <paramref name="count"/> cards share <see cref="InnerWidth"/>.</summary>
        public static float AreaCardWidthFor(int count)
        {
            if (count <= 0) return 0f;
            if (count <= 3) return AreaCardWidth;
            return Math.Max(UiKitMetrics.MinTouch, (InnerWidth - AreaCardGap * (count - 1)) / count);
        }

        /// <summary>Horizontal centre of location card <paramref name="index"/> in a row of <paramref name="count"/> cards.</summary>
        public static float AreaCardX(int index, int count)
        {
            if (count <= 1) return 0f;
            float w = AreaCardWidthFor(count);
            float span = count * w + (count - 1) * AreaCardGap;
            return -span * 0.5f + w * 0.5f + index * (w + AreaCardGap);
        }

        /// <summary>Status pill text for an area on <paramref name="day"/>: CTA when unlocked, catalog hint when locked.</summary>
        public static string StatusText(AreaCatalog.Area area, int day)
            => AreaCatalog.IsUnlocked(area, day) ? UnlockedActionLabel : AreaCatalog.Hint(area, day);

        /// <summary>True when the framed card fits inside the safe area with at least <see cref="UiKitMetrics.Pad"/> margin on every side.</summary>
        public static bool CardFits(float availableWidth, float availableHeight)
            => availableWidth >= CardWidth + UiKitMetrics.Pad * 2f && availableHeight >= CardHeight + UiKitMetrics.Pad * 2f;

        /// <summary>Vertical gap in canvas units between the bottom of an upper rect and the top of a lower rect.</summary>
        public static float VerticalGap(float upperY, float upperHeight, float lowerY, float lowerHeight)
            => (upperY - upperHeight * 0.5f) - (lowerY + lowerHeight * 0.5f);

        /// <summary>Horizontal gap in canvas units between the right edge of a left rect and the left edge of a right rect.</summary>
        public static float HorizontalGap(float leftX, float leftWidth, float rightX, float rightWidth)
            => (rightX - rightWidth * 0.5f) - (leftX + leftWidth * 0.5f);

        /// <summary>True when a card-local rect lies completely inside the padded inner area of the outer framed card.</summary>
        public static bool InsideInnerBounds(float cx, float cy, float width, float height)
            => InsideBounds(cx, cy, width, height, InnerWidth, InnerHeight);

        /// <summary>True when a child rect lies completely inside a location card's usable interior (inset by 8-unit 9-slice border).</summary>
        public static bool InsideAreaCardBounds(float cx, float cy, float width, float height)
            => InsideBounds(cx, cy, width, height, AreaCardWidth - UiKitMetrics.Pad * 2f, AreaCardHeight - UiKitMetrics.Pad * 2f);

        private static bool InsideBounds(float cx, float cy, float width, float height, float boundsWidth, float boundsHeight)
        {
            float halfW = boundsWidth * 0.5f;
            float halfH = boundsHeight * 0.5f;
            return cx - width * 0.5f >= -halfW && cx + width * 0.5f <= halfW
                && cy - height * 0.5f >= -halfH && cy + height * 0.5f <= halfH;
        }
    }
}
