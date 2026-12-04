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
        public const float PlayHeight = 84f, SecondaryHeight = 84f, StatusHeight = 24f, BannerAnchorY = 0.62f, BannerHeight = 150f, ReferenceHeight = 640f;

        /// <summary>SIGN IN (#191, shown only while signed out): a corner button anchored to the top-right of the safe area, clear of the banner, status chip and button stack. Canvas units.</summary>
        public const float SignInWidth = 240f, SignInHeight = 84f, SignInMargin = 16f;

        /// <summary>Distance in canvas units between the SIGN IN button's bottom edge and the banner's top edge (both measured from the bottom of a ReferenceHeight canvas).</summary>
        public static float SignInGapAboveBanner()
        {
            float signInBottom = ReferenceHeight - SignInMargin - SignInHeight;
            float bannerTop = BannerAnchorY * ReferenceHeight + BannerHeight * 0.5f;
            return signInBottom - bannerTop;
        }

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
