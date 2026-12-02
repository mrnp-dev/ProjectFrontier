using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ProjectFrontier.Farm;
using ProjectFrontier.Guild;
using ProjectFrontier.Llm;
using ProjectFrontier.Net;
using ProjectFrontier.Social;
using UnityEngine;

namespace ProjectFrontier
{
    /// <summary>
    /// Scene owner of the Adventurers Guild (#20): manages Captain Aldric's quest board,
    /// C#-enforced bounty contracts &amp; rank progression, async Layer 2 LLM flavor descriptions
    /// with static fallback, relationship/gossip hooks, and local + Cloud Save persistence.
    /// </summary>
    public class FrontierGuildManager : MonoBehaviour
    {
        public static FrontierGuildManager Instance { get; private set; }

        private int _slot = 1;   // slot this manager loaded with (#148); never changes after Awake
        public const string CloudKey = "guild";
        public const string LocalFileName = "frontier_guild.json";

        [Header("Persistence")]
        public float cloudSaveIntervalSeconds = 30f;

        public GuildState State { get; private set; }
        public string LastSaveStatus => _cloud != null ? _cloud.LastStatus : "Local cache";
        public string LastFlavorSource { get; private set; } = "STATIC";
        public bool IsFetchingFlavor => _flavorFetches > 0;
        public bool IsCloudReconciled => _cloud != null && _cloud.IsReconciled;
        public bool HasPendingCloudSave => _cloud != null && _cloud.HasPendingWrite;
        /// <summary>Read-before-write cloud gate for the "guild" slot (shared with Farm/Social since #33).</summary>
        public CloudSyncGate<GuildSaveData> CloudGate => _cloud;

        public int CurrentDay => FrontierDayCycleManager.Instance != null
            ? FrontierDayCycleManager.Instance.CurrentDay
            : (FrontierSocialManager.Instance != null ? FrontierSocialManager.Instance.State.Day : 1);

        public event Action<string> StatusFeedback;
        public event Action FlavorUpdated;

        private FrontierDayCycleManager _dayCycle;
        private FrontierFarmManager _farm;
        private FrontierGameLoop _loop;
        private FrontierLlmManager _llm;
        private string _localPath;
        private bool _dirty;
        private long _localSavedAt;
        private long _cloudBaselineAt;
        private long _cloudLastAttemptAt;
        private CloudSyncGate<GuildSaveData> _cloud;
        private int _flavorFetches;
        private readonly HashSet<string> _flavorFailed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int _lastSeenLanterns;
        private CancellationTokenSource _lifetime;
        private readonly HashSet<string> _flavorInFlight = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _lifetime = new CancellationTokenSource();

            State = new GuildState(initialDay: CurrentDay);
            _slot = SaveSlots.Active;
            _localPath = Path.Combine(Application.persistentDataPath, SaveSlots.LocalFile(LocalFileName, _slot));
            GuildSaveData local = ReadLocal();
            if (local != null)
            {
                State.LoadFrom(local, CurrentDay);
                _localSavedAt = local.savedAtUnixMs;
                _cloudBaselineAt = Math.Max(0L, local.cloudBaselineAt);   // v1 saves: 0 = never synced (#33)
                _cloudLastAttemptAt = Math.Max(0L, local.cloudLastAttemptAt);   // pre-#55 saves: 0 = no attempt recorded
            }
            _cloud = CreateCloudGate(_localSavedAt, _cloudBaselineAt, _cloudLastAttemptAt);
            State.Changed += HandleStateChanged;
            State.RankChanged += HandleRankChanged;
        }

        private async void Start()
        {
            _dayCycle = FrontierDayCycleManager.Instance;
            if (_dayCycle != null)
            {
                _dayCycle.DayAdvanced += HandleDayAdvanced;
            }

            _farm = FrontierFarmManager.Instance;
            if (_farm != null)
            {
                _farm.CropHarvested += HandleCropHarvested;
                _farm.ItemCrafted += HandleItemCrafted;
            }

            _loop = FrontierGameLoop.Instance;
            if (_loop != null)
            {
                _lastSeenLanterns = _loop.CollectedLanterns;
                _loop.ProgressChanged += HandleLanternProgressChanged;
                _loop.DialogueUpdated += HandleDialogueUpdated;
            }

            _llm = FrontierLlmManager.Instance;
            if (_llm != null)
            {
                _llm.TurnCompleted += HandleLlmTurnCompleted;
            }

            State.RefreshBoardForDay(CurrentDay);
            _ = RefreshBoardFlavorAsync();
            await _cloud.ReconcileAsync();   // retried from Update until a read succeeds
        }

        // Cheap bool checks; retries an unfinished reconcile, then a pending cloud write, on their intervals.
        private void Update() => _cloud?.Tick();

