using NUnit.Framework;

namespace ProjectFrontier.Raid.Tests
{
    [TestFixture]
    public class RaidFeatureTests
    {
        private static RaidState Planned(RaidPhase phase)
        {
            return new RaidState { seed = 7, plannedDay = 5, warned = true, phase = (int)phase };
        }

        [Test]
        public void FlagOff_PlannedDay_DoesNotStartRaid()
        {
            RaidState s = Planned(RaidPhase.Idle);
            RaidPhase after = RaidFeature.OnDay(false, s, 5);
            Assert.AreEqual(RaidPhase.Idle, after);
            Assert.AreEqual(RaidPhase.Idle, s.Phase);
            Assert.AreEqual(RaidOutcome.None, s.Outcome);
        }

        [Test]
        public void FlagOff_WarnedDay_DoesNotWarn()
        {
            RaidState s = Planned(RaidPhase.Idle);
            RaidPhase after = RaidFeature.OnDay(false, s, 4);
            Assert.AreEqual(RaidPhase.Idle, after);
        }

        [Test]
        public void FlagOff_OldActiveRaid_ResolvesSilentlyWithoutPenalty()
        {
            RaidState s = Planned(RaidPhase.Active);
            s.townIntegrity = 40;
            RaidPhase after = RaidFeature.OnDay(false, s, 5);
            Assert.AreEqual(RaidPhase.Resolved, after);
            Assert.AreEqual(RaidOutcome.None, s.Outcome);
            Assert.IsTrue(s.aftermathApplied, "no aftermath may be applied later for a dropped raid");
            Assert.AreEqual(40, s.townIntegrity, "dropping a raid does not change the town");
        }

        [Test]
        public void FlagOff_OldWarnedRaid_IsDroppedWithoutPenalty()
        {
            RaidState s = Planned(RaidPhase.Warned);
            RaidPhase after = RaidFeature.OnDay(false, s, 4);
            Assert.AreEqual(RaidPhase.Resolved, after);
            Assert.AreEqual(RaidOutcome.None, s.Outcome);
            Assert.IsTrue(s.aftermathApplied);
        }

        [Test]
        public void FlagOff_ResolvedRaid_IsLeftAlone()
        {
            RaidState s = Planned(RaidPhase.Resolved);
            s.Outcome = RaidOutcome.Victory;
            RaidPhase after = RaidFeature.OnDay(false, s, 6);
            Assert.AreEqual(RaidPhase.Resolved, after);
            Assert.AreEqual(RaidOutcome.Victory, s.Outcome);
        }

        [Test]
        public void FlagOn_PlannedDay_StillStartsRaid()
        {
            RaidState s = Planned(RaidPhase.Idle);
            RaidPhase after = RaidFeature.OnDay(true, s, 5);
            Assert.AreEqual(RaidPhase.Active, after);
            Assert.AreEqual(RaidOutcome.None, s.Outcome);
        }

        [Test]
        public void NullState_IsIdle()
        {
            Assert.AreEqual(RaidPhase.Idle, RaidFeature.OnDay(false, null, 5));
            Assert.AreEqual(RaidPhase.Idle, RaidFeature.OnDay(true, null, 5));
        }
    }
}
