using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using ProjectFrontier.Llm;
using ProjectFrontier.Net;
using ProjectFrontier.Social;
using ProjectFrontier.World;
using UnityEngine;

namespace ProjectFrontier
{
    /// <summary>
    /// Scene owner of the <see cref="SocialState"/> (relationships, day count, rumors).
    /// Loads the local JSON cache synchronously in Awake so state is ready before the first conversation,
    /// then reconciles with Cloud Save (newest snapshot wins). Saves locally whenever a conversation closes
    /// and on pause/quit; cloud writes are throttled and respect the LiveOps kill switch.
    /// </summary>
    public class FrontierSocialManager : MonoBehaviour
    {
        public static FrontierSocialManager Instance { get; private set; }

        private int _slot = 1;   // slot this manager loaded with (#148); never changes after Awake
        public const string CloudKey = "social";
        public const string LocalFileName = "frontier_social.json";

        [Tooltip("Minimum seconds between Cloud Save writes outside of pause/quit.")]
        public float cloudSaveIntervalSeconds = 30f;

        [Header("First Meeting (Scripted)")]
        public int firstMeetTrust = 2;
        public int firstMeetAffection = 1;

        public SocialState State { get; } = new SocialState();

        /// <summary>Hidden 5x5 NPC-to-NPC trust weights used by the Gossip &amp; Bias Engine (#16).</summary>
        public GossipTrustMatrix GossipTrust { get; } = GossipTrustMatrix.CreateDefault();

        /// <summary>Raised after each evening exchange with every transfer that happened (may be empty).</summary>
        public event Action<IReadOnlyList<GossipTransfer>> GossipExchanged;

        [Header("Gossip")]
        [Tooltip("Show a banner when evening gossip changes how someone sees the player.")]
        public bool announceGossip = true;

        private readonly List<GossipTransfer> _transfers = new List<GossipTransfer>(16);
        private readonly Dictionary<VillageSpot, List<string>> _spotGroups = new Dictionary<VillageSpot, List<string>>();
        private readonly List<IReadOnlyList<string>> _groupList = new List<IReadOnlyList<string>>(5);
        private FrontierDayCycleManager _dayCycle;
        public string LastSaveStatus => _cloud != null ? _cloud.LastStatus : "Local cache";

        private string _localPath;
        private bool _dirty;
        private long _localSavedAt;
        private long _cloudBaselineAt;
        private long _cloudLastAttemptAt;
        private CloudSyncGate<SocialSaveData> _cloud;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _slot = SaveSlots.Active;
            _localPath = Path.Combine(Application.persistentDataPath, SaveSlots.LocalFile(LocalFileName, _slot));
            SocialSaveData local = ReadLocal();
            State.LoadFrom(local);
            _localSavedAt = local?.savedAtUnixMs ?? 0;
            _cloudBaselineAt = Math.Max(0L, local?.cloudBaselineAt ?? 0);   // pre-#33 saves: 0 = never synced
            _cloudLastAttemptAt = Math.Max(0L, local?.cloudLastAttemptAt ?? 0);   // pre-#55 saves: 0 = no attempt recorded
            _cloud = CreateCloudGate(_localSavedAt, _cloudBaselineAt, _cloudLastAttemptAt);
            State.RelationshipChanged += HandleRelationshipChanged;
        }

        private async void Start()
        {
            if (FrontierGameLoop.Instance != null) FrontierGameLoop.Instance.DialogueClosed += HandleDialogueClosed;
            _dayCycle = FrontierDayCycleManager.Instance;
            if (_dayCycle != null) _dayCycle.PhaseChanged += HandlePhaseChanged;
            await _cloud.ReconcileAsync();   // retried from Update until a read succeeds (#48)
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            State.RelationshipChanged -= HandleRelationshipChanged;
            if (FrontierGameLoop.Instance != null) FrontierGameLoop.Instance.DialogueClosed -= HandleDialogueClosed;
            if (_dayCycle != null) _dayCycle.PhaseChanged -= HandlePhaseChanged;
        }

        private void OnApplicationPause(bool paused)
        {
            // Android may kill a backgrounded app without OnApplicationQuit: persist now.
            if (paused) SaveNow(forceCloud: true);
        }

        private void OnApplicationQuit() => SaveNow(forceCloud: true);

        // ------------------------------------------------------------------ gameplay API

        public Relationship Get(string npcId) => State.Get(npcId);

        public RelationshipChange ApplyDelta(string npcId, AxisDeltas deltas, DeltaSource source) =>
            State.ApplyDelta(npcId, deltas, source);

        /// <summary>Called once per villager when their scripted greeting finishes for the first time ever.</summary>
        public void RecordFirstMeeting(string npcId)
        {
            if (State.HasMet(npcId)) return;
            State.MarkMet(npcId);
            State.ApplyDelta(npcId, new AxisDeltas(firstMeetTrust, firstMeetAffection, 0), DeltaSource.Scripted);
            SaveNow(forceCloud: false);
        }

