using System;

namespace ProjectFrontier.Net
{
    /// <summary>The four pages of the tabbed Pause menu (Epic #197, step 6).</summary>
    public enum PauseTab
    {
        Resume = 0,
        Settings = 1,
        Account = 2,
        Quit = 3
    }

    /// <summary>
    /// Pure rules for the tabbed Pause / Settings menu: which tabs exist, the default tab, clamping, labels,
    /// and the canvas-unit layout budget. No engine types, so everything here is EditMode-testable.
    /// In-game Pause shows RESUME / SETTINGS / ACCOUNT / QUIT. Settings opened from Home shows only SETTINGS / ACCOUNT.
    /// </summary>
    public static class PauseMenuRules
    {
        private static readonly PauseTab[] InGameTabs = { PauseTab.Resume, PauseTab.Settings, PauseTab.Account, PauseTab.Quit };
        private static readonly PauseTab[] HomeTabs = { PauseTab.Settings, PauseTab.Account };

        // ---------------------------------------------------------------- tabs

        public static int TabCount(bool fromHome) => (fromHome ? HomeTabs : InGameTabs).Length;

        /// <summary>Tab at a bar position, or the default tab when the index is out of range.</summary>
        public static PauseTab TabAt(bool fromHome, int index)
        {
            var tabs = fromHome ? HomeTabs : InGameTabs;
            return index >= 0 && index < tabs.Length ? tabs[index] : DefaultTab(fromHome);
        }

        /// <summary>Position of the tab in the bar, or -1 when that tab is not shown in this mode.</summary>
        public static int IndexOf(bool fromHome, PauseTab tab)
        {
            var tabs = fromHome ? HomeTabs : InGameTabs;
            for (int i = 0; i < tabs.Length; i++)
                if (tabs[i] == tab) return i;
            return -1;
        }

        public static bool IsAvailable(PauseTab tab, bool fromHome) => IndexOf(fromHome, tab) >= 0;

        /// <summary>In-game opens on RESUME; Home opens on SETTINGS.</summary>
        public static PauseTab DefaultTab(bool fromHome) => fromHome ? PauseTab.Settings : PauseTab.Resume;

        /// <summary>A tab this mode does not show falls back to the default tab.</summary>
        public static PauseTab Clamp(PauseTab tab, bool fromHome) => IsAvailable(tab, fromHome) ? tab : DefaultTab(fromHome);

        /// <summary>Moves <paramref name="delta"/> bar positions from <paramref name="current"/>, clamped to the ends (no wrap).</summary>
        public static PauseTab Step(PauseTab current, int delta, bool fromHome)
        {
            int count = TabCount(fromHome);
            int idx = IndexOf(fromHome, current);
            if (idx < 0) idx = IndexOf(fromHome, DefaultTab(fromHome));
            idx += delta;
            if (idx < 0) idx = 0;
            if (idx > count - 1) idx = count - 1;
            return TabAt(fromHome, idx);
        }

        /// <summary>Armed two-tap confirms (Sign Out, Load Play Games save) must clear whenever the tab changes.</summary>
        public static bool ShouldResetConfirms(PauseTab from, PauseTab to) => from != to;

        public static string TabLabel(PauseTab tab)
        {
            switch (tab)
            {
                case PauseTab.Resume: return "RESUME";
                case PauseTab.Settings: return "SETTINGS";
                case PauseTab.Account: return "ACCOUNT";
                default: return "QUIT";
            }
        }

        /// <summary>Footer button: RESUME in-game, BACK when Settings was opened from Home.</summary>
        public static string FooterLabel(bool fromHome) => fromHome ? "BACK" : "RESUME";

        // ---------------------------------------------------------------- layout (canvas units, 720 reference height)

        public const float CardWidth = 1000f;
        public const float CardHeight = 600f;
        /// <summary>Gap kept between the card and the edge of the safe area.</summary>
        public const float EdgeMargin = 16f;
        public const float Pad = 16f;
        public const float Gap = 8f;
        public const float SectionGap = 24f;
        public const float TextRow = 28f;
        public const float SliderRow = 56f;

