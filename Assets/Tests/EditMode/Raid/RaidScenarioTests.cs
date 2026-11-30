using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ProjectFrontier.Raid.Tests
{
    public class RaidScheduleTests
    {
        [Test]
        public void Plan_IsDeterministicPerSeed_AndInRange()
        {
            var cfg = new RaidScheduleConfig();
            for (int seed = -50; seed < 500; seed++)
            {
                var a = RaidScheduler.Plan(seed, cfg);
                var b = RaidScheduler.Plan(seed, cfg);
                Assert.AreEqual(a.Day, b.Day);
                Assert.AreEqual(a.Warned, b.Warned);
                Assert.That(a.Day, Is.InRange(cfg.FirstDay, cfg.LastDay));
            }
        }

        [Test]
        public void Plan_CoversEveryDayAndBothWarningKinds()
        {
            var cfg = new RaidScheduleConfig();
            var days = new System.Collections.Generic.HashSet<int>();
            bool warned = false, silent = false;
            for (int seed = 0; seed < 400; seed++)
            {
                var p = RaidScheduler.Plan(seed, cfg);
                days.Add(p.Day);
                if (p.Warned) warned = true; else silent = true;
            }
            Assert.AreEqual(cfg.LastDay - cfg.FirstDay + 1, days.Count);
            Assert.IsTrue(warned && silent);
        }

        [Test]
        public void Warning_ZeroAndHundredPercentAreHonoured()
        {
            for (int seed = 0; seed < 100; seed++)
            {
                Assert.IsFalse(RaidScheduler.Plan(seed, new RaidScheduleConfig { WarningChancePercent = 0 }).Warned);
                Assert.IsTrue(RaidScheduler.Plan(seed, new RaidScheduleConfig { WarningChancePercent = 100 }).Warned);
            }
        }

        [Test]
        public void WarningDay_IsTheEveningBefore()
        {
            var p = new RaidPlan(4, true);
            Assert.AreEqual(3, p.WarningDay);
            Assert.IsTrue(RaidScheduler.IsWarningDay(p, 3));
            Assert.IsTrue(RaidScheduler.IsRaidDay(p, 4));
            Assert.IsFalse(RaidScheduler.IsWarningDay(new RaidPlan(4, false), 3));
        }

        [Test]
        public void RandomMode_RollsPerDay_AndRespectsChance()
        {
            var never = new RaidScheduleConfig { RandomDailyChancePercent = 0 };
            var always = new RaidScheduleConfig { RandomDailyChancePercent = 100 };
            int hits = 0;
            for (int d = 1; d <= 400; d++)
            {
                Assert.IsFalse(RaidScheduler.RandomRaidToday(7, d, never));
                Assert.IsTrue(RaidScheduler.RandomRaidToday(7, d, always));
                if (RaidScheduler.RandomRaidToday(7, d, new RaidScheduleConfig { RandomDailyChancePercent = 15 })) hits++;
            }
            Assert.That(hits, Is.InRange(30, 100));
        }

        [Test]
        public void SingleDayWindow_AlwaysThatDay()
        {
            var cfg = new RaidScheduleConfig { FirstDay = 5, LastDay = 5 };
            for (int s = 0; s < 20; s++) Assert.AreEqual(5, RaidScheduler.Plan(s, cfg).Day);
        }
    }

    public class RaidFlowFieldTests
    {
        [Test]
        public void Distances_OpenGrid_AreOctile()
        {
            var f = new RaidFlowField(10, 10);
            Assert.IsTrue(f.Compute(5, 5));
            Assert.AreEqual(0, f.Distance(5, 5));
            Assert.AreEqual(10, f.Distance(6, 5));
            Assert.AreEqual(14, f.Distance(6, 6));
            Assert.AreEqual(14 * 2 + 10, f.Distance(8, 7));
        }

        [Test]
        public void NextStep_WalksToGoal_AroundAWall()
        {
            var f = new RaidFlowField(12, 8);
            for (int y = 0; y < 7; y++) f.SetBlocked(6, y, true);   // wall with a gap on row 7
            Assert.IsTrue(f.Compute(10, 3));
            int x = 1, y2 = 3, steps = 0;
            while (f.NextStep(x, y2, out int dx, out int dy) && steps++ < 100)
            {
                x += dx; y2 += dy;
                Assert.IsFalse(f.IsBlocked(x, y2));
            }
            Assert.AreEqual(10, x);
            Assert.AreEqual(3, y2);
        }

        [Test]
        public void NoCornerCutting_ThroughDiagonalGap()
        {
            var f = new RaidFlowField(4, 4);
            f.SetBlocked(1, 0, true);
            f.SetBlocked(0, 1, true);
            f.Compute(1, 1);
            Assert.AreEqual(RaidFlowField.Unreachable, f.Distance(0, 0));
            Assert.IsFalse(f.NextStep(0, 0, out _, out _));
        }

        [Test]
        public void BlockedGoal_ReturnsFalse_AndNothingIsReachable()
        {
            var f = new RaidFlowField(4, 4);
            f.SetBlocked(2, 2, true);
            Assert.IsFalse(f.Compute(2, 2));
            Assert.IsFalse(f.Compute(-1, 0));
            Assert.AreEqual(RaidFlowField.Unreachable, f.Distance(0, 0));
        }

        [Test]
        public void RecomputeAfterWallChange_Reroutes()
        {
            var f = new RaidFlowField(7, 3);
            f.Compute(6, 1);
            int open = f.Distance(0, 1);
            for (int y = 0; y < 3; y++) f.SetBlocked(3, y, true);
            f.Compute(6, 1);
            Assert.AreEqual(RaidFlowField.Unreachable, f.Distance(0, 1));
            for (int y = 0; y < 3; y++) f.SetBlocked(3, y, false);
            f.Compute(6, 1);
            Assert.AreEqual(open, f.Distance(0, 1));
        }

        [Test]
        public void ComputeAndNextStep_DoNotAllocate()
        {
            var f = new RaidFlowField(40, 30);
            f.SetBlocked(10, 10, true);
            System.Action run = () =>
            {
                f.Compute(20, 15);
                f.NextStep(1, 1, out _, out _);
            };
            run(); run();
            Assert.That(() => run(), Is.Not.AllocatingGCMemory());
        }
    }

    public class RaidOutcomeTests
    {
        [Test]
        public void Decide_CoversEachOutcome()
        {
            Assert.AreEqual(RaidOutcome.Victory, RaidOutcomeRules.Decide(3, 3, 5, 0, 90));
            Assert.AreEqual(RaidOutcome.HeldWithDamage, RaidOutcomeRules.Decide(3, 3, 5, 3, 90), "most fighters fled");
            Assert.AreEqual(RaidOutcome.HeldWithDamage, RaidOutcomeRules.Decide(3, 3, 5, 0, 40), "town battered");
            Assert.AreEqual(RaidOutcome.Overrun, RaidOutcomeRules.Decide(2, 3, 5, 0, 90));
            Assert.AreEqual(RaidOutcome.Overrun, RaidOutcomeRules.Decide(3, 3, 5, 0, 0));
        }

        [Test]
        public void Overrun_NeverTakesMoreThanTheCapOrAllCoins_AndNeverNegativeGold()
        {
            Assert.AreEqual(-100, RaidOutcomeRules.Aftermath(RaidOutcome.Overrun, 5000, 10).GoldDelta);
            Assert.AreEqual(-15, RaidOutcomeRules.Aftermath(RaidOutcome.Overrun, 100, 10).GoldDelta);
            Assert.AreEqual(0, RaidOutcomeRules.Aftermath(RaidOutcome.Overrun, 0, 10).GoldDelta);
            Assert.AreEqual(0, RaidOutcomeRules.Aftermath(RaidOutcome.Overrun, -50, 10).GoldDelta);
        }

        [Test]
        public void Aftermath_LossStillDamagesBuildings_WinPaysRewards()
        {
            var loss = RaidOutcomeRules.Aftermath(RaidOutcome.Overrun, 200, 0);
            Assert.GreaterOrEqual(loss.DamagedBuildings, 1);
            Assert.LessOrEqual(loss.DamagedBuildings, RaidOutcomeRules.MaxDamagedBuildings);
            Assert.Less(loss.VillagerMoodDelta, 0);
            var win = RaidOutcomeRules.Aftermath(RaidOutcome.Victory, 200, 100);
            Assert.Greater(win.GoldDelta, 0);
            Assert.Greater(win.ReputationDelta, 0);
            Assert.AreEqual(0, win.DamagedBuildings);
            Assert.Greater(RaidOutcomeRules.Aftermath(RaidOutcome.Victory, 0, 100).GoldDelta,
                           RaidOutcomeRules.Aftermath(RaidOutcome.HeldWithDamage, 0, 100).GoldDelta);
        }

        [Test]
        public void Decide_PersonalitiesAndBoosts_ChangeTheOutcome()
        {
            // Tobin alone, no encouragement: ally falls and a heavy hit push him into panic. Encouraged twice, he holds.
            var t = AdventurerRoster.TobinCoward;
            int unaided = RaidMoraleRules.Apply(t, RaidMoraleRules.Apply(t, t.StartingMorale, RaidMoraleEvent.AllyDown), RaidMoraleEvent.HeavyHit);
            int aided = RaidMoraleRules.Apply(t, RaidMoraleRules.Apply(t, RaidMoraleRules.Apply(t, RaidMoraleRules.Apply(t, t.StartingMorale, RaidMoraleEvent.Encouraged), RaidMoraleEvent.Encouraged), RaidMoraleEvent.AllyDown), RaidMoraleEvent.HeavyHit);
            int fledUnaided = RaidMoraleRules.Stance(t, unaided) == RaidStance.Panicking ? 1 : 0;
            int fledAided = RaidMoraleRules.Stance(t, aided) == RaidStance.Panicking ? 1 : 0;
            Assert.AreEqual(RaidOutcome.HeldWithDamage, RaidOutcomeRules.Decide(3, 3, 1, fledUnaided, 90));
            Assert.AreEqual(RaidOutcome.Victory, RaidOutcomeRules.Decide(3, 3, 1, fledAided, 90));
        }

        [Test]
        public void Decide_RejectsZeroWaves()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => RaidOutcomeRules.Decide(0, 0, 0, 0, 100));
        }
    }

    public class RaidStateTests
    {
        [Test]
        public void OnNewDay_WalksIdleWarnedActiveResolved()
        {
            var s = new RaidState { plannedDay = 4, warned = true };
            Assert.AreEqual(RaidPhase.Idle, s.OnNewDay(2));
            Assert.AreEqual(RaidPhase.Warned, s.OnNewDay(3));
            Assert.AreEqual(RaidPhase.Active, s.OnNewDay(4));
            s.Resolve(RaidOutcome.Victory);
            Assert.AreEqual(RaidPhase.Resolved, s.OnNewDay(5));
            Assert.AreEqual(RaidOutcome.Victory, s.Outcome);
        }

        [Test]
        public void UnwarnedRaid_SkipsWarned()
        {
            var s = new RaidState { plannedDay = 3, warned = false };
            Assert.AreEqual(RaidPhase.Idle, s.OnNewDay(2));
            Assert.AreEqual(RaidPhase.Active, s.OnNewDay(3));
        }

        [Test]
        public void SleptThroughRaid_ResolvesCleanly()
        {
            var s = new RaidState { plannedDay = 3 };
            Assert.AreEqual(RaidPhase.Resolved, s.OnNewDay(6));
            Assert.AreEqual(RaidOutcome.None, s.Outcome, "no penalty for a raid the player never saw");
        }

        [Test]
        public void JsonRoundTrip_KeepsInProgressRaid()
        {
            var s = RaidState.Schedule(11, new RaidScheduleConfig());
            s.Begin(new[] { "aldric", "tobin" }, new[] { 80, 40 });
            s.wave = 1; s.townIntegrity = 70;
            var back = UnityEngine.JsonUtility.FromJson<RaidState>(UnityEngine.JsonUtility.ToJson(s));
            back.RestoreAfterLoad();
            Assert.AreEqual(RaidPhase.Active, back.Phase);
            Assert.AreEqual(1, back.wave);
            Assert.AreEqual(70, back.townIntegrity);
            CollectionAssert.AreEqual(new[] { 80, 40 }, back.morale);
            CollectionAssert.AreEqual(new[] { "aldric", "tobin" }, back.fighterIds);
        }

        [Test]
        public void OldSaveWithoutRaid_LoadsAsIdle()
        {
            var back = UnityEngine.JsonUtility.FromJson<RaidState>("{}");
            back.RestoreAfterLoad();
            Assert.AreEqual(RaidPhase.Idle, back.Phase);
            Assert.AreEqual(RaidOutcome.None, back.Outcome);
        }

        [Test]
        public void RestoreAfterLoad_ClampsAndRepairsBadData()
        {
            var s = new RaidState { phase = 99, outcome = -4, wave = 50, wavesTotal = 0, townIntegrity = 400,
                fighterIds = new[] { "a", "b", "c" }, morale = new[] { 500, -9 } };
            s.RestoreAfterLoad();
            Assert.AreEqual(RaidPhase.Idle, s.Phase);
            Assert.AreEqual(0, s.outcome);
            Assert.AreEqual(1, s.wavesTotal);
            Assert.AreEqual(0, s.wave);
            Assert.AreEqual(100, s.townIntegrity);
            CollectionAssert.AreEqual(new[] { 100, 0, 50 }, s.morale);
        }

        [Test]
        public void ActiveWithNoFighters_RestartsCleanly()
        {
            var s = new RaidState { phase = (int)RaidPhase.Active };
            s.RestoreAfterLoad();
            Assert.AreEqual(RaidPhase.Warned, s.Phase);
        }

        [Test]
        public void Begin_RejectsMismatchedArrays()
        {
            Assert.Throws<System.ArgumentException>(() => new RaidState().Begin(new[] { "a" }, new int[0]));
        }
    }
}
