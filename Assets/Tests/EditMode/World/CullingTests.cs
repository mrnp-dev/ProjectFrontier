using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ProjectFrontier.World.Tests
{
    public class VisibilityTrackerTests
    {
        private sealed class Sink : IVisibilitySink
        {
            public readonly List<(int handle, bool visible)> Events = new List<(int, bool)>();
            public bool Record = true;
            public void OnVisibilityChanged(int handle, bool visible)
            {
                if (Record) Events.Add((handle, visible));
            }
        }

        // 480x270 @ 16 PPU: orthographic size 8.4375, aspect 16:9 -> 30 x 16.875 world units around the camera.
        private static ViewRect ViewAt(float cx, float cy) => ViewRect.FromOrthographic(cx, cy, 8.4375f, 16f / 9f);

        [Test]
        public void FromOrthographic_MatchesTheCameraArea()
        {
            ViewRect v = ViewAt(2f, -1f);
            Assert.AreEqual(2f - 15f, v.MinX, 1e-4f);
            Assert.AreEqual(2f + 15f, v.MaxX, 1e-4f);
            Assert.AreEqual(-1f - 8.4375f, v.MinY, 1e-4f);
            Assert.AreEqual(-1f + 8.4375f, v.MaxY, 1e-4f);
        }

        [Test]
        public void NewEntries_StartVisible_FirstEvaluateReportsOnlyThoseOffScreen()
        {
            var t = new VisibilityTracker(4, 1.5f, 2.5f);
            var sink = new Sink();
            int near = t.Register(0f, 0f, 1f);
            int far = t.Register(40f, 0f, 1f);
            Assert.IsTrue(t.IsVisible(near));
            Assert.IsTrue(t.IsVisible(far), "full update until the first evaluation");

            int changes = t.Evaluate(ViewAt(0f, 0f), sink);

            Assert.AreEqual(1, changes);
            CollectionAssert.AreEqual(new[] { (far, false) }, sink.Events);
            Assert.IsTrue(t.IsVisible(near));
            Assert.IsFalse(t.IsVisible(far));
            Assert.AreEqual(2, t.Count);
            Assert.AreEqual(1, t.VisibleCount);
        }

        [Test]
        public void Enter_HappensWithinTheEnterMargin_CountingTheRadius()
        {
            var t = new VisibilityTracker(4, enterMargin: 1.5f, exitMargin: 2.5f);
            var sink = new Sink();
            ViewRect view = ViewAt(0f, 0f);   // right edge at x = 15
            int h = t.Register(30f, 0f, 0.5f);
            t.Evaluate(view, sink);
            Assert.IsFalse(t.IsVisible(h));

            t.SetPosition(h, 15f + 1.5f + 0.5f + 0.05f, 0f);   // just beyond edge + margin + radius
            t.Evaluate(view, sink);
            Assert.IsFalse(t.IsVisible(h));

            t.SetPosition(h, 15f + 1.5f + 0.5f - 0.05f, 0f);   // circle touches the grown view: enters before reaching the screen edge
            sink.Events.Clear();
            t.Evaluate(view, sink);
            Assert.IsTrue(t.IsVisible(h));
            CollectionAssert.AreEqual(new[] { (h, true) }, sink.Events);
        }

        [Test]
        public void Hysteresis_StaysVisibleUntilBeyondTheExitMargin_AndHiddenUntilInsideTheEnterMargin()
        {
            var t = new VisibilityTracker(4, enterMargin: 1.5f, exitMargin: 2.5f);
            var sink = new Sink();
            ViewRect view = ViewAt(0f, 0f);   // top edge at y = 8.4375
            int h = t.Register(0f, 0f, 0f);
            t.Evaluate(view, sink);
            Assert.IsTrue(t.IsVisible(h));

            float between = 8.4375f + 2.0f;   // between the enter (1.5) and exit (2.5) margins
            t.SetPosition(h, 0f, between);
            t.Evaluate(view, sink);
            Assert.IsTrue(t.IsVisible(h), "visible things don't drop out inside the exit margin");

            t.SetPosition(h, 0f, 8.4375f + 2.6f);
            t.Evaluate(view, sink);
            Assert.IsFalse(t.IsVisible(h));

            t.SetPosition(h, 0f, between);
            t.Evaluate(view, sink);
            Assert.IsFalse(t.IsVisible(h), "hidden things don't come back until inside the enter margin");

            t.SetPosition(h, 0f, 8.4375f + 1.4f);
            t.Evaluate(view, sink);
            Assert.IsTrue(t.IsVisible(h));
            CollectionAssert.AreEqual(new[] { (h, false), (h, true) }, sink.Events);
        }

        [Test]
        public void CameraMovement_AloneTriggersEnterAndExit()
        {
            var t = new VisibilityTracker(4, 1.5f, 2.5f);
            var sink = new Sink();
            int h = t.Register(25f, 0f, 1f);
            t.Evaluate(ViewAt(0f, 0f), sink);
            Assert.IsFalse(t.IsVisible(h));
            t.Evaluate(ViewAt(10f, 0f), sink);   // view now reaches x = 25
            Assert.IsTrue(t.IsVisible(h));
            t.Evaluate(ViewAt(-10f, 0f), sink);
            Assert.IsFalse(t.IsVisible(h));
            Assert.AreEqual(3, sink.Events.Count);
        }

        [Test]
        public void Disabled_ReportsEverythingVisible_AndReEnablingCullsAgain()
        {
            var t = new VisibilityTracker(4, 1.5f, 2.5f);
            var sink = new Sink();
            int far = t.Register(100f, 100f, 1f);
            t.Evaluate(ViewAt(0f, 0f), sink);
            Assert.IsFalse(t.IsVisible(far));

            t.Enabled = false;
            t.Evaluate(ViewAt(0f, 0f), sink);
            Assert.IsTrue(t.IsVisible(far), "culling off = full update everywhere");
            Assert.AreEqual(t.Count, t.VisibleCount);

            t.Enabled = true;
            t.Evaluate(ViewAt(0f, 0f), sink);
            Assert.IsFalse(t.IsVisible(far));
            CollectionAssert.AreEqual(new[] { (far, false), (far, true), (far, false) }, sink.Events);
        }

        [Test]
        public void Unregister_StopsEvents_HandlesAreReused_AndCountsStayRight()
        {
            var t = new VisibilityTracker(2, 1.5f, 2.5f);
            var sink = new Sink();
            int a = t.Register(0f, 0f, 1f);
            int b = t.Register(50f, 0f, 1f);
            int c = t.Register(60f, 0f, 1f);
            t.Evaluate(ViewAt(0f, 0f), sink);
            Assert.AreEqual(1, t.VisibleCount);

            t.Unregister(b);
            t.Unregister(b);   // double unregister is harmless
            Assert.IsFalse(t.IsValid(b));
            Assert.AreEqual(2, t.Count);

            int d = t.Register(0f, 1f, 1f);
            Assert.AreEqual(b, d, "freed handles are reused");
            Assert.AreEqual(3, t.Count);
            Assert.AreEqual(2, t.VisibleCount);   // a + the new (starts visible) entry

            sink.Events.Clear();
            t.SetPosition(b, 500f, 0f);   // d now owns the slot
            t.Evaluate(ViewAt(0f, 0f), sink);
            CollectionAssert.AreEqual(new[] { (d, false) }, sink.Events);
            Assert.IsTrue(t.IsVisible(a));
            Assert.IsFalse(t.IsVisible(c));
        }

        [Test]
        public void Evaluate_AndPositionUpdates_DoNotAllocate()
        {
            var t = new VisibilityTracker(64, 1.5f, 2.5f);
            var sink = new Sink { Record = false };
            var handles = new int[48];
            for (int i = 0; i < handles.Length; i++) handles[i] = t.Register(i * 1.7f - 40f, (i % 7) * 2f - 6f, 0.8f);
            ViewRect a = ViewAt(0f, 0f), b = ViewAt(20f, 3f);
            t.Evaluate(a, sink);   // warm up
            t.Evaluate(b, sink);

            Assert.That(() =>
            {
                for (int frame = 0; frame < 60; frame++)
                {
                    for (int i = 0; i < handles.Length; i++) t.SetPosition(handles[i], i * 1.7f - 40f + frame * 0.1f, 0f);
                    t.Evaluate((frame & 1) == 0 ? a : b, sink);
                    t.IsVisible(handles[frame % handles.Length]);
                }
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Register_GrowsPastTheInitialCapacity()
        {
            var t = new VisibilityTracker(4, 1.5f, 2.5f);
            var sink = new Sink();
            var handles = new List<int>();
            for (int i = 0; i < 20; i++) handles.Add(t.Register(i * 3f, 0f, 0.25f));   // x = 0..57
            Assert.GreaterOrEqual(t.Capacity, 20);
            t.Evaluate(ViewAt(0f, 0f), sink);   // new entries start visible, so the first pass uses the exit margin: visible up to x = 15 + 2.5 + 0.25
            for (int i = 0; i < 20; i++) Assert.AreEqual(i * 3f <= 17.75f, t.IsVisible(handles[i]), "entry " + i);
        }

        [Test]
        public void Constructor_RejectsAnExitMarginSmallerThanTheEnterMargin()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new VisibilityTracker(4, 2f, 1f));
        }
    }

    public class PathStepperTests
    {
        private static List<Vector2> LPath() => new List<Vector2> { new Vector2(3f, 0f), new Vector2(3f, 4f), new Vector2(6f, 4f) };   // length 10

        [Test]
        public void OneLongStep_CarriesPastWaypoints_AndArrivesExactlyOnTheTarget()
        {
            var path = LPath();
            int index = 0;
            Vector2 pos = Vector2.zero;
            Assert.IsFalse(PathStepper.Advance(path, ref index, ref pos, 5f, 0f, 0f));
            Assert.AreEqual(1, index);
            Assert.AreEqual(3f, pos.x, 1e-4f);
            Assert.AreEqual(2f, pos.y, 1e-4f, "3 along the first leg + 2 carried into the second");

            Assert.IsTrue(PathStepper.Advance(path, ref index, ref pos, 5f, 0f, 0f));
            Assert.AreEqual(path.Count, index);
            Assert.AreEqual(new Vector2(6f, 4f), pos);
        }

        [Test]
        public void ManySmallSteps_EqualOneBigStep()
        {
            var path = LPath();
            int i1 = 0, i2 = 0;
            Vector2 p1 = Vector2.zero, p2 = Vector2.zero;
            for (int k = 0; k < 85; k++) PathStepper.Advance(path, ref i1, ref p1, 0.1f, 0f, 0f);   // 8.5 in small steps
            PathStepper.Advance(path, ref i2, ref p2, 8.5f, 0f, 0f);
            Assert.AreEqual(2, i2);
            Assert.AreEqual(i2, i1);
            Assert.AreEqual(p2.x, p1.x, 1e-3f);
            Assert.AreEqual(p2.y, p1.y, 1e-3f);
            Assert.AreEqual(4.5f, p2.x, 1e-4f);   // 3 + 4 + 1.5 along the third leg
            Assert.AreEqual(4f, p2.y, 1e-4f);
        }

        [Test]
        public void NeverMovesFurtherThanTheDistanceGiven()
        {
            var path = new List<Vector2> { new Vector2(10f, 0f) };
            int index = 0;
            Vector2 pos = Vector2.zero;
            Assert.IsFalse(PathStepper.Advance(path, ref index, ref pos, 2.5f, 0.14f, 0.1f));
            Assert.AreEqual(2.5f, pos.x, 1e-4f);
            Assert.IsFalse(PathStepper.Advance(path, ref index, ref pos, 0f, 0.14f, 0.1f));
            Assert.AreEqual(2.5f, pos.x, 1e-4f);
        }

        [Test]
        public void ArrivalTolerance_SnapsOntoTheFinalWaypoint()
        {
            var path = new List<Vector2> { new Vector2(1f, 0f) };
            int index = 0;
            Vector2 pos = new Vector2(0.95f, 0f);
            Assert.IsTrue(PathStepper.Advance(path, ref index, ref pos, 0f, 0.14f, 0.1f));
            Assert.AreEqual(new Vector2(1f, 0f), pos);
        }

        [Test]
        public void OffscreenTicks_ArriveNoLaterThanThePerFrameWalk()
        {
            // The on-screen walker moves min(speed*dt, distToWaypoint) per frame and loses the remainder at each
            // waypoint; the off-screen LOD ticks every 0.2 s and carries it. Same path, same speed (#39: schedules unchanged).
            const float speed = 2.15f, wpTol = 0.14f, arriveTol = 0.10f;
            float onScreen = TimeToArrive(LPath(), speed, 1f / 60f, wpTol, arriveTol, carry: false);
            float offScreen = TimeToArrive(LPath(), speed, 0.2f, wpTol, arriveTol, carry: true);
            Assert.LessOrEqual(offScreen, onScreen + 0.2f + 1e-4f, "at most one tick later");
            Assert.GreaterOrEqual(offScreen, 10f / speed - 0.2f - 0.5f, "and not faster than walking speed allows (minus tolerances)");
        }

        private static float TimeToArrive(List<Vector2> path, float speed, float dt, float wpTol, float arriveTol, bool carry)
        {
            int index = 0;
            Vector2 pos = Vector2.zero;
            float t = 0f;
            for (int frame = 0; frame < 100000; frame++)
            {
                t += dt;
                if (carry)
                {
                    if (PathStepper.Advance(path, ref index, ref pos, speed * dt, wpTol, arriveTol)) return t;
                    continue;
                }
                // Mirror of NpcScheduleAgent's on-screen step (without separation steering).
                bool isFinal = index == path.Count - 1;
                Vector2 to = path[index] - pos;
                float dist = to.magnitude;
                if (dist <= (isFinal ? arriveTol : wpTol))
                {
                    if (isFinal) return t;
                    index++;
                    to = path[index] - pos;
                    dist = to.magnitude;
                }
                if (dist <= 0.0001f) continue;
                pos += to / dist * Mathf.Min(speed * dt, dist);
            }
            return float.MaxValue;
        }
    }
}
