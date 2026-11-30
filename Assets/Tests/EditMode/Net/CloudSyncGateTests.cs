using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Net.Tests
{
    /// <summary>
    /// #48: Farm and Social must read their Cloud Save slot before writing it. Scenario under test: signed out at
    /// startup (read fails), player keeps playing (local saves), then signs in via the startup gate's Retry.
    /// </summary>
    public class CloudSyncGateTests
    {
        // Fakes complete inline; a null context keeps awaits in the gate from posting to the Editor's sync context.
        private SynchronizationContext _savedContext;

        [SetUp]
        public void SetUp()
        {
            _savedContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
        }

        [TearDown]
        public void TearDown() => SynchronizationContext.SetSynchronizationContext(_savedContext);

        private sealed class Snap
        {
            public long savedAt;
            public string tag;
        }

        /// <summary>Fake Cloud Save + clock. Fakes complete synchronously unless a TaskCompletionSource is queued.</summary>
        private sealed class Harness
        {
            public bool SignedIn;
            public bool LiveOps = true;
            public Snap Cloud;
            public bool SaveSucceeds = true;
            public double Now;
            public long LocalSavedAt;
            public string LocalTag = "local";
            public readonly List<Snap> Writes = new List<Snap>();
            public readonly List<string> Log = new List<string>();
            public Snap Adopted;
            public int Reads;
            public long PersistedBaseline;   // what the owner wrote to its local file via baselineChanged
            public int BaselineCallbacks;
            public long PersistedAttempt;     // what the owner wrote to its local file via attemptStarted (#55)
            public bool LoseReply;            // the write lands in the cloud but the device never gets the reply
            public TaskCompletionSource<bool> PendingSave;
            public TaskCompletionSource<(bool, bool, Snap)> PendingLoad;

            public CloudSyncGate<Snap> Build(long startupLocalSavedAt, double interval = 30, long baseline = 0, long lastAttempt = 0)
            {
                LocalSavedAt = startupLocalSavedAt;
                PersistedBaseline = baseline;
                PersistedAttempt = lastAttempt;
                return new CloudSyncGate<Snap>("Test",
                    Load,
                    Save,
                    () => new Snap { savedAt = LocalSavedAt, tag = LocalTag },
                    s => s.savedAt,
                    s => { Adopted = s; LocalSavedAt = s.savedAt; LocalTag = s.tag; Log.Add("adopt"); },
                    () => LiveOps,
                    () => Now,
                    startupLocalSavedAt,
                    interval,
                    startupBaselineAt: baseline,
                    baselineChanged: b => { PersistedBaseline = b; BaselineCallbacks++; },
                    startupLastAttemptAt: lastAttempt,
                    attemptStarted: a => { PersistedAttempt = a; Log.Add("attempt"); });
            }

            private Task<(bool ok, bool found, Snap value)> Load()
            {
                Reads++;
                Log.Add("read");
                if (PendingLoad != null) return PendingLoad.Task.ContinueWith(t => t.Result, TaskContinuationOptions.ExecuteSynchronously);
                if (!SignedIn) return Task.FromResult((false, false, (Snap)null));
                return Task.FromResult((true, Cloud != null, Cloud));
            }

            private Task<bool> Save(Snap s)
            {
                Log.Add("write");
                if (!SignedIn) return Task.FromResult(false);
                if (PendingSave != null)
                {
                    var tcs = PendingSave;
                    return tcs.Task.ContinueWith(t =>
                    {
                        if (t.Result) { Writes.Add(s); Cloud = s; }
                        return t.Result;
                    }, TaskContinuationOptions.ExecuteSynchronously);
                }
                if (LoseReply)
                {
                    Writes.Add(s);
                    Cloud = s;
                    return Task.FromResult(false);   // saved on the server, reply lost on the device
                }
                if (!SaveSucceeds) return Task.FromResult(false);
                Writes.Add(s);
                Cloud = s;
                return Task.FromResult(true);
            }

            /// <summary>Simulates a local save in the manager (SaveNow): stamp + request a cloud write.</summary>
            public void LocalSave(CloudSyncGate<Snap> gate, long at, string tag, bool force)
            {
                LocalSavedAt = at;
                LocalTag = tag;
                gate.RequestWrite(force);
            }
        }

        // ------------------------------------------------------------------ Decide (pure baseline rule, #33)
        // Args: cloudLoadOk, hasCloud, cloudSavedAt, baselineAt, localSavedAt, actedBeforeReconcile

        [Test]
        public void Decide_FailedRead_Retries()
        {
            Assert.AreEqual(CloudReconcileAction.Retry, CloudReconcile.Decide(false, true, 500, 500, 100, true));
        }

        [Test]
        public void Decide_PrReview34Cases()
        {
            // Never synced (baseline 0) with a newer local wall-clock timestamp: the cloud wins.
            Assert.AreEqual(CloudReconcileAction.AdoptCloud, CloudReconcile.Decide(true, true, 500, 0, 900, false));
            // Baseline == cloud and local changed since: push.
            Assert.AreEqual(CloudReconcileAction.PushLocal, CloudReconcile.Decide(true, true, 500, 500, 900, false));
            // Cloud newer than the baseline but older than the local timestamp: the cloud still wins.
            Assert.AreEqual(CloudReconcileAction.AdoptCloud, CloudReconcile.Decide(true, true, 500, 300, 900, false));
        }

        [Test]
        public void Decide_CloudChanged_AdoptedEvenAfterPreReconcileActions()
        {
            Assert.AreEqual(CloudReconcileAction.AdoptCloud, CloudReconcile.Decide(true, true, 900, 500, 600, true));
            Assert.AreEqual(CloudReconcileAction.AdoptCloud, CloudReconcile.Decide(true, true, 900, 0, 0, true), "fresh install, cloud exists");
        }

        [Test]
        public void Decide_CloudChangedByDeviceWithSlowerClock_StillAdopted()
        {
            // Another device wrote after our sync, but its clock is behind ours: cloud < baseline. Equality, not order.
            Assert.AreEqual(CloudReconcileAction.AdoptCloud, CloudReconcile.Decide(true, true, 800, 1000, 1200, false));
        }

        [Test]
        public void Decide_CloudUnchangedSinceBaseline_PushesOnlyLocalChanges()
        {
            Assert.AreEqual(CloudReconcileAction.InSync, CloudReconcile.Decide(true, true, 500, 500, 500, false));
            Assert.AreEqual(CloudReconcileAction.PushLocal, CloudReconcile.Decide(true, true, 500, 500, 500, true));
            Assert.AreEqual(CloudReconcileAction.PushLocal, CloudReconcile.Decide(true, true, 500, 500, 400, false),
                "a local save stamped by a slower clock is still a change");
        }

        [Test]
        public void Decide_PreBaselineSave_IdenticalToCloud_IsInSync()
        {
            // v1 save (baseline 0) whose snapshot is exactly the cloud copy: nothing to adopt or push.
            Assert.AreEqual(CloudReconcileAction.InSync, CloudReconcile.Decide(true, true, 700, 0, 700, false));
            Assert.AreEqual(CloudReconcileAction.PushLocal, CloudReconcile.Decide(true, true, 700, 0, 700, true));
        }

        [Test]
        public void Decide_NoCloud_PushesExistingProgressOnly()
        {
            Assert.AreEqual(CloudReconcileAction.PushLocal, CloudReconcile.Decide(true, false, 0, 0, 500, false));
            Assert.AreEqual(CloudReconcileAction.PushLocal, CloudReconcile.Decide(true, false, 0, 400, 500, false), "cloud slot was cleared");
            Assert.AreEqual(CloudReconcileAction.PushLocal, CloudReconcile.Decide(true, false, 0, 0, 0, true));
            Assert.AreEqual(CloudReconcileAction.InSync, CloudReconcile.Decide(true, false, 0, 0, 0, false));
        }

        [Test]
        public void Decide_OwnUnacknowledgedAttempt_IsOursNotAdopted()
        {
            // Pushed 700 (attempt recorded), reply lost, then local moved on to 800: cloud 700 is ours -> push 800.
            Assert.AreEqual(CloudReconcileAction.PushLocal, CloudReconcile.Decide(true, true, 700, 500, 800, false, 700));
            // Same, nothing new locally: the cloud already holds our state -> in sync, not adopted.
            Assert.AreEqual(CloudReconcileAction.InSync, CloudReconcile.Decide(true, true, 700, 500, 700, false, 700));
        }

        [Test]
        public void Decide_AnotherDeviceWroteAfterOurAttempt_StillAdopted()
        {
            Assert.AreEqual(CloudReconcileAction.AdoptCloud, CloudReconcile.Decide(true, true, 900, 500, 800, false, 700));
        }

        [Test]
        public void Decide_MissingAttemptField_BehavesAsBefore()
        {
            // Old saves (no cloudLastAttemptAt) load as 0: a cloud copy that is not our baseline or snapshot is adopted.
            Assert.AreEqual(CloudReconcileAction.AdoptCloud, CloudReconcile.Decide(true, true, 700, 500, 800, false, 0));
        }

        // ------------------------------------------------------------------ the #48 scenario

        [Test]
        public void SignedOutAtStart_SaveBeforeRead_DoesNotWrite()
        {
            var h = new Harness { SignedIn = false, Cloud = new Snap { savedAt = 900, tag = "cloud" } };
            var gate = h.Build(startupLocalSavedAt: 100);

            gate.ReconcileAsync().GetAwaiter().GetResult();
            Assert.IsFalse(gate.IsReconciled);
            Assert.AreEqual(CloudReconcileAction.Retry, gate.LastAction);

            h.LocalSave(gate, 200, "played", force: true);   // e.g. pause/quit
            h.LocalSave(gate, 210, "played2", force: false);

            CollectionAssert.DoesNotContain(h.Log, "write", "no cloud write may happen before a successful read");
            Assert.IsTrue(gate.HasPendingWrite);
            Assert.IsTrue(gate.ActedBeforeReconcile);
        }

        [Test]
        public void RetrySignIn_ReadsBeforeWriting_AndAdoptsNewerCloud()
        {
            var h = new Harness { SignedIn = false, Cloud = new Snap { savedAt = 900, tag = "cloud" } };
            var gate = h.Build(startupLocalSavedAt: 100);
            gate.ReconcileRetrySeconds = 10;

            gate.ReconcileAsync().GetAwaiter().GetResult();          // signed out at start
            h.LocalSave(gate, 200, "played", force: true);

            h.SignedIn = true;                    // startup gate's Retry succeeds
            h.Now = 5;
            gate.Tick();                          // too early: throttled
            Assert.AreEqual(1, h.Reads);
            h.Now = 11;
            gate.Tick();                          // retry runs (fake completes synchronously)

            Assert.IsTrue(gate.IsReconciled);
            Assert.AreEqual(CloudReconcileAction.AdoptCloud, gate.LastAction);
            Assert.AreEqual("cloud", h.Adopted?.tag);
            CollectionAssert.IsEmpty(h.Writes, "stale local state must not overwrite newer cloud progress");
            Assert.IsFalse(gate.HasPendingWrite);
        }

        [Test]
        public void RetrySignIn_LocalAhead_PushesOnlyAfterRead()
        {
            // Last synced at 50 (baseline); the cloud still holds 50, so local progress since then is pushed.
            var h = new Harness { SignedIn = false, Cloud = new Snap { savedAt = 50, tag = "old-cloud" } };
            var gate = h.Build(startupLocalSavedAt: 100, baseline: 50);
            gate.ReconcileRetrySeconds = 10;

            gate.ReconcileAsync().GetAwaiter().GetResult();
            h.LocalSave(gate, 300, "played", force: false);
            h.SignedIn = true;
            h.Now = 10;
            gate.Tick();

            Assert.IsTrue(gate.IsReconciled);
            Assert.AreEqual(CloudReconcileAction.PushLocal, gate.LastAction);
            CollectionAssert.AreEqual(new[] { "read", "read", "attempt", "write" }, h.Log);   // #55: the attempt stamp is persisted before the cloud call
            Assert.AreEqual(1, h.Writes.Count);
            Assert.AreEqual("played", h.Writes[0].tag);
            Assert.AreEqual(300, h.Writes[0].savedAt);
            Assert.AreEqual(300, gate.BaselineAt, "a successful push becomes the new baseline");
            Assert.AreEqual(300, h.PersistedBaseline);
        }

        [Test]
        public void RetrySignIn_NoCloudYet_PushesSessionProgressAfterRead()
        {
            var h = new Harness { SignedIn = false, Cloud = null };
            var gate = h.Build(startupLocalSavedAt: 0);   // fresh install

            gate.ReconcileAsync().GetAwaiter().GetResult();
            h.LocalSave(gate, 300, "first-harvest", force: false);
            h.SignedIn = true;
            gate.ReconcileAsync().GetAwaiter().GetResult();

            Assert.AreEqual(CloudReconcileAction.PushLocal, gate.LastAction);
            Assert.AreEqual(1, h.Writes.Count);
            Assert.AreEqual("first-harvest", h.Writes[0].tag);
            Assert.AreEqual(0, h.Log.IndexOf("read"), "the read comes first");
        }

        [Test]
        public void WriteRequestDuringInFlightRead_WaitsForRead()
        {
            var h = new Harness { SignedIn = true, Cloud = new Snap { savedAt = 900, tag = "cloud" } };
            var gate = h.Build(startupLocalSavedAt: 100);
            h.PendingLoad = new TaskCompletionSource<(bool, bool, Snap)>();

            Task reconcile = gate.ReconcileAsync();
            Assert.IsTrue(gate.IsReconcileInFlight);
            h.LocalSave(gate, 200, "played", force: true);
            gate.Tick();
            CollectionAssert.DoesNotContain(h.Log, "write");

            h.PendingLoad.SetResult((true, true, h.Cloud));
            Assert.IsTrue(reconcile.IsCompleted);
            reconcile.GetAwaiter().GetResult();

            Assert.AreEqual(CloudReconcileAction.AdoptCloud, gate.LastAction);
            CollectionAssert.IsEmpty(h.Writes);
        }

        [Test]
        public void LiveOpsOff_NoReadNoWrite_UntilEnabled()
        {
            var h = new Harness { SignedIn = true, LiveOps = false, Cloud = null };
            var gate = h.Build(startupLocalSavedAt: 100);

            gate.ReconcileAsync().GetAwaiter().GetResult();
            h.LocalSave(gate, 200, "played", force: true);
            Assert.AreEqual(0, h.Reads);
            CollectionAssert.IsEmpty(h.Writes);

            h.LiveOps = true;
            h.Now = 100;
            gate.Tick();
            Assert.IsTrue(gate.IsReconciled);
            Assert.AreEqual(1, h.Writes.Count);
        }

        [Test]
        public void ReadThatThrows_IsRetryNotWrite()
        {
            int calls = 0;
            var writes = 0;
            var gate = new CloudSyncGate<Snap>("Test",
                () => { calls++; throw new InvalidOperationException("boom"); },
                s => { writes++; return Task.FromResult(true); },
                () => new Snap(), s => s.savedAt, s => { }, () => true, () => 0, 100, 0);

            gate.ReconcileAsync().GetAwaiter().GetResult();
            gate.RequestWrite(true);

            Assert.AreEqual(1, calls);
            Assert.IsFalse(gate.IsReconciled);
            Assert.AreEqual(0, writes);
        }

        // ------------------------------------------------------------------ after reconcile: normal saves still work (#33)

        [Test]
        public void AfterReconcile_ForcedWritesImmediately_UnforcedThrottled()
        {
            var h = new Harness { SignedIn = true, Cloud = new Snap { savedAt = 100, tag = "same" } };
            var gate = h.Build(startupLocalSavedAt: 100, interval: 30);
            gate.ReconcileAsync().GetAwaiter().GetResult();
            Assert.AreEqual(CloudReconcileAction.InSync, gate.LastAction);
            CollectionAssert.IsEmpty(h.Writes);

            h.Now = 1;
            h.LocalSave(gate, 200, "a", force: false);   // first write after reconcile is due (never written yet)
            Assert.AreEqual(1, h.Writes.Count);

            h.Now = 5;
            h.LocalSave(gate, 210, "b", force: false);   // throttled
            Assert.AreEqual(1, h.Writes.Count);

            h.LocalSave(gate, 220, "c", force: true);    // pause/quit
            Assert.AreEqual(2, h.Writes.Count);
            Assert.AreEqual("c", h.Writes[1].tag);
        }

        [Test]
        public void FailedWrite_StaysPending_AndRetriesOnInterval()
        {
            var h = new Harness { SignedIn = true, Cloud = null, SaveSucceeds = false };
            var gate = h.Build(startupLocalSavedAt: 100, interval: 30);
            gate.ReconcileAsync().GetAwaiter().GetResult();   // push attempted, fails
            Assert.IsTrue(gate.HasPendingWrite);
            CollectionAssert.IsEmpty(h.Writes);

            h.SaveSucceeds = true;
            h.Now = 10;
            gate.Tick();
            CollectionAssert.IsEmpty(h.Writes, "retry waits for the interval");
            h.Now = 31;
            gate.Tick();
            Assert.AreEqual(1, h.Writes.Count);
            Assert.IsFalse(gate.HasPendingWrite);
        }

        [Test]
        public void RequestDuringInFlightWrite_RunsOneTrailingWriteOfLatestState()
        {
            var h = new Harness { SignedIn = true, Cloud = new Snap { savedAt = 100 } };
            var gate = h.Build(startupLocalSavedAt: 100, interval: 0);
            gate.ReconcileAsync().GetAwaiter().GetResult();

            h.PendingSave = new TaskCompletionSource<bool>();
            h.LocalSave(gate, 200, "first", force: true);
            Assert.IsTrue(gate.IsWriteInFlight);
            h.LocalSave(gate, 210, "second", force: true);
            h.LocalSave(gate, 220, "third", force: true);

            var first = h.PendingSave;
            h.PendingSave = null;
            first.SetResult(true);   // null sync context: the pump's continuation runs inline here

            Assert.AreEqual(2, h.Writes.Count, "one in-flight write + one trailing write");
            Assert.AreEqual("third", h.Writes[1].tag);
            Assert.IsFalse(gate.HasPendingWrite);
        }

        [Test]
        public void Tick_WhenReconciledAndIdle_DoesNothing()
        {
            var h = new Harness { SignedIn = true, Cloud = null };
            var gate = h.Build(startupLocalSavedAt: 0);
            gate.ReconcileAsync().GetAwaiter().GetResult();
            Assert.AreEqual(CloudReconcileAction.InSync, gate.LastAction);
            int reads = h.Reads;
            h.Now = 1000;
            gate.Tick();
            Assert.AreEqual(reads, h.Reads);
            CollectionAssert.IsEmpty(h.Writes);
        }

        // ------------------------------------------------------------------ cross-device baseline scenarios (#33)

        [Test]
        public void StaleDevice_OfflineLaunchAndQuit_ThenOnlineLaunch_DoesNotOverwriteCloud()
        {
            // Device B synced at 500. Device A has since pushed 900. B launches offline, plays nothing, and quits:
            // the quit save stamps B's old state "now" (2000), which the old wall-clock rule would have pushed.
            var h = new Harness { SignedIn = false, Cloud = new Snap { savedAt = 900, tag = "device-A" } };
            var offline = h.Build(startupLocalSavedAt: 500, baseline: 500);
            offline.ReconcileAsync().GetAwaiter().GetResult();          // offline: read fails
            h.LocalSave(offline, 2000, "device-B-stale", force: true);  // OnApplicationQuit
            CollectionAssert.IsEmpty(h.Writes);

            // Next launch, online. B's local file: savedAt 2000, cloudBaselineAt still 500.
            h.SignedIn = true;
            var online = h.Build(startupLocalSavedAt: 2000, baseline: h.PersistedBaseline);
            online.ReconcileAsync().GetAwaiter().GetResult();

            Assert.AreEqual(CloudReconcileAction.AdoptCloud, online.LastAction);
            Assert.AreEqual("device-A", h.Adopted?.tag);
            CollectionAssert.IsEmpty(h.Writes, "A's progress in the cloud must survive");
            Assert.AreEqual(900, online.BaselineAt);
            Assert.AreEqual(900, h.PersistedBaseline);
        }

        [Test]
        public void FreshDevice_OfflineStarterSave_ThenOnline_AdoptsCloudProgress()
        {
            var h = new Harness { SignedIn = false, Cloud = new Snap { savedAt = 900, tag = "progress" } };
            var offline = h.Build(startupLocalSavedAt: 0);
            offline.ReconcileAsync().GetAwaiter().GetResult();
            h.LocalSave(offline, 5000, "starter", force: true);   // starter save stamped with a newer wall clock

            h.SignedIn = true;
            var online = h.Build(startupLocalSavedAt: 5000, baseline: 0);
            online.ReconcileAsync().GetAwaiter().GetResult();

            Assert.AreEqual(CloudReconcileAction.AdoptCloud, online.LastAction);
            Assert.AreEqual("progress", h.Adopted?.tag);
            CollectionAssert.IsEmpty(h.Writes);
        }

        [Test]
        public void Baseline_TracksAdoptAndPush_AcrossSessions()
        {
            var h = new Harness { SignedIn = true, Cloud = new Snap { savedAt = 900, tag = "A1" } };

            // Session 1 on device B: adopt A's copy, then play and push.
            var s1 = h.Build(startupLocalSavedAt: 0, interval: 0);
            s1.ReconcileAsync().GetAwaiter().GetResult();
            Assert.AreEqual(900, h.PersistedBaseline);
            h.LocalSave(s1, 1100, "B1", force: true);
            Assert.AreEqual("B1", h.Cloud.tag);
            Assert.AreEqual(1100, h.PersistedBaseline);

            // Session 2 on B, nothing changed anywhere: no read-triggered write.
            int writes = h.Writes.Count;
            var s2 = h.Build(startupLocalSavedAt: 1100, baseline: h.PersistedBaseline);
            s2.ReconcileAsync().GetAwaiter().GetResult();
            Assert.AreEqual(CloudReconcileAction.InSync, s2.LastAction);
            Assert.AreEqual(writes, h.Writes.Count);

            // Device A writes again (with a clock that is behind B's): B's next session adopts it.
            h.Cloud = new Snap { savedAt = 1050, tag = "A2" };
            var s3 = h.Build(startupLocalSavedAt: 1100, baseline: h.PersistedBaseline);
            s3.ReconcileAsync().GetAwaiter().GetResult();
            Assert.AreEqual(CloudReconcileAction.AdoptCloud, s3.LastAction);
            Assert.AreEqual("A2", h.Adopted.tag);
            Assert.AreEqual(1050, h.PersistedBaseline);
        }

        [Test]
        public void SnapshotThatThrows_IsLoggedAndStaysPending_NoEscapingException()
        {
            var warnings = new List<string>();
            int writes = 0;
            var gate = new CloudSyncGate<Snap>("Test",
                () => Task.FromResult((true, false, (Snap)null)),
                s => { writes++; return Task.FromResult(true); },
                () => throw new InvalidOperationException("bad state"),
                s => s.savedAt, s => { }, () => true, () => 0, 100, 0, warn: warnings.Add);

            Task reconcile = gate.ReconcileAsync();   // no cloud -> push -> snapshot throws inside the pump
            Assert.IsTrue(reconcile.IsCompleted);
            Assert.DoesNotThrow(() => reconcile.GetAwaiter().GetResult());
            Assert.AreEqual(0, writes);
            Assert.IsTrue(gate.HasPendingWrite, "the write is still owed");
            Assert.IsTrue(warnings.Exists(w => w.Contains("bad state")));
        }

        [Test]
        public void FailedPush_KeepsOldBaseline()
        {
            var h = new Harness { SignedIn = true, Cloud = new Snap { savedAt = 500 }, SaveSucceeds = false };
            var gate = h.Build(startupLocalSavedAt: 700, baseline: 500);
            gate.ReconcileAsync().GetAwaiter().GetResult();   // push of 700 fails

            Assert.AreEqual(CloudReconcileAction.PushLocal, gate.LastAction);
            Assert.IsTrue(gate.HasPendingWrite);
            Assert.AreEqual(500, gate.BaselineAt, "the cloud still holds 500");
            Assert.AreEqual(0, h.BaselineCallbacks, "baseline unchanged, nothing to persist");
        }

        [Test]
        public void UnacknowledgedPush_ThenRelaunch_PushesInsteadOfAdopting()
        {
            // Synced at 500. Push 700 lands in the cloud but the reply is lost (Android kill / timeout on device).
            var h = new Harness { SignedIn = true, Cloud = new Snap { savedAt = 500, tag = "device-B-synced" } };
            var session1 = h.Build(startupLocalSavedAt: 500, baseline: 500, interval: 0);
            session1.ReconcileAsync().GetAwaiter().GetResult();
            h.LoseReply = true;
            h.LocalSave(session1, 700, "played", force: true);
            Assert.AreEqual(700, h.Cloud.savedAt, "the write reached the cloud");
            Assert.AreEqual(700, h.PersistedAttempt, "the attempt stamp was persisted");
            Assert.AreEqual(500, h.PersistedBaseline, "no reply, so the baseline did not move");

            // The local file then holds newer progress 800 (still carrying the attempt 700). App killed; relaunch online.
            h.LocalSavedAt = 800;
            h.LocalTag = "played-more";
            h.LoseReply = false;
            var session2 = h.Build(startupLocalSavedAt: 800, baseline: h.PersistedBaseline, lastAttempt: h.PersistedAttempt);
            session2.ReconcileAsync().GetAwaiter().GetResult();

            Assert.AreEqual(CloudReconcileAction.PushLocal, session2.LastAction);
            Assert.IsNull(h.Adopted, "our own unacknowledged push must not be adopted");
            Assert.AreEqual("played-more", h.Cloud.tag, "the newer local progress is pushed");
            Assert.AreEqual(800, h.PersistedBaseline);
        }

        [Test]
        public void AttemptStamp_IsPersistedBeforeTheCloudCall()
        {
            var h = new Harness { SignedIn = true, Cloud = new Snap { savedAt = 100 } };
            var gate = h.Build(startupLocalSavedAt: 100, interval: 0);
            gate.ReconcileAsync().GetAwaiter().GetResult();
            h.Log.Clear();

            h.LocalSave(gate, 200, "played", force: true);

            CollectionAssert.AreEqual(new[] { "attempt", "write" }, h.Log);
            Assert.AreEqual(200, gate.LastAttemptAt);
        }

        [Test]
        public void StaleDevice_WithAttemptField_StillAdoptsCloudProgress()
        {
            // #54 stale-device case, now carrying an attempt stamp from an older push: another device's 900 still wins.
            var h = new Harness { SignedIn = false, Cloud = new Snap { savedAt = 900, tag = "device-A" } };
            var offline = h.Build(startupLocalSavedAt: 500, baseline: 500, lastAttempt: 500);
            offline.ReconcileAsync().GetAwaiter().GetResult();
            h.LocalSave(offline, 2000, "device-B-stale", force: true);
            CollectionAssert.IsEmpty(h.Writes);

            h.SignedIn = true;
            var online = h.Build(startupLocalSavedAt: 2000, baseline: h.PersistedBaseline, lastAttempt: h.PersistedAttempt);
            online.ReconcileAsync().GetAwaiter().GetResult();

            Assert.AreEqual(CloudReconcileAction.AdoptCloud, online.LastAction);
            Assert.AreEqual("device-A", h.Adopted?.tag);
            CollectionAssert.IsEmpty(h.Writes);
        }

        [Test]
        public void FreshDevice_WithAttemptField_StillAdoptsCloudProgress()
        {
            var h = new Harness { SignedIn = false, Cloud = new Snap { savedAt = 900, tag = "progress" } };
            var offline = h.Build(startupLocalSavedAt: 0);
            offline.ReconcileAsync().GetAwaiter().GetResult();
            h.LocalSave(offline, 5000, "starter", force: true);

            h.SignedIn = true;
            var online = h.Build(startupLocalSavedAt: 5000, baseline: 0, lastAttempt: 0);
            online.ReconcileAsync().GetAwaiter().GetResult();

            Assert.AreEqual(CloudReconcileAction.AdoptCloud, online.LastAction);
            Assert.AreEqual("progress", h.Adopted?.tag);
            CollectionAssert.IsEmpty(h.Writes);
        }

        // ------------------------------------------------------------------ #63: no push under a failed local write

        private (Harness h, CloudSyncGate<Snap> gate) PendingAfterFailedCloudPush()
        {
            var h = new Harness { SignedIn = true, Cloud = new Snap { savedAt = 100, tag = "cloud" } };
            var gate = h.Build(startupLocalSavedAt: 100, baseline: 100);
            gate.ReconcileAsync().GetAwaiter().GetResult();          // in sync
            h.SaveSucceeds = false;
            h.LocalSave(gate, 200, "played", force: true);           // cloud push fails -> stays pending
            Assert.IsTrue(gate.HasPendingWrite);
            Assert.AreEqual(1, gate.WriteAttempts);
            h.SaveSucceeds = true;
            return (h, gate);
        }

        [Test]
        public void FailedLocalWrite_TimerPath_DoesNotPush_UntilALocalWriteSucceeds()
        {
            var (h, gate) = PendingAfterFailedCloudPush();

            gate.LocalWriteFailed = true;                            // the owner's local write failed (#60)
            h.Now = 100;
            gate.Tick();
            h.Now = 500;
            gate.Tick();
            Assert.AreEqual(1, gate.WriteAttempts, "the timer must not push under a failed local write");
            CollectionAssert.IsEmpty(h.Writes);
            Assert.IsTrue(gate.HasPendingWrite, "the write stays owed");

            gate.LocalWriteFailed = false;                           // a later local write succeeded
            h.Now = 1000;
            gate.Tick();
            Assert.AreEqual(2, gate.WriteAttempts);
            Assert.AreEqual(1, h.Writes.Count);
            Assert.IsFalse(gate.HasPendingWrite);
        }

        [Test]
        public void FailedLocalWrite_RequestWrite_DoesNotPush()
        {
            var h = new Harness { SignedIn = true, Cloud = new Snap { savedAt = 100, tag = "cloud" } };
            var gate = h.Build(startupLocalSavedAt: 100, baseline: 100);
            gate.ReconcileAsync().GetAwaiter().GetResult();
            gate.LocalWriteFailed = true;

            gate.RequestWrite(true);

            Assert.AreEqual(0, gate.WriteAttempts);
            Assert.IsTrue(gate.HasPendingWrite);
        }

        [Test]
        public void FailedLocalWrite_ReconcilePush_WaitsForALocalWrite()
        {
            var h = new Harness { SignedIn = false, Cloud = new Snap { savedAt = 50, tag = "old-cloud" } };
            var gate = h.Build(startupLocalSavedAt: 100, baseline: 50);
            gate.ReconcileRetrySeconds = 10;
            gate.ReconcileAsync().GetAwaiter().GetResult();
            h.LocalSave(gate, 300, "played", force: false);
            gate.LocalWriteFailed = true;
            h.SignedIn = true;
            h.Now = 10;
            gate.Tick();                                             // reconcile decides PushLocal, but the push is held

            Assert.IsTrue(gate.IsReconciled);
            Assert.AreEqual(0, gate.WriteAttempts);
            gate.LocalWriteFailed = false;
            h.Now = 50;
            gate.Tick();
            Assert.AreEqual(1, h.Writes.Count);
        }
    }
}
