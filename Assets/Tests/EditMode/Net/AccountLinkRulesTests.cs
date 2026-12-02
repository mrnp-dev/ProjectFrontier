using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Net.Tests
{
    public class AccountLinkRulesTests
    {
        [TestCase(AuthCodeResult.Ok, LinkCallResult.Success, LinkOutcome.Linked)]
        [TestCase(AuthCodeResult.Ok, LinkCallResult.AccountAlreadyLinked, LinkOutcome.ConflictAlreadyLinked)]
        [TestCase(AuthCodeResult.Ok, LinkCallResult.NetworkError, LinkOutcome.NoNetwork)]
        [TestCase(AuthCodeResult.Ok, LinkCallResult.OtherError, LinkOutcome.Failed)]
        [TestCase(AuthCodeResult.UserCancelled, LinkCallResult.Success, LinkOutcome.Cancelled)]
        [TestCase(AuthCodeResult.PlayGamesUnavailable, LinkCallResult.Success, LinkOutcome.NotAvailable)]
        public void Classify(AuthCodeResult c, LinkCallResult l, LinkOutcome e) => Assert.AreEqual(e, AccountLinkRules.Classify(c, l));

        [Test] public void OnlyLinked_ChangesAccount()
        {
            foreach (LinkOutcome o in System.Enum.GetValues(typeof(LinkOutcome)))
                Assert.AreEqual(o == LinkOutcome.Linked, AccountLinkRules.ChangesAccount(o));
        }

        [Test] public void Conflict_NeverSilentlyReplaces()
        {
            Assert.AreEqual(ConflictAction.KeepGuest, AccountLinkRules.Resolve(ConflictChoice.None, true));
            Assert.AreEqual(ConflictAction.KeepGuest, AccountLinkRules.Resolve(ConflictChoice.KeepGuest, true));
            Assert.AreEqual(ConflictAction.AskConfirm, AccountLinkRules.Resolve(ConflictChoice.LoadLinked, false));
            Assert.AreEqual(ConflictAction.BackupThenSwitch, AccountLinkRules.Resolve(ConflictChoice.LoadLinked, true));
        }

        [Test] public void BackupFailure_FallsBackToKeepGuest()
        {
            Assert.AreEqual(ConflictAction.KeepGuest, AccountLinkRules.AfterBackup(ConflictAction.BackupThenSwitch, false));
            Assert.AreEqual(ConflictAction.BackupThenSwitch, AccountLinkRules.AfterBackup(ConflictAction.BackupThenSwitch, true));
            Assert.AreEqual(ConflictAction.AskConfirm, AccountLinkRules.AfterBackup(ConflictAction.AskConfirm, false));
        }

        [Test] public void MessageAfterSwitch_UsesBackupFailedOnlyOnFallback()
        {
            Assert.AreEqual(AccountLinkRules.BackupFailedMessage, AccountLinkRules.MessageAfterSwitch(ConflictAction.KeepGuest));
            Assert.IsNull(AccountLinkRules.MessageAfterSwitch(ConflictAction.BackupThenSwitch));
        }

        [Test] public void NullLinker_FallsBackToStub()
        {
            var saved = PlayGamesLinker.Current;
            try { PlayGamesLinker.Current = null; Assert.IsNotNull(PlayGamesLinker.Get()); Assert.IsFalse(PlayGamesLinker.Get().IsLinked); }
            finally { PlayGamesLinker.Current = saved; }
        }

        [Test] public void Stub_IsNotLinked_AndNotAvailable()
        {
            var s = new StubPlayGamesLinker();
            Assert.IsFalse(s.IsLinked);
            Assert.AreEqual(LinkOutcome.NotAvailable, s.LinkAsync().Result);
            Assert.IsFalse(s.BackupAndSwitchAsync().Result);
        }

        [Test] public void CloudWrite_OnlyWhenSignedInAndNoPendingConflict()
        {
            Assert.IsTrue(AccountLinkRules.CloudWriteAllowed(true, false, false));
            Assert.IsFalse(AccountLinkRules.CloudWriteAllowed(false, false, false));
            Assert.IsFalse(AccountLinkRules.CloudWriteAllowed(true, true, false));
            Assert.IsFalse(AccountLinkRules.CloudWriteAllowed(true, false, true));
        }

        [Test] public void Labels_AndMessages_AreFilled()
        {
            Assert.AreEqual("Guest", AccountLinkRules.AccountLabel(false));
            Assert.AreNotEqual(AccountLinkRules.ButtonLabel(false), AccountLinkRules.ButtonLabel(true));
            foreach (LinkOutcome o in System.Enum.GetValues(typeof(LinkOutcome))) Assert.IsNotEmpty(AccountLinkRules.Message(o));
        }
    }
}
