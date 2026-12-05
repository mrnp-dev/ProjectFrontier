using System;
using System.Collections;
using System.Collections.Generic;
using ProjectFrontier.Dungeon;
using ProjectFrontier.Guild;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace ProjectFrontier
{
    /// <summary>A loaded ruins floor as seen by content systems (#22 enemies/loot, #23 pets).</summary>
    public sealed class DungeonFloorContext
    {
        public DungeonFloorLayout Layout { get; }
        public Vector3 Origin { get; }
        public Transform Root { get; }
        public int FloorNumber => Layout.FloorNumber;

        public DungeonFloorContext(DungeonFloorLayout layout, Vector3 origin, Transform root)
        {
            Layout = layout;
            Origin = origin;
            Root = root;
        }

        /// <summary>World position of the centre of a layout cell.</summary>
        public Vector3 CellToWorld(Vector2Int cell) => Origin + new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f);

        public Vector2Int WorldToCell(Vector3 world) =>
            new Vector2Int(Mathf.FloorToInt(world.x - Origin.x), Mathf.FloorToInt(world.y - Origin.y));
    }

    /// <summary>
    /// Hook for content that lives on ruins floors (#22 combat: enemies, loot; #23 pets). Register with
    /// <see cref="FrontierDungeonManager.RegisterContentProvider"/>. Spawn from pools at <c>Layout.EnemySpawns</c> /
    /// <c>Layout.LootSpawns</c>, give spawned objects an <see cref="OffscreenCullable"/> (and implement
    /// <see cref="IOffscreenAware"/> on whatever animates or ticks), and return everything to the pool on unload.
    /// The boss fight itself reports back through <see cref="FrontierDungeonManager.ReportBossDefeated"/> and
    /// <see cref="FrontierDungeonManager.ReportPlayerDowned"/>.
    /// </summary>
    public interface IDungeonContentProvider
    {
        void OnFloorLoaded(DungeonFloorContext floor);
        void OnFloorUnloaded(DungeonFloorContext floor);
        void OnBossStateChanged(DungeonFloorContext floor, MiniBossState state, Vector3 bossPosition);
    }

    /// <summary>
    /// Frontier Ruins (#21): the entrance gate at the east end of the village road, three generated floors and the
    /// floor-3 mini-boss encounter shell. Floors live in the same scene at <see cref="DungeonOrigin"/> (far east of the
    /// village, so off-screen culling and frustum culling keep the village quiet while below) on two chunk-mode
    /// tilemaps from one atlas; walls get a composite collider for #22's physics queries, while the kinematic player is
    /// kept out of walls by <see cref="DungeonGridCollision"/> on the layout grid.
    /// <para>Cozy rules: the waystone back to Oakhaven is always next to the arrival point, no door ever locks, and every
    /// way of leaving (including being knocked out or the day ending) keeps all progress (<see cref="DungeonRules"/>).</para>
    /// <para>No save data: floors come from a per-day seed and a run is short, so an interrupted run restarts at the gate.
    /// Self-bootstraps in any scene with a <see cref="FrontierGameLoop"/> (no scene edits needed).</para>
    /// </summary>
    public sealed class FrontierDungeonManager : MonoBehaviour, IPlayerMoveConstraint
    {
        public static readonly Vector3 DungeonOrigin = new Vector3(200f, -18f, 0f);
        public static readonly Vector3 RuinsGatePosition = new Vector3(11.2f, -0.8f, 0f);
        /// <summary>The player's collision box sits at the feet, below the transform pivot.</summary>
        public static readonly Vector2 PlayerFeetOffset = new Vector2(0f, -0.3f);
        public static readonly Vector2 PlayerHalfExtents = new Vector2(0.28f, 0.16f);
        private const float FadeSeconds = 0.22f;
        private static readonly Vector3 HomesteadFallback = new Vector3(-19.5f, 1.2f, 0f);

        public static FrontierDungeonManager Instance { get; private set; }

        public DungeonRun Run { get; } = new DungeonRun(3);
        public DungeonFloorLayout CurrentLayout { get; private set; }
        public DungeonFloorContext CurrentFloor { get; private set; }
        public MiniBossEncounter Boss { get; private set; }
        public bool InDungeon => Run.Active;
        public bool IsTraveling => _travelRoutine != null;
        /// <summary>The mini-boss visual on floor 3 (#22 moves it and flashes it); null before the ruins are built.</summary>
        public DungeonBossShell BossShell => _bossShell;

        public event Action<DungeonFloorContext> FloorLoaded;
        public event Action<DungeonRunResult> RunEnded;
        public event Action<MiniBossState> BossStateChanged;

        private readonly List<IDungeonContentProvider> _providers = new List<IDungeonContentProvider>(4);
        private readonly DungeonGenSettings _settings = DungeonGenSettings.Default;

        private Material _litMat, _unlitMat;
        private GameObject _root;
        private Tilemap _floorMap, _wallMap;
        private Tile[] _floorTiles;
        private Tile _wallTop, _wallFace;
        private TileBase[] _floorBlock, _wallBlock;
        private HomesteadStation _gate, _waystone, _stairs, _bossExit;
        private DungeonBossShell _bossShell;
        private Image _fade;
        private Coroutine _travelRoutine;
        private FrontierDayCycleManager _dayCycle;

        // ------------------------------------------------------------------ bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            TryCreate();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode) => TryCreate();

        private static void TryCreate()
        {
            if (Instance != null || FrontierGameLoop.Instance == null) return;
            new GameObject("FrontierDungeonManager").AddComponent<FrontierDungeonManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            ResolveMaterials();
            BuildGate();
            BuildDungeonRoot();
            _dayCycle = FrontierDayCycleManager.Instance;
            if (_dayCycle != null) _dayCycle.DayAdvanced += HandleDayAdvanced;
        }

        private void OnDestroy()
        {
            if (_dayCycle != null) _dayCycle.DayAdvanced -= HandleDayAdvanced;
            if (Boss != null) Boss.StateChanged -= HandleBossStateChanged;
            var player = PlayerController2D.Instance;
            if (player != null && ReferenceEquals(player.MoveConstraint, this)) player.MoveConstraint = null;
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ public API

        public void RegisterContentProvider(IDungeonContentProvider provider)
        {
            if (provider == null || _providers.Contains(provider)) return;
            _providers.Add(provider);
            if (CurrentFloor != null) provider.OnFloorLoaded(CurrentFloor);
        }

        public void UnregisterContentProvider(IDungeonContentProvider provider) => _providers.Remove(provider);

        /// <summary>Called by <see cref="PlayerController2D.TryInteract"/> for the gate, stairs and waystones.</summary>
        public void UseStation(HomesteadStation station)
        {
            if (station == null || IsTraveling) return;
            switch (station.stationKind)
            {
                case HomesteadStationKind.RuinsGate:
                    if (!InDungeon) Travel(EnterRuins);
                    break;
                case HomesteadStationKind.DungeonStairs:
                    if (Run.CanDescend) Travel(DescendNow);
                    break;
                case HomesteadStationKind.DungeonExit:
                    if (!InDungeon) break;
                    if (station == _bossExit && Run.CanTakeBossExit) Travel(LeaveBossCleared);
                    else Travel(LeaveVoluntary);
                    break;
            }
        }

        /// <summary>#22: the mini-boss's health reached zero.</summary>
        public bool ReportBossDefeated() => Boss != null && Boss.ReportDefeated();

        /// <summary>#22: the player was knocked out. The boss resets and the player wakes at home with everything kept.</summary>
        public void ReportPlayerDowned()
        {
            if (!InDungeon || IsTraveling) return;
            Boss?.ReportPlayerDowned();
            Travel(LeaveDowned);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Dev-only shortcut: wake and beat the mini-boss on floor 3 without the fight.</summary>
        public bool DevDefeatBoss()
        {
            if (Boss == null) return false;
            if (Boss.State == MiniBossState.Dormant) Boss.Tick(0f, playerInArena: true);
            return ReportBossDefeated();
        }
#endif

        // ------------------------------------------------------------------ travel

        private void EnterRuins()
        {
            int day = FrontierDayCycleManager.Instance != null ? FrontierDayCycleManager.Instance.CurrentDay : 1;
            if (!Run.Begin(day)) return;
            _root.SetActive(true);
            if (!SafeLoadFloor(Run.CurrentFloor)) DoLeave(DungeonExitReason.Voluntary);
        }

        private void DescendNow()
        {
            if (!Run.Descend()) return;
            FrontierGuildManager.Instance?.RecordObjectiveProgress(BountyObjectiveKind.DungeonClear, "floor_" + Run.CurrentFloor, 1);
            if (!SafeLoadFloor(Run.CurrentFloor)) DoLeave(DungeonExitReason.Voluntary);
        }

        private void LeaveVoluntary() => DoLeave(DungeonExitReason.Voluntary);
        private void LeaveBossCleared() => DoLeave(DungeonExitReason.BossCleared);
        private void LeaveDowned() => DoLeave(DungeonExitReason.Downed);

        private void HandleDayAdvanced(int day)
        {
            if (!InDungeon) return;
            // The sleep transition already covers the screen; leave without our own fade.
            if (_travelRoutine != null) { StopCoroutine(_travelRoutine); _travelRoutine = null; SetFade(0f); }
            DoLeave(DungeonExitReason.DayEnded);
        }

        private void Travel(Action action)
        {
            if (_travelRoutine != null) return;
            _travelRoutine = StartCoroutine(TravelRoutine(action));
        }

        private IEnumerator TravelRoutine(Action action)
        {
            SynthAudioManager.Instance?.PlayUiClick();
            yield return Ease.Tween(FadeSeconds, SetFade, Ease.Linear, unscaled: true);
            try
            {
                action();
            }
            catch (Exception e)
            {
                Debug.LogException(e);   // never strand the player behind a black screen
            }
            yield return null;
            yield return Ease.Tween(FadeSeconds, FadeOutStep, Ease.Linear, unscaled: true);
            SetFade(0f);
            _travelRoutine = null;
        }

        private void FadeOutStep(float t) => SetFade(1f - t);

        private void SetFade(float alpha)
        {
            if (_fade == null) BuildFade();
            _fade.color = new Color(0f, 0f, 0f, alpha);
            bool show = alpha > 0.001f;
            if (_fade.gameObject.activeSelf != show) _fade.gameObject.SetActive(show);
        }

        private bool SafeLoadFloor(int floor)
        {
            try
            {
                LoadFloor(floor);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return false;
            }
        }

        private void LoadFloor(int floorNumber)
        {
            UnloadContent();

            int seed = DungeonSeeds.ForFloor(Run.Day, floorNumber);
            DungeonFloorLayout layout = DungeonGenerator.Generate(_settings, floorNumber, seed);
            CurrentLayout = layout;
            PaintTiles(layout);

            var floor = new DungeonFloorContext(layout, DungeonOrigin, _root.transform);
            CurrentFloor = floor;

            // Waystone home at the arrival point; the player appears a step away from it.
            Place(_waystone, floor.CellToWorld(layout.Entry) + new Vector3(0f, 0.3f, 0f), true);
            Place(_stairs, floor.CellToWorld(layout.Exit), !layout.IsBossFloor);
            Place(_bossExit, floor.CellToWorld(layout.Exit) + new Vector3(0f, 0.3f, 0f), false);

            if (Boss != null) Boss.StateChanged -= HandleBossStateChanged;
            Boss = null;
            if (layout.IsBossFloor)
            {
                Boss = new MiniBossEncounter(MiniBossDef.MossbackWarden);
                Boss.StateChanged += HandleBossStateChanged;
                _bossShell.transform.position = floor.CellToWorld(layout.BossSpawn) + new Vector3(0f, 0.4f, 0f);
                _bossShell.gameObject.SetActive(true);
                _bossShell.SetEngaged(false);
            }
            else
            {
                _bossShell.gameObject.SetActive(false);
            }

            var player = PlayerController2D.Instance;
            if (player != null)
            {
                player.MoveConstraint = this;
                player.Teleport(SpawnPoint(floor));
            }
            ApplyCameraBounds(layout);

            for (int i = 0; i < _providers.Count; i++) _providers[i].OnFloorLoaded(floor);
            FloorLoaded?.Invoke(floor);
            FeelManager.Instance?.PlayMilestoneMoment(layout.IsBossFloor ? "RUINS · FLOOR 3 · THE SUNKEN HALL" : "FRONTIER RUINS · FLOOR " + floorNumber,
                FrontierPalette.FrontierTeal);
        }

        private void DoLeave(DungeonExitReason reason)
        {
            UnloadContent();
            DungeonRunResult result = Run.End(reason);
            DungeonAftermath aftermath = DungeonRules.Aftermath(reason);

            if (Boss != null) Boss.StateChanged -= HandleBossStateChanged;
            Boss = null;
            CurrentLayout = null;
            CurrentFloor = null;
            if (_floorMap != null) _floorMap.ClearAllTiles();
            if (_wallMap != null) _wallMap.ClearAllTiles();
            if (_root != null) _root.SetActive(false);

            var player = PlayerController2D.Instance;
            if (player != null)
            {
                if (ReferenceEquals(player.MoveConstraint, this)) player.MoveConstraint = null;
                player.Teleport(ReturnPosition(aftermath.ReturnSpot));
            }
            var rig = FrontierCameraRig.Instance;
            if (rig != null)
            {
                rig.ClearBoundsOverride();
                rig.SnapToTarget();
            }

            FeelManager.Instance?.PlayMilestoneMoment(aftermath.Banner, FrontierPalette.HearthGold);
            RunEnded?.Invoke(result);
        }

        private void UnloadContent()
        {
            if (CurrentFloor == null) return;
            for (int i = 0; i < _providers.Count; i++) _providers[i].OnFloorUnloaded(CurrentFloor);
        }

        private Vector3 SpawnPoint(DungeonFloorContext floor)
        {
            DungeonFloorLayout l = floor.Layout;
            Vector2Int e = l.Entry;
            // Two cells east/west/south of the waystone, so its prompt isn't the first thing under the thumb.
            Vector2Int[] offsets = { new Vector2Int(2, 0), new Vector2Int(-2, 0), new Vector2Int(0, -2), new Vector2Int(0, 2), new Vector2Int(1, -1) };
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector2Int c = e + offsets[i];
                if (l.IsFloor(c.x, c.y) && l.IsFloor(c.x - 1, c.y) && l.IsFloor(c.x + 1, c.y) && l.IsFloor(c.x, c.y - 1))
                    return floor.CellToWorld(c) - (Vector3)PlayerFeetOffset;
            }
            return floor.CellToWorld(e) - (Vector3)PlayerFeetOffset;
        }

        private Vector3 ReturnPosition(DungeonReturnSpot spot)
        {
            if (spot == DungeonReturnSpot.Homestead)
            {
                var stations = HomesteadStation.AllStations;
                for (int i = 0; i < stations.Count; i++)
                {
                    if (stations[i] != null && stations[i].stationKind == HomesteadStationKind.RestBed)
                        return stations[i].transform.position + new Vector3(1.4f, -0.9f, 0f);
                }
                return HomesteadFallback;
            }
            return RuinsGatePosition + new Vector3(-1.7f, -0.4f, 0f);
        }

        private void ApplyCameraBounds(DungeonFloorLayout layout)
        {
            var rig = FrontierCameraRig.Instance;
            if (rig == null) return;
            Camera cam = Camera.main;
            float halfH = cam != null && cam.orthographic ? cam.orthographicSize : 8.4375f;
            float halfW = halfH * (cam != null ? cam.aspect : 16f / 9f);
            DungeonCameraBounds.Axis(DungeonOrigin.x, layout.Width, halfW, out float minX, out float maxX);
            DungeonCameraBounds.Axis(DungeonOrigin.y, layout.Height, halfH, out float minY, out float maxY);
            rig.SetBoundsOverride(new Vector2(minX, minY), new Vector2(maxX, maxY));
            rig.SnapToTarget();
        }

        // ------------------------------------------------------------------ per frame

        private void Update()
        {
            if (Boss == null || CurrentFloor == null || IsTraveling) return;
            var loop = FrontierGameLoop.Instance;
            if (loop != null && (loop.State != RunState.Running || loop.ConnectionHold)) return;
            var player = PlayerController2D.Instance;
            if (player == null) return;

            Vector3 feet = player.transform.position + (Vector3)PlayerFeetOffset;
            bool inArena = CurrentLayout.BossArena.Contains(CurrentFloor.WorldToCell(feet));
            Boss.Tick(Time.deltaTime, inArena);
        }

        Vector2 IPlayerMoveConstraint.Constrain(Vector2 from, Vector2 to)
        {
            DungeonFloorLayout layout = CurrentLayout;
            if (layout == null) return to;
            Vector2 origin = DungeonOrigin;
            Vector2 local = from - origin + PlayerFeetOffset;
            Vector2 moved = DungeonGridCollision.Move(layout, local, to - from, PlayerHalfExtents);
            return moved - PlayerFeetOffset + origin;
        }

        private void HandleBossStateChanged(MiniBossState prev, MiniBossState next)
        {
            Vector3 bossPos = _bossShell != null ? _bossShell.transform.position : Vector3.zero;
            switch (next)
            {
                case MiniBossState.Engaged:
                    if (_bossShell != null) _bossShell.SetEngaged(true);
                    FeelManager.Instance?.PlayMilestoneMoment("THE " + MiniBossDef.MossbackWarden.DisplayName.ToUpperInvariant() + " STIRS", FrontierPalette.VeteranMoss);
                    break;
                case MiniBossState.Dormant:
                    if (_bossShell != null) _bossShell.SetEngaged(false);
                    break;
                case MiniBossState.Defeated:
                    if (Run.MarkBossDefeated())
                        FrontierGuildManager.Instance?.RecordObjectiveProgress(BountyObjectiveKind.DungeonClear, "boss_mossback", 1);
                    if (_bossShell != null) _bossShell.gameObject.SetActive(false);
                    if (_bossExit != null) _bossExit.gameObject.SetActive(true);
                    SynthAudioManager.Instance?.PlayMilestone();
                    FeelManager.Instance?.PlayMilestoneMoment("WARDEN SUBDUED! THE WAY OUT IS OPEN", FrontierPalette.HearthGold);
                    break;
            }
            if (CurrentFloor != null)
            {
                for (int i = 0; i < _providers.Count; i++) _providers[i].OnBossStateChanged(CurrentFloor, next, bossPos);
            }
            BossStateChanged?.Invoke(next);
        }

        // ------------------------------------------------------------------ world building (once per scene)

        private void ResolveMaterials()
        {
            var farm = FrontierFarmManager.Instance;
            _litMat = farm != null ? farm.spriteLitMaterial : null;
            _unlitMat = farm != null ? farm.spriteUnlitMaterial : null;
            if (_litMat == null)
            {
                var player = PlayerController2D.Instance;
                var sr = player != null ? player.GetComponentInChildren<SpriteRenderer>() : null;
                _litMat = sr != null ? sr.sharedMaterial : null;
            }
            if (_unlitMat == null) _unlitMat = _litMat;
        }

        private void BuildGate()
        {
            for (int i = 0; i < HomesteadStation.AllStations.Count; i++)
            {
                var s = HomesteadStation.AllStations[i];
                if (s != null && s.stationKind == HomesteadStationKind.RuinsGate) { _gate = s; return; }
            }
            _gate = CreateStation(null, "FrontierRuinsGate", PixelArtFactory.GetRuinsGateSprite(), HomesteadStationKind.RuinsGate,
                "RUINS", 2.1f, new Vector3(0f, 1.45f, 0f), sortingOrder: 9);
            _gate.transform.position = RuinsGatePosition;
            _gate.gameObject.SetActive(true);
        }

        private void BuildDungeonRoot()
        {
            _root = new GameObject("FrontierRuins");
            _root.SetActive(false);
            _root.transform.position = DungeonOrigin;
            var grid = _root.AddComponent<Grid>();
            grid.cellSize = Vector3.one;

            int w = _settings.Width, h = _settings.Height;

            // Dark underlay so the rock beyond the edge walls reads as solid, not as the camera background.
            var under = new GameObject("RuinsUnderlay");
            under.transform.SetParent(_root.transform, false);
            under.transform.localPosition = new Vector3(w * 0.5f, h * 0.5f, 0.1f);
            var usr = under.AddComponent<SpriteRenderer>();
            usr.sprite = PixelArtFactory.GetSolidUiSprite();
            usr.sharedMaterial = _litMat;
            usr.color = FrontierPalette.InkDark;
            usr.drawMode = SpriteDrawMode.Tiled;
            usr.size = new Vector2(w + 40f, h + 24f);
            usr.sortingOrder = -102;

            Sprite[] art = PixelArtFactory.GetRuinsTileSprites();
            _floorTiles = new Tile[3];
            for (int i = 0; i < 3; i++) _floorTiles[i] = MakeTile(art[i], Tile.ColliderType.None);
            _wallTop = MakeTile(art[3], Tile.ColliderType.Grid);
            _wallFace = MakeTile(art[4], Tile.ColliderType.Grid);
            _floorBlock = new TileBase[w * h];
            _wallBlock = new TileBase[w * h];

            _floorMap = MakeTilemap("Floor", -100, out _);
            _wallMap = MakeTilemap("Walls", -96, out GameObject wallGo);
            var body = wallGo.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            var tileCol = wallGo.AddComponent<TilemapCollider2D>();
            tileCol.compositeOperation = Collider2D.CompositeOperation.Merge;
            var composite = wallGo.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            composite.generationType = CompositeCollider2D.GenerationType.Synchronous;

            _waystone = CreateStation(_root.transform, "RuinsWaystone", PixelArtFactory.GetRuinsWaystoneSprite(), HomesteadStationKind.DungeonExit,
                "LEAVE", 1.6f, new Vector3(0f, 1.15f, 0f), sortingOrder: 9);
            _stairs = CreateStation(_root.transform, "RuinsStairs", PixelArtFactory.GetRuinsStairsSprite(), HomesteadStationKind.DungeonStairs,
                "DESCEND", 1.5f, new Vector3(0f, 0.95f, 0f), sortingOrder: -90);
            _bossExit = CreateStation(_root.transform, "RuinsWayOut", PixelArtFactory.GetRuinsWaystoneSprite(), HomesteadStationKind.DungeonExit,
                "EXIT", 1.6f, new Vector3(0f, 1.15f, 0f), sortingOrder: 9);

            var bossGo = new GameObject("MossbackWarden");
            bossGo.SetActive(false);
            bossGo.transform.SetParent(_root.transform, false);
            var bsr = bossGo.AddComponent<SpriteRenderer>();
            bsr.sprite = PixelArtFactory.GetMossbackWardenSprite();
            bsr.sharedMaterial = _litMat;
            bsr.sortingOrder = 20;
            _bossShell = bossGo.AddComponent<DungeonBossShell>();
            _bossShell.body = bsr;
        }

        private Tilemap MakeTilemap(string name, int sortingOrder, out GameObject go)
        {
            go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            var map = go.AddComponent<Tilemap>();
            var r = go.AddComponent<TilemapRenderer>();
            r.mode = TilemapRenderer.Mode.Chunk;   // one batched mesh per chunk; all tiles share one atlas texture
            r.sortingOrder = sortingOrder;
            r.sharedMaterial = _litMat;
            return map;
        }

        private static Tile MakeTile(Sprite sprite, Tile.ColliderType collider)
        {
            var t = ScriptableObject.CreateInstance<Tile>();
            t.sprite = sprite;
            t.colliderType = collider;
            t.name = sprite != null ? sprite.name : "ruins_tile";
            return t;
        }

        private void PaintTiles(DungeonFloorLayout layout)
        {
            int w = layout.Width, h = layout.Height;
            if (_floorBlock.Length != w * h) { _floorBlock = new TileBase[w * h]; _wallBlock = new TileBase[w * h]; }
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = x + y * w;
                if (layout.IsFloor(x, y))
                {
                    uint hash = unchecked((uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)layout.Seed);
                    int v = (int)(hash % 10u);
                    _floorBlock[i] = _floorTiles[v < 6 ? 0 : v < 9 ? 1 : 2];
                    _wallBlock[i] = null;
                }
                else
                {
                    _floorBlock[i] = null;
                    _wallBlock[i] = layout.IsEdgeWall(x, y) ? (layout.IsFloor(x, y - 1) ? _wallFace : _wallTop) : null;
                }
            }
            var bounds = new BoundsInt(0, 0, 0, w, h, 1);
            _floorMap.ClearAllTiles();
            _wallMap.ClearAllTiles();
            _floorMap.SetTilesBlock(bounds, _floorBlock);
            _wallMap.SetTilesBlock(bounds, _wallBlock);
        }

        /// <summary>Builds an interactable inactive, wires it, and returns it still inactive (activation runs Awake with the fields set).</summary>
        private HomesteadStation CreateStation(Transform parent, string name, Sprite sprite, HomesteadStationKind kind, string label,
            float radius, Vector3 promptOffset, int sortingOrder)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            if (parent != null) go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = _litMat;
            sr.sortingOrder = sortingOrder;

            var prompt = new GameObject("StationPrompt");
            prompt.transform.SetParent(go.transform, false);
            prompt.transform.localPosition = promptOffset;
            var psr = prompt.AddComponent<SpriteRenderer>();
            psr.sprite = PixelArtFactory.GetTalkBubbleSprite();
            psr.sharedMaterial = _unlitMat;
            psr.sortingOrder = 45;

            var st = go.AddComponent<HomesteadStation>();
            st.stationKind = kind;
            st.actionLabel = label;
            st.interactRadius = radius;
            st.promptIndicator = prompt.transform;
            return st;
        }

        private static void Place(HomesteadStation station, Vector3 position, bool active)
        {
            if (station == null) return;
            station.transform.position = position;
            if (station.gameObject.activeSelf != active) station.gameObject.SetActive(active);
        }

        private void BuildFade()
        {
            var canvasGo = new GameObject("RuinsTravelFade", typeof(Canvas));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;   // above the game UI, below the perf overlay
            var imgGo = new GameObject("Fade", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(canvasGo.transform, false);
            var rt = (RectTransform)imgGo.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _fade = imgGo.GetComponent<Image>();
            _fade.raycastTarget = true;   // swallow taps mid-travel
            _fade.color = new Color(0f, 0f, 0f, 0f);
            imgGo.SetActive(false);
        }
    }
}
