using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ProjectFrontier.Dungeon.Tests
{
    public class DungeonGeneratorTests
    {
        private static readonly DungeonGenSettings S = DungeonGenSettings.Default;

        private static IEnumerable<(int floor, int seed)> Cases(int seedsPerFloor)
        {
            for (int floor = 1; floor <= S.FloorCount; floor++)
            for (int i = 0; i < seedsPerFloor; i++)
                yield return (floor, DungeonSeeds.ForFloor(i + 1, floor));
        }

        [Test]
        public void SameSeed_GivesTheSameFloor()
        {
            for (int floor = 1; floor <= 3; floor++)
            {
                var a = DungeonGenerator.Generate(S, floor, 12345);
                var b = DungeonGenerator.Generate(S, floor, 12345);
                for (int y = 0; y < a.Height; y++)
                for (int x = 0; x < a.Width; x++)
                    Assert.AreEqual(a.Get(x, y), b.Get(x, y), $"floor {floor} cell {x},{y}");
                CollectionAssert.AreEqual(a.Rooms, b.Rooms);
                Assert.AreEqual(a.Entry, b.Entry);
                Assert.AreEqual(a.Exit, b.Exit);
                CollectionAssert.AreEqual(a.EnemySpawns, b.EnemySpawns);
                CollectionAssert.AreEqual(a.LootSpawns, b.LootSpawns);
            }
        }

        [Test]
        public void DifferentSeeds_GiveDifferentFloors()
        {
            var seen = new HashSet<string>();
            for (int day = 1; day <= 12; day++)
            {
                var l = DungeonGenerator.Generate(S, 1, DungeonSeeds.ForFloor(day, 1));
                seen.Add(l.Entry + "|" + l.Exit + "|" + l.Rooms.Count + "|" + l.CountFloor());
            }
            Assert.GreaterOrEqual(seen.Count, 10, "12 days should give (almost) 12 different floors");
        }

        [Test]
        public void EveryFloor_IsFullyConnected_AndWalledIn()
        {
            int[] dist = null;
            foreach (var (floor, seed) in Cases(60))
            {
                var l = DungeonGenerator.Generate(S, floor, seed);
                Assert.AreEqual(S.Width, l.Width);
                Assert.AreEqual(S.Height, l.Height);
                Assert.IsTrue(l.IsFloor(l.Entry.x, l.Entry.y), $"entry on floor (f{floor} s{seed})");
                Assert.IsTrue(l.IsFloor(l.Exit.x, l.Exit.y), $"exit on floor (f{floor} s{seed})");

                int reachable = l.Distances(l.Entry, ref dist);
                Assert.AreEqual(l.CountFloor(), reachable, $"flood fill reaches every floor cell (f{floor} s{seed})");
                Assert.GreaterOrEqual(dist[l.Exit.x + l.Exit.y * l.Width], 1);

                for (int x = 0; x < l.Width; x++)
                {
                    Assert.IsFalse(l.IsFloor(x, 0));
                    Assert.IsFalse(l.IsFloor(x, l.Height - 1));
                }
                for (int y = 0; y < l.Height; y++)
                {
                    Assert.IsFalse(l.IsFloor(0, y));
                    Assert.IsFalse(l.IsFloor(l.Width - 1, y));
                }
                Assert.GreaterOrEqual(l.Rooms.Count, 4, $"BSP makes several rooms (f{floor} s{seed})");
                Assert.LessOrEqual(l.Attempts, S.MaxAttempts);
            }
        }

        [Test]
        public void Entry_IsTheWesternmostRoom_AndExit_IsTheFarthestRoom()
        {
            int[] dist = null;
            foreach (var (floor, seed) in Cases(20))
            {
                if (floor == S.FloorCount) continue;
                var l = DungeonGenerator.Generate(S, floor, seed);
                for (int i = 0; i < l.Rooms.Count; i++)
                    Assert.LessOrEqual(l.Rooms[l.EntryRoomIndex].center.x, l.Rooms[i].center.x);

                Assert.AreNotEqual(l.EntryRoomIndex, l.ExitRoomIndex);
                Assert.AreEqual(DungeonFloorLayout.Center(l.Rooms[l.ExitRoomIndex]), l.Exit);
                l.Distances(l.Entry, ref dist);
                int exitDist = dist[l.Exit.x + l.Exit.y * l.Width];
                for (int i = 0; i < l.Rooms.Count; i++)
                {
                    Vector2Int c = DungeonFloorLayout.Center(l.Rooms[i]);
                    Assert.LessOrEqual(dist[c.x + c.y * l.Width], exitDist, "no room centre is farther than the stairs");
                }
                Assert.IsFalse(l.IsBossFloor);
            }
        }

        [Test]
        public void BossFloor_HasAWalledArena_WithOneWayIn_FromTheWest()
        {
            foreach (var (floor, seed) in Cases(60))
            {
                if (floor != S.FloorCount) continue;
                var l = DungeonGenerator.Generate(S, floor, seed);
                Assert.IsTrue(l.IsBossFloor);
                RectInt a = l.BossArena;
                Assert.AreEqual(S.ArenaWidth, a.width);
                Assert.AreEqual(S.ArenaHeight, a.height);
                Assert.IsTrue(a.Contains(l.BossSpawn));
                Assert.IsTrue(a.Contains(l.Exit), "the way out opens inside the arena");
                Assert.AreEqual(-1, l.ExitRoomIndex);

                for (int y = a.yMin; y < a.yMax; y++)
                for (int x = a.xMin; x < a.xMax; x++)
                    Assert.IsTrue(l.IsFloor(x, y), "arena is open floor");

                // Openings in the ring just outside the arena: only on the west side, one corridor wide.
                var openings = new List<Vector2Int>();
                for (int x = a.xMin - 1; x <= a.xMax; x++)
                {
                    if (l.IsFloor(x, a.yMin - 1)) openings.Add(new Vector2Int(x, a.yMin - 1));
                    if (l.IsFloor(x, a.yMax)) openings.Add(new Vector2Int(x, a.yMax));
                }
                for (int y = a.yMin; y < a.yMax; y++)
                {
                    if (l.IsFloor(a.xMin - 1, y)) openings.Add(new Vector2Int(a.xMin - 1, y));
                    if (l.IsFloor(a.xMax, y)) openings.Add(new Vector2Int(a.xMax, y));
                }
                Assert.IsNotEmpty(openings, $"arena reachable (s{seed})");
                Assert.LessOrEqual(openings.Count, S.CorridorWidth, $"single corridor in (s{seed}): {string.Join(",", openings)}");
                foreach (var o in openings) Assert.AreEqual(a.xMin - 1, o.x, $"entrance on the west wall (s{seed})");

                foreach (var e in l.EnemySpawns) Assert.IsFalse(a.Contains(e), "regular enemies stay out of the arena");
            }
        }

        [Test]
        public void Spawns_AreOnFloor_Distinct_AndKeepTheArrivalCalm()
        {
            int[] dist = null;
            foreach (var (floor, seed) in Cases(40))
            {
                var l = DungeonGenerator.Generate(S, floor, seed);
                l.Distances(l.Entry, ref dist);
                int wanted = S.EnemiesOnFirstFloor + floor - 1;
                Assert.LessOrEqual(l.EnemySpawns.Count, wanted);
                Assert.GreaterOrEqual(l.EnemySpawns.Count, 1, $"f{floor} s{seed}");
                Assert.LessOrEqual(l.LootSpawns.Count, S.LootPerFloor);

                var all = new HashSet<Vector2Int>();
                RectInt entryRoom = l.Rooms[l.EntryRoomIndex];
                foreach (var e in l.EnemySpawns)
                {
                    Assert.IsTrue(l.IsFloor(e.x, e.y));
                    Assert.IsTrue(all.Add(e), "distinct");
                    Assert.GreaterOrEqual(dist[e.x + e.y * l.Width], S.SafeRadius, "no enemies near the arrival point");
                    Assert.IsFalse(entryRoom.Contains(e), "none in the entry room");
                    Assert.GreaterOrEqual(Mathf.Abs(e.x - l.Exit.x) + Mathf.Abs(e.y - l.Exit.y), 3, "none on the stairs");
                }
                foreach (var p in l.LootSpawns)
                {
                    Assert.IsTrue(l.IsFloor(p.x, p.y));
                    Assert.IsTrue(all.Add(p), "loot never shares a cell with an enemy or other loot");
                    Assert.AreNotEqual(l.Exit, p);
                }
            }
        }

        [Test]
        public void EdgeWalls_BorderFloor_AndInteriorRockHasNoTile()
        {
            var l = DungeonGenerator.Generate(S, 2, 777);
            int edge = 0;
            for (int y = 0; y < l.Height; y++)
            for (int x = 0; x < l.Width; x++)
            {
                if (!l.IsEdgeWall(x, y)) continue;
                edge++;
                Assert.IsFalse(l.IsFloor(x, y));
                bool touches = false;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    touches |= l.IsFloor(x + dx, y + dy);
                Assert.IsTrue(touches);
            }
            Assert.Less(edge, l.Width * l.Height - l.CountFloor(), "solid rock away from the floor needs no tile or collider");
        }

        [Test]
        public void Generate_RejectsFloorsOutsideTheRun()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => DungeonGenerator.Generate(S, 0, 1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => DungeonGenerator.Generate(S, 4, 1));
        }
    }

    public class DungeonSeedAndRngTests
    {
        [Test]
        public void FloorSeeds_AreStablePerDay_AndDifferAcrossDaysAndFloors()
        {
            Assert.AreEqual(DungeonSeeds.ForFloor(3, 2), DungeonSeeds.ForFloor(3, 2));
            var seeds = new HashSet<int>();
            for (int day = 1; day <= 30; day++)
            for (int floor = 1; floor <= 3; floor++)
                seeds.Add(DungeonSeeds.ForFloor(day, floor));
            Assert.AreEqual(90, seeds.Count);
        }

        [Test]
        public void Rng_IsDeterministic_AndRangeStaysInBounds()
        {
            var a = new DungeonRng(42);
            var b = new DungeonRng(42);
            for (int i = 0; i < 1000; i++)
            {
                int v = a.Range(-3, 7);
                Assert.AreEqual(v, b.Range(-3, 7));
                Assert.GreaterOrEqual(v, -3);
                Assert.Less(v, 7);
            }
            Assert.AreEqual(5, new DungeonRng(1).Range(5, 5), "empty range returns the minimum");
            Assert.AreNotEqual(new DungeonRng(1).NextUInt(), new DungeonRng(2).NextUInt());
        }
    }

    public class DungeonRunTests
    {
        [Test]
        public void Run_GoesFloorByFloor_ClearingEachFloorItLeavesByTheStairs()
        {
            var run = new DungeonRun(3);
            Assert.IsFalse(run.Active);
            Assert.IsTrue(run.Begin(day: 2));
            Assert.IsFalse(run.Begin(2), "already running");
            Assert.AreEqual(1, run.CurrentFloor);
            Assert.AreEqual(2, run.Day);

            Assert.IsTrue(run.Descend());
            Assert.IsTrue(run.Descend());
            Assert.AreEqual(3, run.CurrentFloor);
            Assert.AreEqual(2, run.FloorsCleared);
            Assert.IsTrue(run.OnBossFloor);
            Assert.IsFalse(run.Descend(), "no stairs below the last floor");
            Assert.IsFalse(run.CanTakeBossExit, "the way out opens only after the boss");

            Assert.IsTrue(run.MarkBossDefeated());
            Assert.IsFalse(run.MarkBossDefeated(), "once per run");
            Assert.IsTrue(run.CanTakeBossExit);
            Assert.AreEqual(3, run.FloorsCleared);

            DungeonRunResult r = run.End(DungeonExitReason.BossCleared);
            Assert.AreEqual(3, r.DeepestFloor);
            Assert.AreEqual(3, r.FloorsCleared);
            Assert.IsTrue(r.BossDefeated);
            Assert.IsFalse(run.Active);
            Assert.AreEqual(0, run.CurrentFloor);
        }

        [Test]
        public void BossCanOnlyBeMarkedOnTheLastFloor_AndANewRunStartsFresh()
        {
            var run = new DungeonRun(3);
            Assert.IsFalse(run.MarkBossDefeated(), "not running");
            run.Begin(1);
            Assert.IsFalse(run.MarkBossDefeated(), "floor 1");
            run.Descend();
            DungeonRunResult r = run.End(DungeonExitReason.Voluntary);
            Assert.AreEqual(2, r.DeepestFloor);
            Assert.AreEqual(1, r.FloorsCleared);

            Assert.IsTrue(run.Begin(2));
            Assert.AreEqual(1, run.CurrentFloor);
            Assert.AreEqual(0, run.FloorsCleared);
            Assert.IsFalse(run.BossDefeated);
        }

        [Test]
        public void EveryWayOut_KeepsAllProgress_KnockoutsAndNightfallWakeYouAtHome()
        {
            foreach (DungeonExitReason reason in System.Enum.GetValues(typeof(DungeonExitReason)))
            {
                DungeonAftermath a = DungeonRules.Aftermath(reason);
                Assert.IsTrue(a.KeepsAllProgress, reason.ToString());
                Assert.IsFalse(string.IsNullOrEmpty(a.Banner));
            }
            Assert.AreEqual(DungeonReturnSpot.Homestead, DungeonRules.Aftermath(DungeonExitReason.Downed).ReturnSpot);
            Assert.AreEqual(DungeonReturnSpot.Homestead, DungeonRules.Aftermath(DungeonExitReason.DayEnded).ReturnSpot);
            Assert.AreEqual(DungeonReturnSpot.RuinsGate, DungeonRules.Aftermath(DungeonExitReason.Voluntary).ReturnSpot);
            Assert.AreEqual(DungeonReturnSpot.RuinsGate, DungeonRules.Aftermath(DungeonExitReason.BossCleared).ReturnSpot);
        }
    }

    public class MiniBossEncounterTests
    {
        [Test]
        public void EnteringTheArena_WakesTheBoss_AndOnlyAnEngagedBossCanBeDefeated()
        {
            var enc = new MiniBossEncounter(MiniBossDef.MossbackWarden);
            var log = new List<(MiniBossState, MiniBossState)>();
            enc.StateChanged += (a, b) => log.Add((a, b));

            Assert.IsFalse(enc.ReportDefeated(), "can't beat a sleeping boss");
            enc.Tick(0.1f, playerInArena: false);
            Assert.AreEqual(MiniBossState.Dormant, enc.State);

            enc.Tick(0.1f, playerInArena: true);
            Assert.AreEqual(MiniBossState.Engaged, enc.State);
            Assert.AreEqual(1, enc.TimesEngaged);

            Assert.IsTrue(enc.ReportDefeated());
            Assert.AreEqual(MiniBossState.Defeated, enc.State);
            enc.Tick(10f, playerInArena: false);
            enc.Tick(1f, playerInArena: true);
            enc.ReportPlayerDowned();
            Assert.AreEqual(MiniBossState.Defeated, enc.State, "defeated is final");
            CollectionAssert.AreEqual(new[] { (MiniBossState.Dormant, MiniBossState.Engaged), (MiniBossState.Engaged, MiniBossState.Defeated) }, log);
        }

        [Test]
        public void WalkingOut_ResetsTheBoss_OnlyAfterTheGracePeriod()
        {
            var enc = new MiniBossEncounter(MiniBossDef.MossbackWarden);
            enc.Tick(0.1f, true);
            enc.Tick(MiniBossEncounter.DisengageSeconds - 0.5f, false);
            Assert.AreEqual(MiniBossState.Engaged, enc.State, "a step outside isn't running away");
            enc.Tick(0.1f, true);   // back in: the timer restarts
            enc.Tick(MiniBossEncounter.DisengageSeconds - 0.5f, false);
            Assert.AreEqual(MiniBossState.Engaged, enc.State);
            enc.Tick(0.6f, false);
            Assert.AreEqual(MiniBossState.Dormant, enc.State);

            enc.Tick(0.1f, true);
            Assert.AreEqual(2, enc.TimesEngaged, "free to try again");
        }

        [Test]
        public void KnockedOut_ResetsTheFight()
        {
            var enc = new MiniBossEncounter(MiniBossDef.MossbackWarden);
            enc.Tick(0.1f, true);
            enc.ReportPlayerDowned();
            Assert.AreEqual(MiniBossState.Dormant, enc.State);
            enc.ReportPlayerDowned();
            Assert.AreEqual(MiniBossState.Dormant, enc.State);
        }

        [Test]
        public void Def_HasAnIdentity()
        {
            Assert.AreEqual("mossback_warden", MiniBossDef.MossbackWarden.Id);
            Assert.IsFalse(string.IsNullOrEmpty(MiniBossDef.MossbackWarden.DisplayName));
            Assert.Throws<System.ArgumentNullException>(() => new MiniBossEncounter(null));
        }
    }

    public class DungeonGridCollisionTests
    {
        private static readonly Vector2 He = new Vector2(0.28f, 0.16f);

        /// <summary>
        /// Zero-allocation guard that tolerates stray editor allocations. Unity's constraint counts every managed
        /// allocation on the main thread during the call, including editor/test-runner work that has nothing to do with
        /// <paramref name="run"/> (#66: one-off failure, passed on rerun with no changes). The measured code allocates
        /// deterministically if it allocates at all, so it fails all attempts; only a stray one-off passes on a retry.
        /// </summary>
        private static void AssertNoAlloc(System.Action run)
        {
            const int Attempts = 5;
            run(); run();   // warm up every path, including wall hits
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    Assert.That(() => run(), Is.Not.AllocatingGCMemory());
                    return;
                }
                catch (AssertionException) when (attempt < Attempts)
                {
                    // Stray allocation: measure again.
                }
            }
        }

        /// <summary>10x6 box: walls on the border and one pillar at (5, 2).</summary>
        private static DungeonFloorLayout Box()
        {
            var l = new DungeonFloorLayout(10, 6, 1, 0, false);
            for (int y = 1; y < 5; y++)
            for (int x = 1; x < 9; x++)
                l.Set(x, y, DungeonCell.Floor);
            l.Set(5, 2, DungeonCell.Wall);
            return l;
        }

        [Test]
        public void OpenFloor_MovesFreely()
        {
            Vector2 p = DungeonGridCollision.Move(Box(), new Vector2(2.5f, 3.5f), new Vector2(0.3f, -0.2f), He);
            Assert.AreEqual(2.8f, p.x, 1e-4f);
            Assert.AreEqual(3.3f, p.y, 1e-4f);
        }

        [Test]
        public void StopsFlushAgainstWalls_OnEverySide()
        {
            var l = Box();
            Vector2 right = DungeonGridCollision.Move(l, new Vector2(8.5f, 3.5f), new Vector2(0.4f, 0f), He);
            Assert.LessOrEqual(right.x + He.x, 9f);
            Assert.Greater(right.x + He.x, 8.99f, "flush, not short");

            Vector2 left = DungeonGridCollision.Move(l, new Vector2(1.5f, 3.5f), new Vector2(-0.4f, 0f), He);
            Assert.GreaterOrEqual(left.x - He.x, 1f);
            Assert.Less(left.x - He.x, 1.01f);

            Vector2 up = DungeonGridCollision.Move(l, new Vector2(3.5f, 4.5f), new Vector2(0f, 0.5f), He);
            Assert.LessOrEqual(up.y + He.y, 5f);
            Vector2 down = DungeonGridCollision.Move(l, new Vector2(3.5f, 1.5f), new Vector2(0f, -0.5f), He);
            Assert.GreaterOrEqual(down.y - He.y, 1f);
        }

        [Test]
        public void DiagonalIntoAWall_SlidesAlongIt()
        {
            Vector2 p = DungeonGridCollision.Move(Box(), new Vector2(8.6f, 3f), new Vector2(0.3f, 0.3f), He);
            Assert.LessOrEqual(p.x + He.x, 9f, "x blocked");
            Assert.AreEqual(3.3f, p.y, 1e-4f, "y keeps moving");
        }

        [Test]
        public void BigSteps_DoNotTunnelThroughAOneTilePillar()
        {
            Vector2 p = DungeonGridCollision.Move(Box(), new Vector2(3.5f, 2.5f), new Vector2(4f, 0f), He);
            Assert.LessOrEqual(p.x + He.x, 5f, "stopped at the pillar at x = 5");
        }

        [Test]
        public void RandomWalk_OnGeneratedFloors_NeverEndsInsideAWall()
        {
            var rng = new DungeonRng(99);
            for (int floor = 1; floor <= 3; floor++)
            {
                var l = DungeonGenerator.Generate(DungeonGenSettings.Default, floor, DungeonSeeds.ForFloor(5, floor));
                Vector2 p = new Vector2(l.Entry.x + 0.5f, l.Entry.y + 0.5f);
                Assert.IsFalse(DungeonGridCollision.Overlaps(l, p.x, p.y, He));
                for (int i = 0; i < 3000; i++)
                {
                    var d = new Vector2(rng.Range(-100, 101) / 1000f, rng.Range(-100, 101) / 1000f);
                    p = DungeonGridCollision.Move(l, p, d, He);
                    Assert.IsFalse(DungeonGridCollision.Overlaps(l, p.x, p.y, He), $"floor {floor} step {i} at {p}");
                }
            }
        }

        [Test]
        public void Move_DoesNotAllocate()
        {
            var l = Box();
            Vector2 p = new Vector2(2.5f, 2.5f);
            // Delegate built outside the measured region; it does exactly the measured work (mixed deltas, wall hits).
            System.Action run = () =>
            {
                for (int i = 0; i < 500; i++) p = DungeonGridCollision.Move(l, p, new Vector2((i % 7) * 0.02f - 0.06f, (i % 5) * 0.02f - 0.04f), He);
            };
            AssertNoAlloc(run);
        }

        [Test]
        public void AssertNoAlloc_StillFailsOnARealAllocation()
        {
            object sink = null;
            System.Action allocating = () => { for (int i = 0; i < 50; i++) sink = new int[16]; };
            Assert.Throws<AssertionException>(() => AssertNoAlloc(allocating));
            Assert.IsNotNull(sink);
        }

        [Test]
        public void Overlaps_DoesNotAllocate()
        {
            var l = Box();
            bool any = false;
            System.Action run = () =>
            {
                for (int i = 0; i < 500; i++) any |= DungeonGridCollision.Overlaps(l, 1f + (i % 9) * 0.9f, 1f + (i % 5) * 0.9f, He);
            };
            AssertNoAlloc(run);
            Assert.IsTrue(any);
        }

        [Test]
        public void Move_MultiStep_DoesNotAllocate()
        {
            var l = Box();
            Vector2 p = new Vector2(2.5f, 2.5f);
            System.Action run = () =>
            {
                // |delta| > 0.45 takes the multi-step path and slams into the border walls both ways.
                for (int i = 0; i < 200; i++) p = DungeonGridCollision.Move(l, p, (i & 1) == 0 ? new Vector2(1.3f, 0.9f) : new Vector2(-1.3f, -0.9f), He);
            };
            AssertNoAlloc(run);
        }

        [Test]
        public void CameraBounds_KeepTheViewOnTheMap_OrCentreSmallMaps()
        {
            DungeonCameraBounds.Axis(200f, 56f, 15f, out float min, out float max);
            Assert.AreEqual(215f, min, 1e-4f);
            Assert.AreEqual(241f, max, 1e-4f);
            DungeonCameraBounds.Axis(0f, 20f, 15f, out min, out max);
            Assert.AreEqual(10f, min, 1e-4f);
            Assert.AreEqual(10f, max, 1e-4f);
        }
    }
}
