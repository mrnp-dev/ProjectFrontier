using System;

namespace ProjectFrontier.Net
{
    /// <summary>
    /// Pure UI-kit numbers (#197 step 0). Canvas reference is 1280x720 (match 0.5), so one canvas unit is about 1/1.75 dp on a
    /// ~411 dp-tall phone. No engine types so it is EditMode-testable.
    /// </summary>
    public static class UiKitMetrics
    {
        public const float ReferenceWidth = 1280f;
        public const float ReferenceHeight = 720f;

        /// <summary>48 dp touch target expressed in canvas units (48 dp * 720 / ~411 dp).</summary>
        public const float MinTouch = 84f;

        /// <summary>Spacing grid: panel padding, gap between targets, section gap.</summary>
        public const float Pad = 8f;
        public const float Gap = 8f;
        public const float SectionGap = 16f;

        public const float MaxHotbarSlot = 96f;

        /// <summary>Hotbar cell size for <paramref name="cells"/> cells in <paramref name="availableWidth"/>: as large as fits, capped at <see cref="MaxHotbarSlot"/>.</summary>
        public static float HotbarSlotSize(float availableWidth, int cells)
        {
            if (cells <= 0 || availableWidth <= 0f) return 0f;
            float fit = (availableWidth - Gap * (cells - 1)) / cells;
            return Math.Max(0f, Math.Min(MaxHotbarSlot, fit));
        }

        /// <summary>True when every cell can stay at least <see cref="MinTouch"/> wide.</summary>
        public static bool HotbarFits(float availableWidth, int cells) => HotbarSlotSize(availableWidth, cells) >= MinTouch;

        /// <summary>Canvas width for a screen aspect at the 720-high reference (match 0.5 gives a width between 1280 and the pure-height width; this is the pure-height width, the widest case).</summary>
        public static float CanvasWidth(float screenWidth, float screenHeight) => screenHeight <= 0f ? 0f : ReferenceHeight * screenWidth / screenHeight;

        /// <summary>Width left for centred content once both side insets are removed.</summary>
        public static float AvailableWidth(float canvasWidth, float insetLeft, float insetRight) => Math.Max(0f, canvasWidth - insetLeft - insetRight);

        /// <summary>A control height is raised to the touch minimum.</summary>
        public static float TouchHeight(float requested) => Math.Max(requested, MinTouch);
    }
}