        public void AdvanceDay()
        {
            // The evening exchange is part of the day: if it was skipped (sleep/debug jump), run it before rolling over.
            if (State.LastGossipDay < State.Day) RunEveningGossip();
            State.AdvanceDay();
            _dirty = true;
            SaveNow(forceCloud: true);
        }

        // ------------------------------------------------------------------ gossip (#16)

        /// <summary>Turns a notable chat outcome into a first-hand rumor held by that villager.</summary>
        public Rumor RecordChatOutcome(string npcId, AxisDeltas applied)
        {
            Rumor rumor = GossipEngine.RecordChatOutcome(State, npcId, applied);
            if (rumor != null)
            {
                _dirty = true;
                Debug.Log($"[Gossip] {npcId} remembers: '{rumor.tag}' valence {rumor.valence:+0.00;-0.00} strength {rumor.strength:0.00} until day {rumor.expiresDay}");
            }
            return rumor;
        }

        /// <summary>Evening co-location exchange for the current day. Runs at most once per day unless forced.</summary>
        public int RunEveningGossip(bool force = false)
        {
            if (!force && State.LastGossipDay >= State.Day) return 0;

            NpcScheduleTable.GetCoLocatedGroups(DayPhase.Evening, _spotGroups, State.Day);
            _groupList.Clear();
            for (int spot = (int)VillageSpot.Forge; spot <= (int)VillageSpot.HerbGarden; spot++)
            {
                if (_spotGroups.TryGetValue((VillageSpot)spot, out List<string> group) && group.Count > 1) _groupList.Add(group);
            }

            _transfers.Clear();
            int count = GossipEngine.RunExchange(State, GossipTrust, _groupList, _transfers);
            // #42: listeners remember what they heard, and villagers pass on what the player told them (0 tokens).
            List<MemoryFact> shared = NpcMemoryGossip.Share(State.Memory, GossipTrust, _groupList, _transfers, State.Day, DisplayNameOf);
            // Dev-only (#45): the line contains what the player said.
            foreach (MemoryFact m in shared) MemoryLog.Text($"[Memory] Day {State.Day}: {m.holderId} learned from {m.fromId}: \"{m.text}\"");
            _dirty = true;
            SaveNow(forceCloud: false);

            bool anyShift = false;
            for (int i = 0; i < _transfers.Count; i++)
            {
                Debug.Log($"[Gossip] Day {State.Day}: {_transfers[i]}");
                if (!_transfers[i].Applied.IsZero) anyShift = true;
            }
            if (count == 0) Debug.Log($"[Gossip] Day {State.Day}: no rumors to share this evening.");

            if (announceGossip && anyShift && FeelManager.Instance != null)
                FeelManager.Instance.PlayMilestoneMoment("WORD SPREADS", FrontierPalette.HearthGold);

            GossipExchanged?.Invoke(_transfers);
            return count;
        }

        // ------------------------------------------------------------------ long-term memory (#42)

        /// <summary>Stores facts extracted from a finished conversation and persists them (local now, cloud throttled).</summary>
        public int RetainMemories(IReadOnlyList<MemoryFact> facts)
        {
            if (facts == null || facts.Count == 0) return 0;
            int n = 0;
            foreach (MemoryFact f in facts)
            {
                MemoryFact stored = State.Memory.Retain(f);
                if (stored == null) continue;
                n++;
                MemoryLog.Text($"[Memory] {stored.holderId} remembers (day {stored.day}, importance {stored.importance}): \"{stored.text}\"");
            }
            if (n > 0) { _dirty = true; SaveNow(forceCloud: false); }
            return n;
        }

        public List<MemoryFact> RecallMemories(string npcId, string playerMessage, int count = NpcMemoryStore.DefaultRecallCount) =>
            State.Memory.Recall(npcId, playerMessage, State.Day, count);

        private static string DisplayNameOf(string npcId)
        {
            foreach (var npc in VillageNpc.AllNpcs)
                if (npc != null && npc.NpcId == npcId) return npc.DisplayName;
            return null;
        }

        public string GetGossipGreeting(string npcId, Func<string, string> nameOf) =>
            GossipEngine.BuildGreetingLine(State.Rumors, npcId, State.Day, nameOf);

        public Rumor GetTopHeardRumor(string npcId) => GossipEngine.TopHeardRumor(State.Rumors, npcId, State.Day);

        private void HandlePhaseChanged(DayPhase previous, DayPhase next)
        {
            if (next == DayPhase.Evening) RunEveningGossip();
        }

        // ------------------------------------------------------------------ persistence

