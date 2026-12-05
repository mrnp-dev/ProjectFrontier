using System;

namespace ProjectFrontier.Net
{
    /// <summary>
    /// Pure rules for the menu stage (#208): a full-screen sky backdrop (gradient, drifting clouds, two hill silhouettes) that sits
    /// behind Home, the slot list, character creation and Home settings while the world is hidden. No engine types, no allocation.
    /// The view (MenuStage) feeds these numbers into runtime-built UI; the swappable art slot names live here so they are pinned by tests.
    /// </summary>
    public static class MenuStageRules
    {
        // ----- Art slots: a sprite with this name replaces the procedural placeholder, no code change (see MenuArt) -----
        public const string ArtLogo = "menu_logo";
        public const string ArtSky = "menu_sky";
        public const string ArtClouds = "menu_clouds";
        public const string ArtHillsFar = "menu_hills_far";
        public const string ArtHillsNear = "menu_hills_near";
        public const string ArtButtonFrame = "menu_button_frame";
        public const string ArtPanelFrame = "menu_panel_frame";

        /// <summary>Resources folder the runtime loads art from (a player build can only load Resources). In the Editor, Assets/Art/Menu is also searched.</summary>
        public const string ResourcesFolder = "MenuArt";
        public const string EditorFolder = "Assets/Art/Menu";

        public static readonly string[] ArtSlotNames =
        {
            ArtLogo, ArtSky, ArtClouds, ArtHillsFar, ArtHillsNear, ArtButtonFrame, ArtPanelFrame,
        };

        public static string ResourcePath(string slot) => ResourcesFolder + "/" + slot;

        // ----- Sky gradient (top -> bottom), 0..1 channels -----
        public const float SkyTopR = 0.30f, SkyTopG = 0.58f, SkyTopB = 0.86f;
        public const float SkyBottomR = 0.80f, SkyBottomG = 0.91f, SkyBottomB = 0.93f;

        /// <summary>Sky colour at height t (0 = bottom of the screen, 1 = top), clamped.</summary>
        public static void SkyAt(float t, out float r, out float g, out float b)
        {
            t = Clamp01(t);
            r = SkyBottomR + (SkyTopR - SkyBottomR) * t;
            g = SkyBottomG + (SkyTopG - SkyBottomG) * t;
            b = SkyBottomB + (SkyTopB - SkyBottomB) * t;
        }

        // ----- Clouds -----
        public const int CloudCount = 5;
        public const float CloudWidth = 220f, CloudHeight = 64f;   // canvas units
        private static readonly float[] CloudY = { 0.82f, 0.70f, 0.90f, 0.62f, 0.76f };          // fraction of screen height (centre)
        private static readonly float[] CloudSpeed = { 14f, 9f, 6f, 11f, 7f };                    // canvas units / second, all drift right
        private static readonly float[] CloudPhase = { 0.05f, 0.31f, 0.52f, 0.68f, 0.90f };      // start offset as a fraction of the travel span
        private static readonly float[] CloudScale = { 1.0f, 0.75f, 0.55f, 0.9f, 0.65f };

        public static float CloudYFraction(int index) => CloudY[Wrap(index, CloudCount)];
        public static float CloudSizeScale(int index) => CloudScale[Wrap(index, CloudCount)];

        /// <summary>Total horizontal travel of a cloud: it enters fully off the left edge and leaves fully off the right edge.</summary>
        public static float CloudSpan(float screenWidth, float cloudWidth) => Math.Max(1f, screenWidth) + 2f * Math.Max(0f, cloudWidth);

        /// <summary>Cloud centre X (canvas units, 0 = left edge of the screen) after <paramref name="seconds"/>. Wraps around; never NaN for finite input.</summary>
        public static float CloudX(int index, float seconds, float screenWidth, float cloudWidth)
        {
            int i = Wrap(index, CloudCount);
            float span = CloudSpan(screenWidth, cloudWidth * CloudScale[i]);
            float travelled = (CloudPhase[i] * span + Math.Max(0f, seconds) * CloudSpeed[i]) % span;
            return travelled - cloudWidth * CloudScale[i] * 0.5f;   // starts with the cloud's right edge at the left screen edge
        }

        // ----- Hills -----
        public const int HillLayers = 2;
        public const float HillMin = 0.18f, HillMax = 0.95f;

        /// <summary>Silhouette height (0..1 of the layer's texture height) at horizontal position x01 (0..1). Layer 0 = far (taller, slower), 1 = near.</summary>
        public static float HillHeight01(int layer, float x01)
        {
            x01 = Clamp01(x01);
            const float tau = 6.2831853f;
            float h;
            if (layer <= 0)
                h = 0.62f + 0.22f * (float)Math.Sin(x01 * tau * 1.3f + 0.6f) + 0.10f * (float)Math.Sin(x01 * tau * 3.1f + 2.0f);
            else
                h = 0.50f + 0.24f * (float)Math.Sin(x01 * tau * 1.9f + 3.2f) + 0.12f * (float)Math.Sin(x01 * tau * 4.3f + 0.4f);
            return h < HillMin ? HillMin : (h > HillMax ? HillMax : h);
        }

        /// <summary>Hill layer occupies this much of the screen height at the bottom (far, near).</summary>
        public static float HillScreenFraction(int layer) => layer <= 0 ? 0.46f : 0.30f;

        // ----- Pages (see MenuPages) -----
        /// <summary>Alpha of the dark veil the slot list, creation and map pages put over the backdrop: enough for white text, still clearly the sky behind.</summary>
        public const float PanelScrimAlpha = 0.40f;
        /// <summary>The backdrop shows on every menu page and never over a run. Same rule as MenuPages.StageVisible, by state.</summary>
        public static bool StageVisible(bool atMenu) => atMenu;

        /// <summary>The world (camera culling, world scripts) is live only when the stage is not.</summary>
        public static bool WorldLive(bool atMenu) => !atMenu;

        /// <summary>
        /// Sleep (day rollover) is a Running-only action (#224). With no game loop (isolated component, tests) it stays allowed.
        /// Ready is the menu stage and must stay inert; Paused, connection loss and run end never sleep.
        /// </summary>
        public static bool SleepAllowed(bool hasLoop, bool running) => !hasLoop || running;

        /// <summary>
        /// A loaded raid ticks only while the world is live (#224): never at the menu stage. Pause and connection hold are
        /// checked separately by the raid manager.
        /// </summary>
        public static bool RaidMayTick(bool atMenu) => WorldLive(atMenu);

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static int Wrap(int i, int n) { i %= n; return i < 0 ? i + n : i; }
    }
}