        private void OnDestroy()
        {
            if (Instance != this) return;
            if (State != null)
            {
                State.Changed -= HandleStateChanged;
                State.RankChanged -= HandleRankChanged;
            }
            if (_dayCycle != null) _dayCycle.DayAdvanced -= HandleDayAdvanced;
            if (_farm != null)
            {
                _farm.CropHarvested -= HandleCropHarvested;
                _farm.ItemCrafted -= HandleItemCrafted;
            }
            if (_loop != null)
            {
                _loop.ProgressChanged -= HandleLanternProgressChanged;
                _loop.DialogueUpdated -= HandleDialogueUpdated;
            }
            if (_llm != null) _llm.TurnCompleted -= HandleLlmTurnCompleted;
            _lifetime?.Cancel();
            _lifetime?.Dispose();
            Instance = null;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveNow(forceCloud: true);
        }

        private void OnApplicationQuit() => SaveNow(forceCloud: true);

        // ------------------------------------------------------------------ gameplay actions

        public bool AcceptBounty(string bountyId, out string message)
        {
            if (State == null)
            {
                message = "GUILD NOT READY";
                return false;
            }

            bool ok = State.TryAccept(bountyId, CurrentDay, out message);
            if (ok)
            {
                MarkPlayerProgress();
                SynthAudioManager.Instance?.PlayUiClick();
                SaveNow(forceCloud: false);
            }
            else
            {
                SynthAudioManager.Instance?.PlayUiClick();
            }
            StatusFeedback?.Invoke(message);
            return ok;
        }

        public bool TurnInBounty(string bountyId, out BountyTurnInResult result)
        {
            if (State == null)
            {
                result = new BountyTurnInResult(false, bountyId, 0, 0, GuildRank.Bronze, GuildRank.Bronze, "GUILD NOT READY");
                return false;
            }

            InventoryState inv = FrontierFarmManager.Instance?.Inventory;
            SocialState social = FrontierSocialManager.Instance?.State;
            bool ok = State.TryTurnIn(bountyId, inv, social, out result);
            if (ok)
            {
                MarkPlayerProgress();
                SynthAudioManager.Instance?.PlayPickup();
                if (PlayerController2D.Instance != null)
                {
                    PlayerController2D.Instance.Motion?.PlayPickupPop();
                    FeelManager.Instance?.PlayPickupFeedback(
                        PlayerController2D.Instance.transform.position + Vector3.up * 0.55f,
                        $"+{result.GoldAwarded}G +{result.XpAwarded}XP");
                }
                if (result.RankedUp)
                {
                    SynthAudioManager.Instance?.PlayMilestone();
                    FeelManager.Instance?.PlayMilestoneMoment(
                        $"RANK UP · {GuildCatalog.GetRankShortLabel(result.NewRank)}!",
                        FrontierPalette.HearthGold);
                    _ = RefreshBoardFlavorAsync();
                }
                FrontierSocialManager.Instance?.SaveNow(forceCloud: false);
                FrontierFarmManager.Instance?.SaveNow(forceCloud: false);
                SaveNow(forceCloud: false);
            }
            else
            {
                SynthAudioManager.Instance?.PlayUiClick();
            }
            StatusFeedback?.Invoke(result.Message);
            return ok;
        }

        public bool AbandonBounty(string bountyId, out string message)
        {
            if (State == null)
            {
                message = "GUILD NOT READY";
                return false;
            }

            SocialState social = FrontierSocialManager.Instance?.State;
            bool ok = State.TryAbandon(bountyId, social, out message);
            if (ok)
            {
                MarkPlayerProgress();
                SynthAudioManager.Instance?.PlayUiClick();
                FrontierSocialManager.Instance?.SaveNow(forceCloud: false);
                SaveNow(forceCloud: false);
            }
            StatusFeedback?.Invoke(message);
            return ok;
        }

        /// <summary>
        /// External progress hook used by Farming, Dialogue, Lanterns, and upcoming Dungeon/Combat (#21-#22).
        /// </summary>
        public int RecordObjectiveProgress(BountyObjectiveKind kind, string targetId = null, int delta = 1)
        {
            if (State == null) return 0;
            int updated = State.RecordProgress(kind, targetId, delta);
            if (updated > 0)
            {
                MarkPlayerProgress();
                SaveNow(forceCloud: false);
            }
            return updated;
        }

        public string GetBountyDescription(BountyDef def)
        {
            if (def == null) return string.Empty;
            return State != null ? State.GetDisplayDescription(def, CurrentDay) : def.StaticDescription;
        }

        public void ResetToStarterState()
        {
            if (State == null) return;
            State.ResetToStarter(CurrentDay);
            LastFlavorSource = "STATIC";
            _flavorFailed.Clear();
            MarkPlayerProgress();
            SaveNow(forceCloud: false);
        }

