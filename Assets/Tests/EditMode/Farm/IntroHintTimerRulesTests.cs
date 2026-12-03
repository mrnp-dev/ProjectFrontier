using NUnit.Framework;
using ProjectFrontier.Farm;

namespace ProjectFrontier.Farm.Tests
{
    public class IntroHintTimerRulesTests
    {
        [Test]
        public void StartsInLoading_WithTheFullLoadingTime()
        {
            var s = IntroHintTimerState.Create(0);
            Assert.AreEqual(IntroHintPhase.Loading, s.Phase);
            Assert.AreEqual(IntroHintTimerState.DefaultLoadingSeconds, s.RemainingSeconds, 1e-4f);
            Assert.IsTrue(s.IsPanelVisible);
        }

        [Test]
        public void LoadingTimer_DoesNotExpire_WhileTheHudIsInactive()
        {
            // Home / Save Slots / Map Select / Pause keep the HUD inactive for any amount of time.
            var s = IntroHintTimerState.Create(0);
            for (int i = 0; i < 100000; i++)
                s.Tick(0.1f, isActive: false, out _);
            Assert.AreEqual(IntroHintPhase.Loading, s.Phase);
            Assert.AreEqual(IntroHintTimerState.DefaultLoadingSeconds, s.RemainingSeconds, 1e-4f);
        }

        [Test]
        public void LoadingTimer_CountsDown_OnlyWhileActive()
        {
            var s = IntroHintTimerState.Create(0);
            s.Tick(0.1f, true, out _);
            s.Tick(0.1f, false, out _);
            s.Tick(0.1f, true, out _);
            Assert.AreEqual(IntroHintTimerState.DefaultLoadingSeconds - 0.2f, s.RemainingSeconds, 1e-4f);
        }

        [Test]
        public void ALongFrameHitch_CannotSkipTheLoadingCard()
        {
            var s = IntroHintTimerState.Create(0);
            bool changed = s.Tick(30f, true, out _);   // e.g. scene load hitch
            Assert.IsFalse(changed);
            Assert.AreEqual(IntroHintPhase.Loading, s.Phase);
            Assert.AreEqual(IntroHintTimerState.DefaultLoadingSeconds - IntroHintTimerState.MaxFrameDeltaSeconds, s.RemainingSeconds, 1e-4f);
        }

        [Test]
        public void ActiveLoading_AdvancesToTheFirstUnseenHint_AfterTheLoadingTime()
        {
            var s = IntroHintTimerState.Create(0);
            bool changed = false;
            for (int i = 0; i < 40 && !changed; i++) changed = s.Tick(0.1f, true, out _);
            Assert.IsTrue(changed);
            Assert.AreEqual(IntroHintPhase.Hint, s.Phase);
            Assert.AreEqual(HintRules.Move, s.CurrentHint);
            Assert.AreEqual(IntroHintTimerState.DefaultHintSeconds, s.RemainingSeconds, 1e-4f);
        }

        [Test]
        public void SkippingLoading_GoesToTheHint_AndDismissingMarksItSeen()
        {
            var s = IntroHintTimerState.Create(0);
            Assert.IsTrue(s.Advance(out bool m0));
            Assert.IsFalse(m0);
            Assert.AreEqual(IntroHintPhase.Hint, s.Phase);
            Assert.IsTrue(s.Advance(out bool m1));
            Assert.IsTrue(m1);
            Assert.IsTrue(HintRules.IsSeen(s.SeenMask, HintRules.Move));
            Assert.AreEqual(IntroHintPhase.Gap, s.Phase);
            Assert.AreEqual(IntroHintTimerState.DefaultGapSeconds, s.RemainingSeconds, 1e-4f);
        }

        [Test]
        public void HintTimer_ExpiringMarksSeen_AndPausesWhileInactive()
        {
            var s = IntroHintTimerState.Create(0);
            s.Advance(out _);                                   // Loading -> Hint(Move)
            s.Tick(2f, false, out _);                           // inactive: no progress
            Assert.AreEqual(IntroHintPhase.Hint, s.Phase);
            Assert.AreEqual(IntroHintTimerState.DefaultHintSeconds, s.RemainingSeconds, 1e-4f);
            for (int i = 0; i < 60; i++) s.Tick(0.1f, true, out _);
            Assert.AreEqual(IntroHintPhase.Gap, s.Phase);
            Assert.IsTrue(HintRules.IsSeen(s.SeenMask, HintRules.Move));
        }

        [Test]
        public void AllHintsSeen_FinishesAfterLoading_WithoutShowingAnyHint()
        {
            int all = (1 << HintRules.Count) - 1;
            var s = IntroHintTimerState.Create(all);
            Assert.AreEqual(IntroHintPhase.Loading, s.Phase);   // the Loading card still shows once per run
            Assert.IsTrue(s.Advance(out _));
            Assert.AreEqual(IntroHintPhase.Done, s.Phase);
            Assert.IsTrue(s.IsDone);
            Assert.IsFalse(s.IsPanelVisible);
        }

        [Test]
        public void WalkingThroughEveryHint_EndsDone_AndSetsTheFullMask()
        {
            var s = IntroHintTimerState.Create(0);
            int guard = 0;
            while (!s.IsDone && guard++ < 100) s.Advance(out _);
            Assert.IsTrue(s.IsDone);
            Assert.IsTrue(HintRules.AllSeen(s.SeenMask));
        }

        [TestCase(-1f)]
        [TestCase(0f)]
        public void NonPositiveDeltas_AreIgnored(float dt)
        {
            var s = IntroHintTimerState.Create(0);
            Assert.IsFalse(s.Tick(dt, true, out _));
            Assert.AreEqual(IntroHintTimerState.DefaultLoadingSeconds, s.RemainingSeconds, 1e-4f);
        }

        [Test]
        public void ClampDelta_CapsLargeFrames()
        {
            Assert.AreEqual(IntroHintTimerState.MaxFrameDeltaSeconds, IntroHintTimerState.ClampDelta(5f), 1e-6f);
            Assert.AreEqual(0.05f, IntroHintTimerState.ClampDelta(0.05f), 1e-6f);
            Assert.AreEqual(0f, IntroHintTimerState.ClampDelta(-3f));
        }
    }
}