        /// <summary>
        /// Writes the local file synchronously (source of truth on this device) and asks the cloud gate for a write.
        /// The gate blocks cloud writes until the cloud copy has been read (#48), so a sign-in that only succeeds on
        /// the startup gate's Retry can never push local state over newer cloud progress.
        /// </summary>
        public void SaveNow(bool forceCloud)
        {
            if (SaveSlots.IsSaveBlocked(_slot)) return;   // slot was just deleted (#148)
            SocialSaveData snapshot = State.ToSaveData(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), _cloudBaselineAt, _cloudLastAttemptAt);
            bool written = WriteLocal(snapshot);
            _localSavedAt = LocalSaveStamp.Next(_localSavedAt, written, snapshot.savedAtUnixMs);
            if (_cloud != null) _cloud.LocalWriteFailed = !written;   // #63: the timer must not push under a failed write either
            if (!written) return;   // #60: keep the old stamp and push nothing under a failed one
            _dirty = false;
            _cloud?.RequestWrite(forceCloud);
        }

        /// <summary>Read-before-write cloud gate for the "social" slot (#48).</summary>
        public CloudSyncGate<SocialSaveData> CloudGate => _cloud;
        public bool IsCloudReconciled => _cloud != null && _cloud.IsReconciled;

        private CloudSyncGate<SocialSaveData> CreateCloudGate(long startupLocalSavedAt, long startupBaselineAt, long startupLastAttemptAt) =>
            new CloudSyncGate<SocialSaveData>("Social",
                () => PlayerSave.TryLoadAsync<SocialSaveData>(SaveSlots.CloudKey(CloudKey, _slot)),
                data => PlayerSave.SaveAsync(SaveSlots.CloudKey(CloudKey, _slot), data),
                () => State.ToSaveData(_localSavedAt, _cloudBaselineAt, _cloudLastAttemptAt),
                data => data.savedAtUnixMs,
                AdoptCloud,
                () => LiveOpsAllowsWrites() && FrontierLiveManager.CloudWritesAllowedFor(_slot),
                () => Time.realtimeSinceStartup,
                startupLocalSavedAt,
                cloudSaveIntervalSeconds,
                () => this != null,
                msg => Debug.LogWarning(msg),
                startupBaselineAt,
                HandleCloudBaselineChanged,
                startupLastAttemptAt,
                HandleCloudAttemptStarted);

        /// <summary>
        /// Persists the new cloud baseline in the local save right away (#33). Unsaved changes are saved with a new
        /// stamp (they differ from the cloud copy); otherwise the file is rewritten with its existing stamp.
        /// </summary>
        private void HandleCloudBaselineChanged(long baselineAt)
        {
            _cloudBaselineAt = baselineAt;
            long stamp = _dirty ? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() : _localSavedAt;
            bool written = WriteLocal(State.ToSaveData(stamp, _cloudBaselineAt, _cloudLastAttemptAt));
            _localSavedAt = LocalSaveStamp.Next(_localSavedAt, written, stamp);
            if (_cloud != null) _cloud.LocalWriteFailed = !written;   // #63: the timer must not push under a failed write either
            if (!written) return;   // #60: keep the old stamp and push nothing under a failed one
            _dirty = false;
        }

        /// <summary>
        /// A cloud push is about to start (#55): persist its stamp in the local save first, so if the reply is lost and
        /// the app is killed, the next launch recognises the cloud copy as ours. Writes the same state that is pushed.
        /// </summary>
        private void HandleCloudAttemptStarted(long attemptAt)
        {
            _cloudLastAttemptAt = attemptAt;
            WriteLocal(State.ToSaveData(_localSavedAt, _cloudBaselineAt, _cloudLastAttemptAt));
        }

        /// <summary>The cloud copy changed since this device last synced: load it (#33 baseline rule).</summary>
        private void AdoptCloud(SocialSaveData cloud)
        {
            State.LoadFrom(cloud);
            cloud.cloudBaselineAt = cloud.savedAtUnixMs;
            cloud.cloudLastAttemptAt = 0;   // the adopted copy supersedes any unacknowledged push (#55)
            _cloudBaselineAt = cloud.savedAtUnixMs;
            _cloudLastAttemptAt = 0;
            bool written = WriteLocal(cloud);
            _localSavedAt = LocalSaveStamp.Next(_localSavedAt, written, cloud.savedAtUnixMs);
            if (_cloud != null) _cloud.LocalWriteFailed = !written;   // #63: the timer must not push under a failed write either
            if (!written) return;   // #60: keep the old stamp and push nothing under a failed one
            _dirty = false;
            Debug.Log("[Social] Progress restored from cloud.");
        }

        private void Update() => _cloud?.Tick();

        private static bool LiveOpsAllowsWrites() =>
            FrontierLiveManager.Instance == null || FrontierLiveManager.Instance.LiveOpsEnabled;

        private SocialSaveData ReadLocal()
        {
            try
            {
                if (File.Exists(_localPath)) return JsonUtility.FromJson<SocialSaveData>(File.ReadAllText(_localPath));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Social] Local save unreadable, starting fresh: {e.Message}");
            }
            return null;
        }

        /// <summary>Returns false if the write failed; callers must then keep their old stamp (#60).</summary>
        private bool WriteLocal(SocialSaveData data)
        {
            try
            {
                // Write-then-swap so a crash mid-write never leaves a truncated save.
                string tmp = _localPath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data));
                if (File.Exists(_localPath)) File.Delete(_localPath);
                File.Move(tmp, _localPath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Social] Local save failed: {e.Message}");
                return false;
            }
        }

        private void HandleRelationshipChanged(RelationshipChange change) => _dirty = true;

        private void HandleDialogueClosed()
        {
            if (_dirty) SaveNow(forceCloud: false);
        }
    }
}
