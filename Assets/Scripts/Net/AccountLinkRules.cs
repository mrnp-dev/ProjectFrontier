namespace ProjectFrontier.Net
{
    /// <summary>What the Play Games auth-code request returned (platform side, wired in a later slice).</summary>
    public enum AuthCodeResult { Ok, UserCancelled, PlayGamesUnavailable }

    /// <summary>What Unity Authentication's LinkWithGooglePlayGamesAsync returned.</summary>
    public enum LinkCallResult { Success, AccountAlreadyLinked, NetworkError, OtherError }

    public enum LinkOutcome { Linked, ConflictAlreadyLinked, Cancelled, NotAvailable, NoNetwork, Failed }

    public enum ConflictChoice { None, KeepGuest, LoadLinked }

    public enum ConflictAction
    {
        /// <summary>Nothing changes: guest player, local save and cloud data untouched.</summary>
        KeepGuest,
        /// <summary>Waiting for the player to confirm replacing local data.</summary>
        AskConfirm,
        /// <summary>Back up the local slot, sign in as the linked player, then run the normal CloudReconcile.</summary>
        BackupThenSwitch
    }

    /// <summary>
    /// Pure rules for optionally linking Google Play Games to the existing anonymous player (#188).
    /// Linking keeps the current player ID; a conflict never overwrites local or cloud data without a confirm.
    /// </summary>
    public static class AccountLinkRules
    {
        public static LinkOutcome Classify(AuthCodeResult code, LinkCallResult link)
        {
            if (code == AuthCodeResult.UserCancelled) return LinkOutcome.Cancelled;
            if (code == AuthCodeResult.PlayGamesUnavailable) return LinkOutcome.NotAvailable;
            switch (link)
            {
                case LinkCallResult.Success: return LinkOutcome.Linked;
                case LinkCallResult.AccountAlreadyLinked: return LinkOutcome.ConflictAlreadyLinked;
                case LinkCallResult.NetworkError: return LinkOutcome.NoNetwork;
                default: return LinkOutcome.Failed;
            }
        }

        /// <summary>Only a Linked outcome changes the account; every other outcome leaves the guest untouched.</summary>
        public static bool ChangesAccount(LinkOutcome o) => o == LinkOutcome.Linked;

        /// <summary>Conflict resolution: replacing local data needs LoadLinked AND an explicit confirm.</summary>
        public static ConflictAction Resolve(ConflictChoice choice, bool confirmed)
        {
            if (choice == ConflictChoice.LoadLinked) return confirmed ? ConflictAction.BackupThenSwitch : ConflictAction.AskConfirm;
            return ConflictAction.KeepGuest;
        }

        /// <summary>Cloud sync is a backup: allowed only while signed in, and never blocks or precedes the local write.</summary>
        public static bool CloudWriteAllowed(bool signedIn, bool signedOutByUser, bool conflictPending)
            => signedIn && !signedOutByUser && !conflictPending;

        /// <summary>
        /// Slice-3 safety rule: BackupThenSwitch only proceeds when the local backup succeeded; otherwise nothing changes (KeepGuest).
        /// Local write always precedes any cloud write; the switch never runs without a verified backup.
        /// </summary>
        public static ConflictAction AfterBackup(ConflictAction action, bool backupOk)
            => action == ConflictAction.BackupThenSwitch && !backupOk ? ConflictAction.KeepGuest : action;

        /// <summary>Message after a BackupThenSwitch attempt: null (normal status) when it went ahead, else the backup-failed text.</summary>
        public static string MessageAfterSwitch(ConflictAction finalAction)
            => finalAction == ConflictAction.KeepGuest ? BackupFailedMessage : null;

        public static string AccountLabel(bool linked) => linked ? "Signed in with Play Games" : "Guest";
        public static string ButtonLabel(bool linked) => linked ? "PLAY GAMES LINKED" : "LINK PLAY GAMES";

        public const string ArmedReplaceLabel = "TAP AGAIN: REPLACE THIS PHONE'S SAVE";
        public const string BackupFailedMessage = "Couldn't back up this phone's save, so nothing was changed.";
        public const string SwitchUnavailableMessage = "Loading the Play Games save isn't available yet. Nothing was changed.";

        public static string Message(LinkOutcome o)
        {
            switch (o)
            {
                case LinkOutcome.Linked: return "Play Games linked. Your progress is backed up.";
                case LinkOutcome.ConflictAlreadyLinked: return "This Play Games account already has a saved game.";
                case LinkOutcome.Cancelled: return "Sign-in cancelled. You are still a guest.";
                case LinkOutcome.NotAvailable: return "Google Play Games isn't available on this phone.";
                case LinkOutcome.NoNetwork: return "No connection. Try again online.";
                default: return "Couldn't link right now. You are still a guest.";
            }
        }
    }
}
