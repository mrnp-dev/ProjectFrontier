using NUnit.Framework;
using ProjectFrontier.Social;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ProjectFrontier.Raid.Tests
{
    public class RaidPersistenceTests
    {
        [Test]
        public void OldSave_WithoutRaidField_LoadsAsIdle()
        {
            var data = JsonUtility.FromJson<SocialSaveData>("{\"version\":1,\"day\":4,\"relationships\":[],\"rumors\":[]}");
            var social = new SocialState();
            social.LoadFrom(data);
            Assert.IsNull(social.RaidJson);
            RaidState s = RaidPersistence.Load(social.RaidJson, 7, new RaidScheduleConfig());
            Assert.AreEqual(RaidPhase.Idle, s.Phase);
            Assert.AreEqual(RaidOutcome.None, s.Outcome);
            Assert.AreEqual(0, s.fighterIds.Length);
        }

        [Test]
        public void CorruptOrEmptyJson_LoadsAsIdle()
        {
            Assert.AreEqual(RaidPhase.Idle, RaidPersistence.Load("", 3, null).Phase);
            Assert.AreEqual(RaidPhase.Idle, RaidPersistence.Load("{not json", 3, null).Phase);
        }

        [Test]
        public void RaidState_SurvivesSocialSaveRoundTrip()
        {
            var raid = RaidState.Schedule(11, new RaidScheduleConfig());
            raid.Begin(new[] { "tobin", "greta" }, new[] { 30, 80 });
            raid.wave = 1; raid.townIntegrity = 70; raid.damagedBuildings = 2; raid.aftermathApplied = false;

            var a = new SocialState { RaidJson = RaidPersistence.ToJson(raid) };
            string json = JsonUtility.ToJson(a.ToSaveData(1234));
            var b = new SocialState();
            b.LoadFrom(JsonUtility.FromJson<SocialSaveData>(json));
            RaidState back = RaidPersistence.Load(b.RaidJson, 99, new RaidScheduleConfig());

            Assert.AreEqual(RaidPhase.Active, back.Phase);
            Assert.AreEqual(1, back.wave);
            Assert.AreEqual(70, back.townIntegrity);
            CollectionAssert.AreEqual(new[] { 30, 80 }, back.morale);
            Assert.AreEqual(raid.plannedDay, back.plannedDay);
        }

        [Test]
        public void LoadingAnotherSaveClearsRaidState()
        {
            var a = new SocialState { RaidJson = "{}" };
            a.LoadFrom(null);
            Assert.IsNull(a.RaidJson);
        }

        [Test]
        public void SavedRaid_ClampsHostileValues()
        {
            string json = "{\"seed\":1,\"plannedDay\":3,\"phase\":2,\"wave\":99,\"wavesTotal\":3,\"townIntegrity\":900,\"damagedBuildings\":50,\"fighterIds\":[\"tobin\"],\"morale\":[500]}";
            RaidState s = RaidPersistence.Load(json, 1, null);
            Assert.AreEqual(2, s.wave);
            Assert.AreEqual(100, s.townIntegrity);
            Assert.AreEqual(100, s.morale[0]);
            Assert.AreEqual(RaidOutcomeRules.MaxDamagedBuildings, s.damagedBuildings);
        }
    }

    public class RaidSimulationTests
    {
        private static RaidFlowField OpenField(out int sx, out int sy)
        {
            var f = new RaidFlowField(20, 10);
            Assert.IsTrue(f.Compute(1, 5));
            sx = 18; sy = 5;
            return f;
        }

        private static RaidState Defended(int morale)
        {
            var ids = new string[AdventurerRoster.All.Count];
            var m = new int[ids.Length];
            for (int i = 0; i < ids.Length; i++) { ids[i] = AdventurerRoster.All[i].NpcId; m[i] = morale; }
            var s = new RaidState();
            s.Begin(ids, m);
            return s;
        }

        private static void RunToEnd(RaidSimulation sim)
        {
            for (int i = 0; i < 3000 && !sim.Finished; i++) sim.Tick(0.1f);
        }

        [Test]
        public void DefendedRaid_AlwaysFinishes_WithBoundedState()
        {
            RaidFlowField f = OpenField(out int sx, out int sy);
            RaidState st = Defended(60);
            var sim = new RaidSimulation(st, f, sx, sy);
            RunToEnd(sim);
            Assert.IsTrue(sim.Finished);
            Assert.That(st.townIntegrity, Is.InRange(0, 100));
            Assert.AreNotEqual(RaidOutcome.None, sim.Result);
            Assert.AreEqual(0, sim.AliveCount);
        }

        [Test]
        public void StrongDefenders_DoNotLose()
        {
            RaidFlowField f = OpenField(out int sx, out int sy);
            RaidState st = Defended(60);
            var sim = new RaidSimulation(st, f, sx, sy);
            RunToEnd(sim);
            Assert.AreNotEqual(RaidOutcome.Overrun, sim.Result);
            Assert.AreEqual(st.wavesTotal, sim.WavesCleared);
        }

        // ---- #75: coins (farm save) and raid result (social save) are two writes; a kill between them pays exactly once.

        /// <summary>Models the two files. Returns the coins after a resolve that is killed at the given point and then reloaded and resolved again.</summary>
        private static int ResolveWithKill(int killAt, int startCoins, out bool flagAtEnd)
        {
            int diskCoins = startCoins, diskMarker = 0; bool diskFlag = false;
            RaidState st = RaidState.Schedule(3, new RaidScheduleConfig()); st.plannedDay = 4;
            int key = RaidAftermathLedger.KeyFor(st);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                int coins = diskCoins, marker = diskMarker; bool flag = diskFlag;   // (re)load both files
                if (!flag)
                {
                    RaidAftermath a = RaidOutcomeRules.Aftermath(RaidOutcome.Overrun, coins, 0);
                    if (RaidAftermathLedger.ShouldApply(flag, marker, key))
                    {
                        coins += a.GoldDelta; marker = key;
                        if (attempt == 0 && killAt == 0) continue;                 // killed before any write
                        diskCoins = coins; diskMarker = marker;                    // farm write: coins + marker together
                        if (attempt == 0 && killAt == 1) continue;                 // killed between the two writes
                    }
                    flag = true; diskFlag = flag;                                  // social write
                }
            }
            flagAtEnd = diskFlag;
            return diskCoins;
        }

        [TestCase(-1)]   // no kill
        [TestCase(0)]    // killed before either write: nothing paid, pays on resume
        [TestCase(1)]    // killed after the farm write, before the social write: marker stops a second payment
        public void LostRaidCoinCost_IsAppliedExactlyOnce_WhateverTheKillPoint(int killAt)
        {
            RaidAftermath expected = RaidOutcomeRules.Aftermath(RaidOutcome.Overrun, 200, 0);
            Assert.Less(expected.GoldDelta, 0);
            int coins = ResolveWithKill(killAt, 200, out bool flag);
            Assert.AreEqual(200 + expected.GoldDelta, coins);
            Assert.IsTrue(flag);
        }

        [Test]
        public void Ledger_OldSavesAndRepeatKeys()
        {
            var st = RaidState.Schedule(1, new RaidScheduleConfig());
            st.plannedDay = 0;
            Assert.AreEqual(1, RaidAftermathLedger.KeyFor(st));        // never 0, so "no marker" is distinct
            Assert.IsTrue(RaidAftermathLedger.ShouldApply(false, 0, 4));   // old farm save: marker 0
            Assert.IsFalse(RaidAftermathLedger.ShouldApply(false, 4, 4));  // paid already, flag lost in the kill
            Assert.IsFalse(RaidAftermathLedger.ShouldApply(true, 0, 4));   // flag set: never again
            Assert.IsTrue(RaidAftermathLedger.ShouldApply(false, 4, 7));   // a later raid still pays
        }

        [Test]
        public void Raiders_WalkInVisibly_BeforeDefendersCanHitThem()
        {
            // #81: defenders used to hit raiders anywhere, so each one died at the spawn point and nothing was seen walking.
            RaidFlowField f = OpenField(out int sx, out int sy);   // spawn is 17 steps from the gate
            Assert.Greater(f.Distance(sx, sy), RaidSimulation.EngageRange, "spawn must start outside defender reach");
            var sim = new RaidSimulation(Defended(60), f, sx, sy);
            for (int i = 0; i < 20; i++) sim.Tick(0.1f);           // 2 s
            Assert.Greater(sim.AliveCount, 0, "raiders must still be alive and walking");
            Assert.AreEqual(0, sim.WavesCleared);
            int seen = 0;
            for (int i = 0; i < RaidSimulation.MaxRaiders; i++)
            {
                if (!sim.IsAlive(i)) continue;
                seen++;
                Assert.IsFalse(sim.IsEngaged(i), "out of reach at the start of the walk");
                Assert.LessOrEqual(sim.RaiderX(i), sx);
            }
            Assert.Greater(seen, 0);
        }

        [Test]
        public void Raiders_MoveTowardTheGate_AndGetEngagedInRange()
        {
            RaidFlowField f = OpenField(out int sx, out int sy);
            var sim = new RaidSimulation(Defended(60), f, sx, sy);
            bool engaged = false; int minX = sx; int rounds0 = sim.FightRound;
            for (int i = 0; i < 400 && !sim.Finished; i++)
            {
                sim.Tick(0.1f);
                for (int r = 0; r < RaidSimulation.MaxRaiders; r++)
                {
                    if (!sim.IsAlive(r)) continue;
                    minX = Mathf.Min(minX, sim.RaiderX(r));
                    if (sim.IsEngaged(r)) engaged = true;
                }
            }
            Assert.IsTrue(engaged, "defenders must engage raiders that reach their range");
            Assert.LessOrEqual(minX, 1 + RaidSimulation.EngageRange, "raiders walk into the engage zone");
            Assert.Greater(sim.FightRound, rounds0);
        }

        [Test]
        public void LateDaySave_ResolvesWithoutRaid_AndAnActiveRaidResumes()
        {
            // Owner's save is on day 21: an old save has no raid field, its planned raid day (2-5) is long past.
            RaidState s = RaidPersistence.Load(null, 5, new RaidScheduleConfig());
            Assert.AreEqual(RaidPhase.Resolved, s.OnNewDay(21));
            Assert.AreEqual(RaidOutcome.None, s.Outcome);   // skipped cleanly, no penalty

            var live = RaidState.Schedule(5, new RaidScheduleConfig());
            live.Begin(new[] { "tobin" }, new[] { 50 });
            live.plannedDay = 21;
            RaidState back = RaidPersistence.Load(RaidPersistence.ToJson(live), 9, new RaidScheduleConfig());
            Assert.AreEqual(RaidPhase.Active, back.Phase);
            Assert.AreEqual(21, back.plannedDay);
        }

        [Test]
        public void NoDefenders_IsOverrun_ButOnlySoftLoss()
        {
            RaidFlowField f = OpenField(out int sx, out int sy);
            var st = new RaidState();
            st.Begin(new string[0], new int[0]);
            var sim = new RaidSimulation(st, f, sx, sy);
            RunToEnd(sim);
            Assert.AreEqual(RaidOutcome.Overrun, sim.Result);
            Assert.AreEqual(0, st.townIntegrity);   // an undefended town is fully overrun, never 'held'
            RaidAftermath a = RaidOutcomeRules.Aftermath(sim.Result, 500, st.townIntegrity);
            Assert.That(-a.GoldDelta, Is.InRange(0, RaidOutcomeRules.MaxLossGold));
            Assert.AreEqual(0, RaidOutcomeRules.Aftermath(RaidOutcome.Overrun, 0, 0).GoldDelta);
        }

        [Test]
        public void Resume_RestartsWaveWithSavedMorale()
        {
            RaidFlowField f = OpenField(out int sx, out int sy);
            RaidState st = Defended(42);
            st.wave = 1;
            var sim = new RaidSimulation(st, f, sx, sy);
            Assert.AreEqual(1, sim.WavesCleared);
            Assert.AreEqual(0, sim.AliveCount);
            for (int i = 0; i < sim.FighterCount; i++) Assert.AreEqual(42, sim.MoraleOf(i));
        }

        [Test]
        public void Encourage_RaisesMorale_OfFightersWhoListen()
        {
            RaidFlowField f = OpenField(out int sx, out int sy);
            RaidState st = Defended(50);
            var sim = new RaidSimulation(st, f, sx, sy);
            int affected = sim.PlayerAction(RaidMoraleEvent.Encouraged);
            Assert.Greater(affected, 0);
            bool anyUp = false;
            for (int i = 0; i < sim.FighterCount; i++) if (sim.MoraleOf(i) > 50) anyUp = true;
            Assert.IsTrue(anyUp);
        }

        [Test]
        public void Rally_LetsProudFightersTakeOrders()
        {
            RaidFlowField f = OpenField(out int sx, out int sy);
            RaidState st = new RaidState();
            st.Begin(new[] { AdventurerRoster.Cassian }, new[] { 50 });
            var sim = new RaidSimulation(st, f, sx, sy);
            Assert.AreEqual(0, sim.PlayerAction(RaidMoraleEvent.Encouraged));   // show-off ignores orders
            sim.PlayerAction(RaidMoraleEvent.Flattered);
            Assert.AreEqual(1, sim.PlayerAction(RaidMoraleEvent.Encouraged));
        }

        [Test]
        public void Tick_DoesNotAllocate()
        {
            RaidFlowField f = OpenField(out int sx, out int sy);
            RaidState st = Defended(60);
            var sim = new RaidSimulation(st, f, sx, sy);
            for (int i = 0; i < 40; i++) sim.Tick(0.1f);
            System.Action run = () => { for (int i = 0; i < 20; i++) sim.Tick(0.1f); };
            run(); run();
            Assert.That(() => run(), Is.Not.AllocatingGCMemory());
        }
    }
}
