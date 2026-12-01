namespace ProjectFrontier.Net
{
    /// <summary>Pure two-tap confirm for Sign out (#159): first tap arms for a window, a second tap inside it confirms.</summary>
    public static class SignOutRules
    {
        public const float ConfirmWindowSeconds = 4f;
        public const string IdleLabel = "SIGN OUT";
        public const string ArmedLabel = "TAP AGAIN TO SIGN OUT";

        /// <summary>Returns true when this press confirms. Otherwise arms (armedUntil = now + window).</summary>
        public static bool Press(float now, ref float armedUntil)
        {
            if (armedUntil > 0f && now <= armedUntil) { armedUntil = 0f; return true; }
            armedUntil = now + ConfirmWindowSeconds;
            return false;
        }

        public static bool IsArmed(float now, float armedUntil) => armedUntil > 0f && now <= armedUntil;
    }
}