        // ------------------------------------------------------------------ Layer 2 async flavor

        /// <summary>
        /// Non-blocking Layer 2 LLM flavor refresh for the current day's posted bounties.
        /// Uses cached values when present and falls back silently to static copy on a connection drop or error.
        /// </summary>
        public async Task RefreshBoardFlavorAsync(BountyFlavorService customService = null)
        {
            if (State == null || this == null) return;
            int day = CurrentDay;
            GuildRank rank = State.Rank;
            var boardSnapshot = new List<string>(State.BoardBountyIds);
            if (boardSnapshot.Count == 0) return;

            BountyFlavorService service = customService ?? BuildDefaultFlavorService();
            if (service == null)
            {
                LastFlavorSource = "STATIC";
                return;
            }

            string townHint = BuildTownContextHint();
            _flavorFetches++;
            try
            {
                for (int i = 0; i < boardSnapshot.Count; i++)
                {
                    if (this == null || _lifetime.IsCancellationRequested) return;
                    string bountyId = boardSnapshot[i];
                    if (State.TryGetCachedFlavor(day, bountyId, out _)) continue;
                    BountyDef def = GuildCatalog.GetBounty(bountyId);
                    if (def == null) continue;

                    string key = State.MakeFlavorKey(day, bountyId);
                    if (_flavorFailed.Contains(key)) continue;   // fell back once today: keep static, don't re-ask
                    if (!_flavorInFlight.Add(key)) continue;
                    try
                    {
                        BountyFlavorResult res = await service.GenerateFlavorAsync(def, day, rank, townHint, _lifetime.Token);
                        if (this == null) return;
                        if (!res.UsedFallback && !string.IsNullOrWhiteSpace(res.Text))
                        {
                            State.SetCachedFlavor(day, bountyId, res.Text);
                            LastFlavorSource = $"LAYER 2 · {res.ProviderName.ToUpperInvariant()}";
                            _dirty = true;
                            FlavorUpdated?.Invoke();
                        }
                        else
                        {
                            _flavorFailed.Add(key);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                    finally
                    {
                        _flavorInFlight.Remove(key);
                    }
                }
                if (_dirty) SaveNow(forceCloud: false);
            }
            finally
            {
                _flavorFetches = Math.Max(0, _flavorFetches - 1);
            }
        }

        private BountyFlavorService BuildDefaultFlavorService()
        {
            var llm = FrontierLlmManager.Instance;
            ILLMProvider primary = llm?.Service?.Primary;
            if (primary == null || !primary.RequiresNetwork) return null;
            return new BountyFlavorService(
                primary,
                () => FrontierConnectionManager.AllowsNetworkCalls,
                BountyFlavorService.DefaultTimeoutSeconds,
                llm.Service.Usage);   // counted in session token stats (#25)
        }

        private string BuildTownContextHint()
        {
            var social = FrontierSocialManager.Instance;
            if (social == null) return string.Empty;
            Relationship aldric = social.Get("aldric");
            return $"Aldric standing: {aldric.State}";
        }

        // ------------------------------------------------------------------ event subscriptions

        private void HandleStateChanged() => _dirty = true;

        private void HandleRankChanged(GuildRank previous, GuildRank next)
        {
            Debug.Log($"[Guild] Promoted from {previous} to {next} ({State.GuildXp} XP).");
        }

        private void HandleDayAdvanced(int newDay)
        {
            if (State == null) return;
            State.RefreshBoardForDay(newDay);
            _flavorFailed.Clear();
            _dirty = true;
            SaveNow(forceCloud: false);
            _ = RefreshBoardFlavorAsync();
        }

        private void HandleCropHarvested(string cropId, int quantity)
        {
            RecordObjectiveProgress(BountyObjectiveKind.HarvestCrops, cropId, 1);
        }

        private void HandleItemCrafted(string itemId, int quantity)
        {
            RecordObjectiveProgress(BountyObjectiveKind.CraftPotions, itemId, Math.Max(1, quantity));
        }

        private void HandleLanternProgressChanged(int collected, int goal)
        {
            int delta = collected - _lastSeenLanterns;
            _lastSeenLanterns = collected;
            if (delta > 0)
                RecordObjectiveProgress(BountyObjectiveKind.CollectLanternShards, null, delta);
        }

        private void HandleDialogueUpdated(VillageNpc npc, int lineIndex)
        {
            if (npc != null && lineIndex == 0 && !string.IsNullOrEmpty(npc.NpcId))
                RecordObjectiveProgress(BountyObjectiveKind.SpeakWithVillager, npc.NpcId, 1);
        }

        private void HandleLlmTurnCompleted(LlmTurnResult result)
        {
            if (result != null && !string.IsNullOrEmpty(result.NpcId))
                RecordObjectiveProgress(BountyObjectiveKind.SpeakWithVillager, result.NpcId, 1);
        }

        // ------------------------------------------------------------------ persistence

        private void MarkPlayerProgress() => _dirty = true;

        /// <summary>
        /// Writes the local file synchronously (source of truth on this device) and asks the shared cloud gate for a
        /// write. The gate blocks cloud writes until the cloud copy has been read and reconciled against this device's
        /// cloud baseline (#33), never drops a write, and retries failures on the interval without blocking.
        /// </summary>
        public void SaveNow(bool forceCloud)
        {
            if (SaveSlots.IsSaveBlocked(_slot)) return;   // slot was just deleted (#148)
            if (State == null || string.IsNullOrEmpty(_localPath)) return;
            GuildSaveData snapshot = State.ToSaveData(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), _cloudBaselineAt, _cloudLastAttemptAt);
            bool written = WriteLocal(snapshot);
            _localSavedAt = LocalSaveStamp.Next(_localSavedAt, written, snapshot.savedAtUnixMs);
            if (_cloud != null) _cloud.LocalWriteFailed = !written;   // #63: the timer must not push under a failed write either
            if (!written) return;   // #60: keep the old stamp and push nothing under a failed one
            _dirty = false;
            _cloud?.RequestWrite(forceCloud);
        }

        private CloudSyncGate<GuildSaveData> CreateCloudGate(long startupLocalSavedAt, long startupBaselineAt, long startupLastAttemptAt) =>
            new CloudSyncGate<GuildSaveData>("Guild",
                () => PlayerSave.TryLoadAsync<GuildSaveData>(SaveSlots.CloudKey(CloudKey, _slot)),
                data => PlayerSave.SaveAsync(SaveSlots.CloudKey(CloudKey, _slot), data),
                () => State.ToSaveData(_localSavedAt, _cloudBaselineAt, _cloudLastAttemptAt),
                data => data.savedAtUnixMs,
                AdoptCloud,
                () => LiveOpsAllowsWrites() && FrontierLiveManager.CloudWritesAllowedFor(_slot),
                () => Time.realtimeSinceStartup,
                startupLocalSavedAt,
                cloudSaveIntervalSeconds,
                () => this != null && State != null,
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
            if (State == null || string.IsNullOrEmpty(_localPath)) return;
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
            if (State == null || string.IsNullOrEmpty(_localPath)) return;
            WriteLocal(State.ToSaveData(_localSavedAt, _cloudBaselineAt, _cloudLastAttemptAt));
        }

        /// <summary>
        /// The cloud copy changed since this device last synced (#33 baseline rule): load it, even if the player already
        /// acted this session (those actions are dropped), so starter or stale local state never overwrites newer cloud
        /// progress.
        /// </summary>
        private void AdoptCloud(GuildSaveData cloud)
        {
            State.LoadFrom(cloud, CurrentDay);
            cloud.cloudBaselineAt = cloud.savedAtUnixMs;
            cloud.cloudLastAttemptAt = 0;   // the adopted copy supersedes any unacknowledged push (#55)
            _cloudBaselineAt = cloud.savedAtUnixMs;
            _cloudLastAttemptAt = 0;
            bool written = WriteLocal(cloud);
            _localSavedAt = LocalSaveStamp.Next(_localSavedAt, written, cloud.savedAtUnixMs);
            if (_cloud != null) _cloud.LocalWriteFailed = !written;   // #63: the timer must not push under a failed write either
            if (!written) return;   // #60: keep the old stamp and push nothing under a failed one
            _dirty = false;
            StatusFeedback?.Invoke("Guild progress restored from cloud");
            _flavorFailed.Clear();
            _ = RefreshBoardFlavorAsync();
        }

        private GuildSaveData ReadLocal()
        {
            try
            {
                if (!File.Exists(_localPath)) return null;
                string json = File.ReadAllText(_localPath);
                if (string.IsNullOrWhiteSpace(json)) return null;
                return JsonUtility.FromJson<GuildSaveData>(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Guild] Local save unreadable ({e.Message}); starting fresh.");
                return null;
            }
        }

        /// <summary>Returns false if the write failed; callers must then keep their old stamp (#60).</summary>
        private bool WriteLocal(GuildSaveData snapshot)
        {
            try
            {
                string dir = Path.GetDirectoryName(_localPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                // Write-then-swap (same as Farm/Social) so a crash mid-write never leaves a truncated save.
                string tmp = _localPath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(snapshot));
                if (File.Exists(_localPath)) File.Delete(_localPath);
                File.Move(tmp, _localPath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Guild] Local save failed: {e.Message}");
                return false;
            }
        }

        private static bool LiveOpsAllowsWrites() =>
            FrontierLiveManager.Instance == null || FrontierLiveManager.Instance.LiveOpsEnabled;
    }
}
