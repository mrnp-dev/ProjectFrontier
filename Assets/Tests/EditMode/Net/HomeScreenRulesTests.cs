using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Net.Tests
{
    public class HomeScreenRulesTests
    {
        [TestCase(ConnectionState.Online, true), TestCase(ConnectionState.Degraded, true),
         TestCase(ConnectionState.Checking, false), TestCase(ConnectionState.Blocked, false), TestCase(ConnectionState.Reconnecting, false)]
        public void CanPlay_PerState(ConnectionState s, bool expected) => Assert.AreEqual(expected, HomeScreenRules.CanPlay(s));

        [Test] public void CanPlay_AgreesWithTheRealMonitorGate()
        {
            // Home must never be more permissive (or stricter) than the startup gate itself.
            var m = new ConnectionMonitor(() => 0);
            m.BeginStartupCheck();
            Assert.AreEqual(m.CanStartGameplay, HomeScreenRules.CanPlay(m.State));
            m.CompleteStartupCheck(StartupBlockReason.None);
            Assert.IsTrue(m.CanStartGameplay);
            Assert.AreEqual(m.CanStartGameplay, HomeScreenRules.CanPlay(m.State));
            var blocked = new ConnectionMonitor(() => 0);
            blocked.BeginStartupCheck();
            blocked.CompleteStartupCheck(StartupBlockReason.NoInternet);
            Assert.IsFalse(blocked.CanStartGameplay);
            Assert.AreEqual(blocked.CanStartGameplay, HomeScreenRules.CanPlay(blocked.State));
        }

        [Test] public void Status_CoversEveryState()
        {
            Assert.AreEqual(HomeScreenRules.StatusChecking, HomeScreenRules.Status(ConnectionState.Checking, StartupBlockReason.None));
            Assert.AreEqual(HomeScreenRules.StatusOnline, HomeScreenRules.Status(ConnectionState.Online, StartupBlockReason.None));
            Assert.AreEqual(HomeScreenRules.StatusDegraded, HomeScreenRules.Status(ConnectionState.Degraded, StartupBlockReason.None));
            Assert.AreEqual(HomeScreenRules.StatusReconnecting, HomeScreenRules.Status(ConnectionState.Reconnecting, StartupBlockReason.None));
        }

        [Test] public void Status_BlockedShowsTheReason()
        {
            Assert.AreEqual("Signed out", HomeScreenRules.Status(ConnectionState.Blocked, StartupBlockReason.SignedOut));
            Assert.AreEqual(HomeScreenRules.StatusNoInternet, HomeScreenRules.Status(ConnectionState.Blocked, StartupBlockReason.NoInternet));
            Assert.AreEqual(HomeScreenRules.StatusSignInFailed, HomeScreenRules.Status(ConnectionState.Blocked, StartupBlockReason.SignInFailed));
            Assert.AreEqual(HomeScreenRules.StatusAiUnreachable, HomeScreenRules.Status(ConnectionState.Blocked, StartupBlockReason.AiUnreachable));
        }

        [Test] public void Status_IsCachedNotFormatted() =>
            Assert.AreSame(HomeScreenRules.Status(ConnectionState.Online, StartupBlockReason.None), HomeScreenRules.Status(ConnectionState.Online, StartupBlockReason.None));

        [Test] public void PlayLabel_ContinueWhenThereIsProgress()
        {
            Assert.AreEqual("PLAY", HomeScreenRules.PlayLabel(false));
            Assert.AreEqual("CONTINUE", HomeScreenRules.PlayLabel(true));
        }

        [Test] public void Back_FirstPressHints_SecondWithinWindowQuits()
        {
            double last = -1;
            Assert.AreEqual(HomeBackResult.ShowQuitHint, HomeScreenRules.OnBack(ref last, 10.0));
            Assert.AreEqual(HomeBackResult.Quit, HomeScreenRules.OnBack(ref last, 11.5));
        }

        [Test] public void Back_SecondPressAfterWindowHintsAgain()
        {
            double last = -1;
            HomeScreenRules.OnBack(ref last, 10.0);
            Assert.AreEqual(HomeBackResult.ShowQuitHint, HomeScreenRules.OnBack(ref last, 12.5));
            Assert.AreEqual(HomeBackResult.Quit, HomeScreenRules.OnBack(ref last, 13.0));
        }

        [Test] public void Back_QuitResetsTheGuard()
        {
            double last = -1;
            HomeScreenRules.OnBack(ref last, 1.0); HomeScreenRules.OnBack(ref last, 1.5);
            Assert.AreEqual(HomeBackResult.ShowQuitHint, HomeScreenRules.OnBack(ref last, 1.6));
        }
    }
}
