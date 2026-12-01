using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Net.Tests
{
    public class SignOutRulesTests
    {
        [Test] public void FirstPress_Arms_SecondWithinWindow_Confirms()
        {
            float armed = 0f;
            Assert.IsFalse(SignOutRules.Press(10f, ref armed));
            Assert.IsTrue(SignOutRules.IsArmed(11f, armed));
            Assert.IsTrue(SignOutRules.Press(12f, ref armed));
            Assert.IsFalse(SignOutRules.IsArmed(12f, armed));
        }

        [Test] public void SecondPress_AfterWindow_ReArmsInstead()
        {
            float armed = 0f;
            SignOutRules.Press(10f, ref armed);
            Assert.IsFalse(SignOutRules.Press(10f + SignOutRules.ConfirmWindowSeconds + 1f, ref armed));
            Assert.IsTrue(SignOutRules.IsArmed(10f + SignOutRules.ConfirmWindowSeconds + 2f, armed));
        }

        [Test] public void SignedOutByUser_BlocksStartup_WithOwnMessage()
        {
            Assert.AreEqual(StartupBlockReason.SignedOut, ConnectionMonitor.EvaluateStartup(true, true, false, false, true));
            Assert.AreEqual(StartupBlockReason.None, ConnectionMonitor.EvaluateStartup(true, true, false, false));
            Assert.IsNotEmpty(ConnectionMonitor.DescribeBlock(StartupBlockReason.SignedOut));
        }
    }
}
