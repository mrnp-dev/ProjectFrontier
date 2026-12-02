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
