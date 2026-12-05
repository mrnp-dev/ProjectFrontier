using ProjectFrontier.Farm;
using ProjectFrontier.Net;
using ProjectFrontier.Raid;
using ProjectFrontier.Social;
using ProjectFrontier.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectFrontier
{
    /// <summary>
    /// Day 5 raid (#24) runtime. Owns the <see cref="RaidState"/> (stored as JSON in the existing social save through
    /// <see cref="SocialState.RaidJson"/>, no version bump, written via FrontierSocialManager.SaveNow so it uses the
    /// same WriteLocal / LocalSaveStamp.Next path), hooks the day change, runs <see cref="RaidSimulation"/>, draws the
    /// raiders from a fixed pool and shows a small morale bar with Rally / Encourage buttons.
    /// Cozy rule: a lost raid only applies <see cref="RaidOutcomeRules.Aftermath"/> (bounded coin loss, mood, repairable
    /// damage). It never touches items, crops, pets or ranks, and rank/reputation is not changed by this manager.
    /// No per-frame allocations: raiders and UI are built once.
    /// </summary>
    public sealed class FrontierRaidManager : MonoBehaviour
    {
        public const float ActionCooldownSeconds = 8f;

        public static FrontierRaidManager Instance { get; private set; }

        public RaidState State { get; private set; }
        public RaidSimulation Simulation { get; private set; }
        public bool RaidRunning => Simulation != null && !Simulation.Finished;
        public float RallyCooldown { get; private set; }
        public float EncourageCooldown { get; private set; }
        public event System.Action<string> Announcement;

        private readonly RaidScheduleConfig _config = new RaidScheduleConfig();
        private NavGrid2D _nav;
        private RaidFlowField _field;
        private int _spawnX, _spawnY;
        private SpriteRenderer[] _raiders;
        private SpriteRenderer[] _defenders;
        private int _goalX, _goalY, _lastFightRound = -1;
        private float _pulse;
        private GameObject _bannerRoot;
        private Text _bannerText;
        private float _bannerSeconds;
        private Transform _root;
        private GameObject _hud;
        private Image _moraleFill;
        private Text _moraleLabel;
        private Button _rallyBtn, _encourageBtn;
        private int _lastWave = -1;
        private int _lastDay = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
            TryCreate();
        }

        private static void HandleSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => TryCreate();

        private static void TryCreate()
        {
            if (Instance != null || FrontierGameLoop.Instance == null) return;
            new GameObject("FrontierRaidManager").AddComponent<FrontierRaidManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            var social = FrontierSocialManager.Instance;
            State = RaidPersistence.Load(social != null ? social.State.RaidJson : null, NewSeed(), _config);
            var day = FrontierDayCycleManager.Instance;
            if (day != null)
            {
                day.DayAdvanced += HandleDayAdvanced;
                _lastDay = day.CurrentDay;
                HandleDayAdvanced(day.CurrentDay);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            var day = FrontierDayCycleManager.Instance;
            if (day != null) day.DayAdvanced -= HandleDayAdvanced;
        }

        private static int NewSeed() => (int)(System.DateTime.UtcNow.Ticks & 0x7FFFFFFF);

        // ------------------------------------------------------------------ day hook

        private void HandleDayAdvanced(int day)
        {
            if (State == null) return;
            if (RaidRunning) return;   // never swap state under a live raid
            RaidPhase before = State.Phase;
            RaidPhase after = RaidFeature.OnDay(RaidFeature.Enabled, State, day);   // #86: off = no new raid, old one dropped quietly
            if (after == RaidPhase.Warned && before != RaidPhase.Warned)
                Announce("Scouts spotted raiders heading for town. They will come tomorrow.");
            if (after == RaidPhase.Active) StartOrResumeRaid();
            if (after != before) Persist();
        }

        // ------------------------------------------------------------------ raid lifecycle

        private void StartOrResumeRaid()
        {
            if (RaidRunning || State.Phase != RaidPhase.Active) return;
            if (!BuildField()) { Resolve(RaidOutcome.Victory, silent: true); return; }   // no map: nothing to fight on, no penalty

            if (State.fighterIds == null || State.fighterIds.Length == 0)
            {
                var ids = new string[AdventurerRoster.All.Count];
                var morale = new int[ids.Length];
                var social = FrontierSocialManager.Instance;
                for (int i = 0; i < ids.Length; i++)
                {
                    AdventurerTemperament t = AdventurerRoster.All[i];
                    ids[i] = t.NpcId;
                    morale[i] = RaidMoraleRules.StartingMorale(t, social != null ? social.Get(t.NpcId) : null);
                }
                State.Begin(ids, morale);
            }
            Simulation = new RaidSimulation(State, _field, _spawnX, _spawnY);
            _lastWave = State.wave;
            EnsureView();
            _hud.SetActive(true);
            Announce("Raiders at the gate! Rally and encourage the defenders.");
            ShowBanner("RAIDERS FROM THE EAST!", 4f);
            Persist();
        }

        private bool BuildField()
        {
            var day = FrontierDayCycleManager.Instance;
            _nav = day != null ? day.NavGrid : null;
            if (_nav == null) return false;
            if (_field == null || _field.Width != _nav.Width || _field.Height != _nav.Height) _field = new RaidFlowField(_nav.Width, _nav.Height);
            for (int y = 0; y < _nav.Height; y++)
                for (int x = 0; x < _nav.Width; x++)
                    _field.SetBlocked(x, y, !_nav.IsWalkable(x, y));
            int gx = _nav.Width / 2, gy = _nav.Height / 2;
            int goal = _nav.FindNearestWalkableCell(gx, gy, 8);
            if (goal < 0) return false;
            _nav.FromIndex(goal, out gx, out gy);
            _goalX = gx; _goalY = gy;
            int spawn = _nav.FindNearestWalkableCell(_nav.Width - 2, gy, 8);
            if (spawn < 0) return false;
            _nav.FromIndex(spawn, out _spawnX, out _spawnY);
            return _field.Compute(gx, gy) && _field.Distance(_spawnX, _spawnY) != RaidFlowField.Unreachable;
        }

        private void Resolve(RaidOutcome outcome, bool silent = false)
        {
            State.Resolve(outcome);
            RaidAftermath after = default;
            if (!State.aftermathApplied)
            {
                int gold = FrontierFarmManager.Instance != null ? FrontierFarmManager.Instance.Inventory.Gold : 0;
                after = RaidOutcomeRules.Aftermath(outcome, gold, State.townIntegrity);
                int key = RaidAftermathLedger.KeyFor(State);
                var farm = FrontierFarmManager.Instance;
                int marker = farm != null ? farm.LastRaidAftermathKey : 0;
                if (RaidAftermathLedger.ShouldApply(false, marker, key))
                {
                    ApplyAftermath(after);
                    if (farm != null) farm.CommitRaidAftermath(key);   // coins + marker hit disk together, BEFORE the raid result (#75)
                }
                State.aftermathApplied = true;
                State.damagedBuildings = after.DamagedBuildings;
            }
            Simulation = null;
            if (_hud != null) _hud.SetActive(false);
            HideRaiders();
            HideDefenders();
            if (!silent) { Announce(Summary(after)); ShowBanner(BannerFor(outcome), 7f); }
            Persist();
        }

        private static string BannerFor(RaidOutcome o)
        {
            switch (o)
            {
                case RaidOutcome.Victory: return "VICTORY! The raid is beaten";
                case RaidOutcome.HeldWithDamage: return "THE TOWN HELD (a little battered)";
                case RaidOutcome.Overrun: return "OVERRUN! Raiders got through";
                default: return string.Empty;
            }
        }

        private void ShowBanner(string text, float seconds)
        {
            if (_bannerText == null || string.IsNullOrEmpty(text)) return;
            _bannerText.text = text; _bannerSeconds = seconds; _bannerRoot.SetActive(true);
        }

        private static string Summary(RaidAftermath a)
        {
            switch (a.Outcome)
            {
                case RaidOutcome.Victory: return $"The raid is beaten! +{a.GoldDelta} coins. Everyone cheers.";
                case RaidOutcome.HeldWithDamage: return $"The town held, a little battered (+{a.GoldDelta} coins). Repairs finish overnight.";
                case RaidOutcome.Overrun: return $"The raiders got through and took {-a.GoldDelta} coins. Nothing else is lost; repairs finish overnight.";
                default: return string.Empty;
            }
        }

        private void ApplyAftermath(RaidAftermath a)
        {
            var farm = FrontierFarmManager.Instance;
            if (farm != null && farm.Inventory != null)
            {
                if (a.GoldDelta > 0) farm.Inventory.AddGold(a.GoldDelta);
                else if (a.GoldDelta < 0) farm.Inventory.TrySpendGold(-a.GoldDelta);   // bounded by Aftermath(): never more than owned
            }
            var social = FrontierSocialManager.Instance;
            if (social != null && a.VillagerMoodDelta != 0 && State.fighterIds != null)
            {
                int m = a.VillagerMoodDelta;
                for (int i = 0; i < State.fighterIds.Length; i++)
                    social.ApplyDelta(State.fighterIds[i], new AxisDeltas(0, m, 0), DeltaSource.Scripted);   // clamped social delta
            }
            // ReputationDelta is intentionally not applied: ranks are never lowered by a raid (cozy rule, #24).
        }

        // ------------------------------------------------------------------ persistence (existing save path)

        private void Persist()
        {
            var social = FrontierSocialManager.Instance;
            if (social == null || State == null) return;
            social.State.RaidJson = RaidPersistence.ToJson(State);
            social.SaveNow(false);
        }

        // ------------------------------------------------------------------ tick

        private void Update()
        {
            if (RallyCooldown > 0f) RallyCooldown -= Time.deltaTime;
            if (EncourageCooldown > 0f) EncourageCooldown -= Time.deltaTime;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var kb = Keyboard.current;
            if (kb != null && kb.f9Key.wasPressedThisFrame) DebugTriggerRaid();
#endif
            if (_bannerSeconds > 0f)
            {
                _bannerSeconds -= Time.unscaledDeltaTime;
                if (_bannerSeconds <= 0f && _bannerRoot != null) _bannerRoot.SetActive(false);
            }
            if (Simulation == null) return;
            if (!MenuStageRules.RaidMayTick(FrontierGameLoop.AtMenuStage)) return;   // menu stage: a raid loaded from a save stays frozen and undrawn (#224)
            if (FrontierGameLoop.Instance != null && (FrontierGameLoop.Instance.ConnectionHold || FrontierGameLoop.Instance.State == RunState.Paused)) return;

            Simulation.Tick(Time.deltaTime);
            if (State.wave != _lastWave) { _lastWave = State.wave; Persist(); }
            DrawRaiders();
            DrawDefenders();
            RefreshHud();
            if (Simulation.Finished) Resolve(Simulation.Result);
        }

        // ------------------------------------------------------------------ player actions

        /// <summary>Rally: a rousing call that flatters the defenders so even proud ones will take orders.</summary>
        public bool Rally()
        {
            if (!RaidRunning || RallyCooldown > 0f) return false;
            RallyCooldown = ActionCooldownSeconds;
            Simulation.PlayerAction(RaidMoraleEvent.Flattered);
            return true;
        }

        /// <summary>Encourage: lifts morale of the defenders who listen.</summary>
        public bool Encourage()
        {
            if (!RaidRunning || EncourageCooldown > 0f) return false;
            EncourageCooldown = ActionCooldownSeconds;
            Simulation.PlayerAction(RaidMoraleEvent.Encouraged);
            return true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Dev-only (compiled out of release builds): start the raid now, whatever the day.</summary>
        public void DebugTriggerRaid()
        {
            if (!RaidFeature.Enabled || RaidRunning) return;   // #86: F9 only works while the raid feature is on
            State = new RaidState { seed = NewSeed(), plannedDay = _lastDay };
            State.Phase = RaidPhase.Active;
            StartOrResumeRaid();
        }
#endif

        // ------------------------------------------------------------------ view

        private void Announce(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Announcement?.Invoke(text);
            var ui = FindFirstObjectByType<FrontierFarmUI>();   // rare, once per announcement
            if (ui != null) ui.ShowFeedbackToast(text);
        }

        private void EnsureView()
        {
            if (_root != null) return;
            _root = new GameObject("RaidRaiders").transform;
            _root.SetParent(transform, false);
            Sprite sprite = PixelArtFactory.GetCircleUiSprite("raid_raider", 14, new Color(0.62f, 0.2f, 0.22f), new Color(0.2f, 0.06f, 0.08f));
            _raiders = new SpriteRenderer[RaidSimulation.MaxRaiders];
            for (int i = 0; i < _raiders.Length; i++)
            {
                var go = new GameObject("Raider" + i);
                go.transform.SetParent(_root, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = 8;
                go.SetActive(false);
                _raiders[i] = sr;
            }
            Sprite dsprite = PixelArtFactory.GetCircleUiSprite("raid_defender", 14, new Color(0.3f, 0.5f, 0.9f), new Color(0.08f, 0.12f, 0.3f));
            _defenders = new SpriteRenderer[8];
            for (int i = 0; i < _defenders.Length; i++)
            {
                var go = new GameObject("Defender" + i);
                go.transform.SetParent(_root, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = dsprite; sr.sortingOrder = 9;
                go.SetActive(false);
                _defenders[i] = sr;
            }
            BuildHud();
        }

        private void DrawDefenders()
        {
            if (_defenders == null) return;
            int n = Mathf.Min(_defenders.Length, Simulation.FighterCount);
            if (Simulation.FightRound != _lastFightRound) { _lastFightRound = Simulation.FightRound; _pulse = 0.25f; }
            if (_pulse > 0f) _pulse -= Time.deltaTime;
            Vector2 c = _nav.CellToWorld(_goalX, _goalY);
            for (int i = 0; i < _defenders.Length; i++)
            {
                bool on = i < n;
                GameObject go = _defenders[i].gameObject;
                if (go.activeSelf != on) go.SetActive(on);
                if (!on) continue;
                float ang = (i + 0.5f) / n * Mathf.PI - Mathf.PI * 0.5f;   // arc on the east side, facing the raiders
                go.transform.position = new Vector3(c.x + Mathf.Cos(ang) * 1.4f, c.y + Mathf.Sin(ang) * 1.4f, 0f);
                float s = _pulse > 0f ? 1.35f : 1f;
                go.transform.localScale = new Vector3(s, s, 1f);
                RaidStance st = Simulation.StanceOf(i);
                _defenders[i].color = st == RaidStance.Panicking ? new Color(0.6f, 0.6f, 0.6f) : Color.white;
            }
        }

        private void HideDefenders()
        {
            if (_defenders == null) return;
            for (int i = 0; i < _defenders.Length; i++) _defenders[i].gameObject.SetActive(false);
        }

        private void DrawRaiders()
        {
            for (int i = 0; i < _raiders.Length; i++)
            {
                bool alive = Simulation.IsAlive(i);
                GameObject go = _raiders[i].gameObject;
                if (go.activeSelf != alive) go.SetActive(alive);
                if (!alive) continue;
                Vector2 p = _nav.CellToWorld(Simulation.RaiderX(i), Simulation.RaiderY(i));
                go.transform.position = new Vector3(p.x, p.y, 0f);
                float s = Simulation.IsBrute(i) ? 1.8f : 1f;
                go.transform.localScale = new Vector3(s, s, 1f);
                _raiders[i].color = Simulation.IsEngaged(i) ? new Color(1f, 0.65f, 0.35f) : Color.white;   // orange while the defenders hit it
            }
        }

        private void HideRaiders()
        {
            if (_raiders == null) return;
            for (int i = 0; i < _raiders.Length; i++) _raiders[i].gameObject.SetActive(false);
        }

        private void BuildHud()
        {
            _hud = new GameObject("RaidHud");
            _hud.transform.SetParent(transform, false);
            var canvas = _hud.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = _hud.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(480f, 270f);
            _hud.AddComponent<GraphicRaycaster>();
            Sprite solid = PixelArtFactory.GetSolidUiSprite();

            Image back = MakeImage("MoraleBack", _hud.transform, solid, new Color(0f, 0f, 0f, 0.55f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(150f, 10f));
            _moraleFill = MakeImage("MoraleFill", back.transform, solid, new Color(0.45f, 0.8f, 0.45f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(148f, 8f));
            _moraleFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            _moraleFill.rectTransform.anchoredPosition = new Vector2(1f, 0f);
            _moraleLabel = MakeText("MoraleLabel", _hud.transform, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(200f, 12f));
            _rallyBtn = MakeButton("Rally", _hud.transform, solid, "RALLY", new Vector2(-48f, 26f), () => Rally());
            _encourageBtn = MakeButton("Encourage", _hud.transform, solid, "CHEER", new Vector2(48f, 26f), () => Encourage());
            _hud.SetActive(false);

            _bannerRoot = new GameObject("RaidBanner");
            _bannerRoot.transform.SetParent(transform, false);
            var bc = _bannerRoot.AddComponent<Canvas>();
            bc.renderMode = RenderMode.ScreenSpaceOverlay; bc.sortingOrder = 41;
            var bs = _bannerRoot.AddComponent<CanvasScaler>();
            bs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; bs.referenceResolution = new Vector2(480f, 270f);
            Image bb = MakeImage("BannerBack", _bannerRoot.transform, solid, new Color(0f, 0f, 0f, 0.6f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(260f, 26f));
            _bannerText = MakeText("BannerText", bb.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(256f, 18f));
            _bannerText.fontSize = 14; _bannerText.fontStyle = FontStyle.Bold;
            _bannerRoot.SetActive(false);
        }

        private static Image MakeImage(string name, Transform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite; img.color = color; img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return img;
        }

        private static Text MakeText(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 8; t.alignment = TextAnchor.UpperCenter; t.color = Color.white; t.raycastTarget = false;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return t;
        }

        private static Button MakeButton(string name, Transform parent, Sprite solid, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            Image img = MakeImage(name, parent, solid, new Color(0.2f, 0.3f, 0.5f, 0.9f), new Vector2(0.5f, 0f), pos, new Vector2(84f, 28f));
            img.raycastTarget = true;
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            Text t = MakeText(name + "Label", img.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 12f));
            t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            t.text = label;
            return btn;
        }

        private void RefreshHud()
        {
            int avg = Simulation.AverageMorale();
            _moraleFill.rectTransform.sizeDelta = new Vector2(148f * avg / 100f, 8f);
            _moraleFill.color = avg < 35 ? new Color(0.85f, 0.35f, 0.3f) : avg > 75 ? new Color(0.95f, 0.8f, 0.3f) : new Color(0.45f, 0.8f, 0.45f);
            int w = State.wave + 1;
            if (_hudWave != w || _hudAvg != avg)
            {
                _hudWave = w; _hudAvg = avg;
                _moraleLabel.text = "Wave " + w + "/" + State.wavesTotal + "  Morale " + avg;
            }
            _rallyBtn.interactable = RallyCooldown <= 0f;
            _encourageBtn.interactable = EncourageCooldown <= 0f;
        }

        private int _hudWave = -1, _hudAvg = -1;
    }
}
