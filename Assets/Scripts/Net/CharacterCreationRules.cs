namespace ProjectFrontier.Net
{
    /// <summary>
    /// Pure card-local layout constants and fit helpers for CharacterCreationPanel (#197).
    /// Every interactive control sits inside the fixed-size framed card (parented under UiKit.SafeRoot), so geometry is
    /// aspect-independent across 16:9 (1280x720) and ~20:9 (1560x720) without mixing screen percent anchors and fixed widths.
    /// </summary>
    public static class CharacterCreationRules
    {
        public const float CardWidth = 960f;
        public const float CardHeight = 540f;
        public const float CardPad = 32f;
        public const float InnerWidth = CardWidth - CardPad * 2f;
        public const float InnerHeight = CardHeight - CardPad * 2f;
        public const float ColumnGap = 32f;

        public const float TitleY = 216f;
        public const float TitleHeight = 44f;
        public const float DividerY = 184f;
        public const float DividerHeight = 4f;

        public const float PreviewWidth = 280f;
        public const float PreviewHeight = 304f;
        public const float PreviewX = -InnerWidth * 0.5f + PreviewWidth * 0.5f;
        public const float PreviewY = 14f;

        public const float RightColWidth = InnerWidth - PreviewWidth - ColumnGap;
        public const float RightColX = InnerWidth * 0.5f - RightColWidth * 0.5f;
        public const float LabelHeight = 30f;
        public const float NameLabelY = 151f;
        public const float NameFieldY = 86f;
        public const float NameFieldHeight = UiKitMetrics.MinTouch;
        public const float MessageY = 21f;
        public const float MessageHeight = 30f;
        public const float LookLabelY = -31f;
        public const float LookRowY = -96f;
        public const float LookRowHeight = UiKitMetrics.MinTouch;

        public const float LookArrowWidth = UiKitMetrics.MinTouch;
        public const float LookInnerGap = UiKitMetrics.SectionGap;
        public const float LookDisplayWidth = RightColWidth - 2f * LookArrowWidth - 2f * LookInnerGap;
        public const float LookPrevX = RightColX - RightColWidth * 0.5f + LookArrowWidth * 0.5f;
        public const float LookDisplayX = RightColX;
        public const float LookNextX = RightColX + RightColWidth * 0.5f - LookArrowWidth * 0.5f;

        public const float ActionButtonWidth = 240f;
        public const float ActionButtonHeight = UiKitMetrics.MinTouch;
        public const float BottomRowY = -InnerHeight * 0.5f + ActionButtonHeight * 0.5f;
        public const float BackX = -InnerWidth * 0.5f + ActionButtonWidth * 0.5f;
        public const float CreateX = InnerWidth * 0.5f - ActionButtonWidth * 0.5f;

        /// <summary>True when the framed card fits inside the safe area with at least <see cref="UiKitMetrics.Pad"/> margin on every side.</summary>
        public static bool CardFits(float availableWidth, float availableHeight)
            => availableWidth >= CardWidth + UiKitMetrics.Pad * 2f && availableHeight >= CardHeight + UiKitMetrics.Pad * 2f;

        /// <summary>Vertical gap in canvas units between the bottom of an upper rect and the top of a lower rect.</summary>
        public static float VerticalGap(float upperY, float upperHeight, float lowerY, float lowerHeight)
            => (upperY - upperHeight * 0.5f) - (lowerY + lowerHeight * 0.5f);

        /// <summary>Horizontal gap in canvas units between the right edge of a left rect and the left edge of a right rect.</summary>
        public static float HorizontalGap(float leftX, float leftWidth, float rightX, float rightWidth)
            => (rightX - rightWidth * 0.5f) - (leftX + leftWidth * 0.5f);

        /// <summary>True when a card-local rect lies completely inside the padded inner area of the card.</summary>
        public static bool InsideInnerBounds(float cx, float cy, float width, float height)
        {
            float halfW = InnerWidth * 0.5f;
            float halfH = InnerHeight * 0.5f;
            return cx - width * 0.5f >= -halfW && cx + width * 0.5f <= halfW
                && cy - height * 0.5f >= -halfH && cy + height * 0.5f <= halfH;
        }
    }
}
