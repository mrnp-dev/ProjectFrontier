namespace ProjectFrontier.Net
{
    public enum HomeBackResult { ShowQuitHint, Quit }

    /// <summary>
    /// Pure rules for the Home screen (#147): what the status line says, whether Play is allowed, the Play/Continue label,
    /// and the Android back-button guard. No engine types; every string is a constant (no allocation).
    /// Play/Continue stays slot-agnostic so the save-slot screen (#148) can sit behind it.
    /// </summary>
    public static class HomeScreenRules
    {
        public const string StatusChecking = "Connecting...";
        public const string StatusOnline = "Online";
        public const string StatusDegraded = "Online (connection unstable)";
        public const string StatusReconnecting = "Reconnecting...";
        public const string StatusNoInternet = "Offline: connect to the internet to play";
        public const string StatusSignInFailed = "Can't reach the game servers";
        public const string StatusSignedOut = "Signed out";
        public const string StatusAiUnreachable = "Can't reach the villagers";
        public const string QuitHint = "Press back again to quit";
        /// <summary>Two back presses within this many seconds quit.</summary>
        public const double BackQuitWindowSeconds = 2.0;

        /// <summary>Canvas-unit layout. ReferenceHeight 640 is the shortest canvas height at ~20:9 (720 / sqrt(2.22 / 1.78)), the worst case for percent anchors: vertical anchors of the button stack and the status line, and button heights.</summary>
        public const float PlayAnchorY = 0.37f, SettingsAnchorY = 0.225f, QuitAnchorY = 0.08f, StatusAnchorY = 0.469f;
        public const float PlayHeight = 84f, SecondaryHeight = 84f, StatusHeight = 24f, BannerHeight = 150f, ReferenceHeight = 640f;

        /// <summary>Status chip frame and the symmetric inner padding that keeps the text vertically centred with visible space at the frame edges (#210).</summary>
        public const float StatusWidth = 560f, StatusPadX = UiKitMetrics.Pad, StatusPadY = 4f;
        public static float StatusInnerHeight => StatusHeight - StatusPadY * 2f;

        /// <summary>Logo plank (#208): top centre of the safe area, above the status chip. Text placeholder until the logo art slot (menu_logo) is filled.</summary>
        public const float BannerAnchorY = 0.78f, BannerWidth = 700f;

        /// <summary>Notice line (#207, #208): sign-in failure message and the "press back again" hint. Sits in the free band between the logo plank and the status chip, never over the QUIT/SETTINGS/PLAY stack or the Playing offline chip.</summary>
        public const float NoticeAnchorY = 0.575f, NoticeHeight = 30f, NoticeWidth = 520f;

        /// <summary>Vertical gap (canvas units) between the bottom of the upper rect and the top of the lower rect, each given by centre anchor (0..1 of ReferenceHeight) and height. Negative = overlap.</summary>
        public static float VerticalGap(float upperAnchor, float upperHeight, float lowerAnchor, float lowerHeight)
            => StackGap(upperAnchor, upperHeight, lowerAnchor, lowerHeight);

        /// <summary>
        /// Horizontal gap between the logo plank's right edge and SIGN IN's left edge for a safe-area width in canvas units (banner centred, SIGN IN
        /// anchored to the right edge with SignInMargin). 16:9 gives the narrowest width (1280), so that is the worst case.
        /// </summary>
        public static float SignInGapToBanner(float safeWidth)
            => (safeWidth - SignInMargin - SignInWidth) - (safeWidth * 0.5f + BannerWidth * 0.5f);

        /// <summary>SIGN IN (#191, shown only while signed out): a corner button anchored to the top-right of the safe area, clear of the banner, status chip and button stack. Canvas units.</summary>
        public const float SignInWidth = 240f, SignInHeight = 84f, SignInMargin = 16f;

        /// <summary>Gap in canvas units between two stacked buttons given their centre anchors and heights.</summary>
        public static float StackGap(float upperAnchor, float upperHeight, float lowerAnchor, float lowerHeight)
            => (upperAnchor - lowerAnchor) * ReferenceHeight - (upperHeight + lowerHeight) * 0.5f;

        public static bool CanPlay(ConnectionState state) => state == ConnectionState.Online || state == ConnectionState.Degraded;

        public static string PlayLabel(bool hasProgress) => hasProgress ? "CONTINUE" : "PLAY";

        public static string Status(ConnectionState state, StartupBlockReason reason, bool localPlay)
            => localPlay ? LocalPlayRules.StatusOffline : Status(state, reason);

        public static string Status(ConnectionState state, StartupBlockReason reason)
        {
            switch (state)
            {
                case ConnectionState.Online: return StatusOnline;
                case ConnectionState.Degraded: return StatusDegraded;
                case ConnectionState.Reconnecting: return StatusReconnecting;
                case ConnectionState.Blocked:
                    switch (reason)
                    {
                        case StartupBlockReason.NoInternet: return StatusNoInternet;
                        case StartupBlockReason.AiUnreachable: return StatusAiUnreachable;
                        case StartupBlockReason.SignedOut: return StatusSignedOut;
                        default: return StatusSignInFailed;
                    }
                default: return StatusChecking;
            }
        }

        /// <summary>Back on Home: first press shows a hint, a second press inside the window quits.</summary>
        public static HomeBackResult OnBack(ref double lastBackTime, double now)
        {
            bool quit = lastBackTime >= 0 && now - lastBackTime <= BackQuitWindowSeconds;
            lastBackTime = quit ? -1 : now;
            return quit ? HomeBackResult.Quit : HomeBackResult.ShowQuitHint;
        }
    }
}