        /// <summary>Every button and tab is at least the 48 dp touch minimum.</summary>
        public static float ButtonHeight => UiKitMetrics.MinTouch;

        /// <summary>Height of the tab content area: card minus padding, tab bar, footer and the two gaps around the content.</summary>
        public static float ContentHeight => CardHeight - Pad - ButtonHeight - Gap - Gap - ButtonHeight - Pad;

        public static float ContentWidth => CardWidth - 2f * Pad;

        /// <summary>Width of one of the two Settings columns.</summary>
        public static float ColumnWidth => (ContentWidth - Pad) * 0.5f;

        /// <summary>Settings left column: 2x2 presets, details line (two lines), music slider, sfx slider.</summary>
        public static float SettingsLeftHeight => 2f * ButtonHeight + Gap + Gap + 2f * TextRow + Gap + SliderRow + Gap + SliderRow;

        /// <summary>Settings right column with CUSTOM expanded: 2x2 toggles, Pad gap, left-hand toggle, perf-overlay toggle.</summary>
        public static float SettingsRightHeight => 2f * ButtonHeight + Gap + Pad + ButtonHeight + Gap + ButtonHeight;

        /// <summary>Account page, normal state: status line, LINK PLAY GAMES, section gap, SIGN OUT.</summary>
        public static float AccountNormalHeight => TextRow + Gap + ButtonHeight + SectionGap + ButtonHeight;

        /// <summary>Account page with the save-conflict view: status, message, KEEP, LOAD, section gap, SIGN OUT.</summary>
        public static float AccountConflictHeight => TextRow + Gap + 2f * TextRow + Gap + ButtonHeight + Gap + ButtonHeight + SectionGap + ButtonHeight;

        /// <summary>Quit page: RESTART RUN, RETURN TO TITLE.</summary>
        public static float QuitHeight => ButtonHeight + SectionGap + ButtonHeight;

        public static bool CardFits(float availableWidth, float availableHeight) =>
            CardWidth + 2f * EdgeMargin <= availableWidth && CardHeight + 2f * EdgeMargin <= availableHeight;

        /// <summary>
        /// Uniform scale (0..1] that makes the card fit the available safe-area size; 1 when it already fits.
        /// Applied once on open, so there is no per-frame work.
        /// </summary>
        public static float FitScale(float availableWidth, float availableHeight)
        {
            float sx = (availableWidth - 2f * EdgeMargin) / CardWidth;
            float sy = (availableHeight - 2f * EdgeMargin) / CardHeight;
            float s = sx < sy ? sx : sy;
            if (s > 1f) return 1f;
            return s < 0.1f ? 0.1f : s;
        }

        /// <summary>Canvas width at match 0.5: 1280 * sqrt(aspect / (16:9)). 1280 on 16:9, about 1413 on 1560x720.</summary>
        public static float MatchedCanvasWidth(float screenW, float screenH)
        {
            if (screenW <= 0f || screenH <= 0f) return 0f;
            return UiKitMetrics.ReferenceWidth * (float)Math.Sqrt((screenW / screenH) / (UiKitMetrics.ReferenceWidth / UiKitMetrics.ReferenceHeight));
        }

        /// <summary>Canvas height at match 0.5: 720 / sqrt(aspect / (16:9)). 720 on 16:9, about 652 on 1560x720, so wide phones are SHORTER in canvas units.</summary>
        public static float MatchedCanvasHeight(float screenW, float screenH)
        {
            if (screenW <= 0f || screenH <= 0f) return 0f;
            return UiKitMetrics.ReferenceHeight / (float)Math.Sqrt((screenW / screenH) / (UiKitMetrics.ReferenceWidth / UiKitMetrics.ReferenceHeight));
        }

        /// <summary>True when the card fits a screen after the safe-area insets (given in canvas units) are removed.</summary>
        public static bool FitsScreen(float screenW, float screenH, float insetLeft, float insetRight, float insetTop, float insetBottom)
        {
            float w = MatchedCanvasWidth(screenW, screenH) - insetLeft - insetRight;
            float h = MatchedCanvasHeight(screenW, screenH) - insetTop - insetBottom;
            return CardFits(w, h);
        }
    }
}
