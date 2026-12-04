namespace ProjectFrontier.Net
{
    /// <summary>
    /// Signed-out play (#191). Sign out keeps the stored login; the player may keep playing offline in one local-only slot
    /// (SaveSlots.LocalSlot). That slot has no Cloud Save key and is never cloud-written, signed-in slots 1..3 are never
    /// touched, nothing is deleted, and AI villagers fall back to built-in lines (no token, no network call).
    /// A later sign-in could adopt the local slot's progress; this slice does not.
    /// </summary>
    public static class LocalPlayRules
    {
        public const string StatusOffline = "Playing offline";
        public const string SignInLabel = "SIGN IN";
        public const string SignInFailedMessage = "Couldn't sign in. Still playing offline.";

        /// <summary>The slot the next run uses: the local-only slot while signed out, else the remembered signed-in slot.</summary>
        public static int SlotFor(bool signedOutByUser, int rememberedSignedSlot)
            => signedOutByUser ? SaveSlots.LocalSlot : SaveSlots.Clamp(SaveSlots.IsLocalOnly(rememberedSignedSlot) ? 1 : rememberedSignedSlot);

        /// <summary>Slot to remember at sign-out: the active slot unless it is already the local one.</summary>
        public static int RememberSignedSlot(int activeSlot, int previouslyRemembered)
            => SaveSlots.IsLocalOnly(activeSlot) ? previouslyRemembered : SaveSlots.Clamp(activeSlot);

        /// <summary>Cloud Save is written only for signed-in slots, with the account rules satisfied and live ops on.</summary>
        public static bool CloudWritesAllowed(int slot, bool signedIn, bool signedOutByUser, bool conflictPending)
            => !SaveSlots.IsLocalOnly(slot) && AccountLinkRules.CloudWriteAllowed(signedIn, signedOutByUser, conflictPending);

        /// <summary>Pause ACCOUNT tab while signed out: the status line names the offline state and points at Home's SIGN IN.</summary>
        public const string AccountOfflineLabel = "Playing offline. Use SIGN IN on the title screen.";

        /// <summary>Pause ACCOUNT status line: the offline text while signed out, else the Guest / Play Games label.</summary>
        public static string AccountStatus(bool linked, bool signedOutByUser)
            => signedOutByUser ? AccountOfflineLabel : AccountLinkRules.AccountLabel(linked);

        /// <summary>LINK PLAY GAMES needs a live session, so it is off while signed out (and once linked, or while busy).</summary>
        public static bool LinkEnabled(bool linked, bool busy, bool signedOutByUser) => !linked && !busy && !signedOutByUser;

        /// <summary>Pause SIGN OUT is only offered while signed in; signing out twice would re-run the title reload for nothing.</summary>
        public static bool ShowSignOut(bool signedOutByUser) => !signedOutByUser;

        /// <summary>AI villagers need the network and a session token; signed out means built-in lines only.</summary>
        public static bool NetworkAllowed(bool monitorAllows, bool signedOutByUser) => monitorAllows && !signedOutByUser;
    }
}
