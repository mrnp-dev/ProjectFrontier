using System;
using System.Collections.Generic;
using ProjectFrontier.Combat;
using ProjectFrontier.Farm;
using ProjectFrontier.World;
using UnityEngine;

namespace ProjectFrontier
{
    /// <summary>
    /// Overworld side of pets (#23): the homestead pen (a <see cref="HomesteadStation"/>), the companion following the
    /// player through the homestead and village, and the daily forage dig spots it sniffs out. In the ruins the combat
    /// manager takes over (see FrontierCombatManager.Pet.cs) and this avatar hides.
    /// <para>Paths go through the shared budgeted nav queue (same as the NPC schedules) inside the village nav grid;
    /// the homestead meadow is open ground, so there the pet steers straight. Dig spots live in a spatial hash grid.
    /// No per-frame allocations.</para>
    /// </summary>
    public sealed class FrontierPetManager : MonoBehaviour
    {
        public static FrontierPetManager Instance { get; private set; }

        public static readonly Vector3 PenPosition = new Vector3(-22.4f, 4.1f, 0f);
        private static readonly Vector2 PenRestOffset = new Vector2(0.9f, -0.55f);
        private const string NavRequesterId = "pet_companion";
        private const int SpotsPerDay = 4;
        private const int DigLayer = 1;

        /// <summary>Candidate dig spots: homestead meadow edges and the village outskirts (clear of plots and buildings).</summary>
        private static readonly Vector2[] DigCandidates =
        {
            new Vector2(-23.2f, -2.0f), new Vector2(-16.8f, -4.6f), new Vector2(-20.0f, -4.7f), new Vector2(-14.6f, 0.8f),
            new Vector2(-23.0f, 0.4f), new Vector2(-17.0f, 2.8f), new Vector2(-10.5f, 0.5f), new Vector2(-9.8f, -2.8f),
            new Vector2(9.8f, -2.6f), new Vector2(10.2f, 3.2f), new Vector2(-3.5f, -2.0f), new Vector2(3.6f, -1.6f)
        };

        private FrontierFarmManager _farm;
        private GameObject _petGo;
        private PetAvatar _avatar;
        private string _builtSpecies;

        private readonly SpatialHashGrid _digGrid = new SpatialHashGrid(4f, 16, 32);
        private readonly GameObject[] _spotGo = new GameObject[SpotsPerDay];
        private readonly int[] _spotIdx = new int[SpotsPerDay];
        private readonly int[] _spotHandle = new int[SpotsPerDay];
        private int _spotCount;
        private int _spotsDay = int.MinValue;
        private bool _spotsShown;

        private readonly List<Vector2> _path = new List<Vector2>(48);
        private Action<bool> _onPath;
        private int _pathIndex;
        private bool _pathPending, _hasPath;
        private Vector2 _pathGoal;
        private float _sinceRequest = 99f;
        private int _digTarget = -1;
        private float _digTimer;
        private bool _wasOut;

        public bool PetVisible => _petGo != null && _petGo.activeSelf;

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
            new GameObject("FrontierPetManager").AddComponent<FrontierPetManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _onPath = HandlePathReady;
            for (int i = 0; i < SpotsPerDay; i++) _spotHandle[i] = -1;
        }

        private void Start()
        {
            _farm = FrontierFarmManager.Instance;
            EnsurePenStation();
        }

        private void OnDestroy()
        {
            FrontierDayCycleManager.Instance?.NavQueue?.Cancel(NavRequesterId);
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ pen

        private void EnsurePenStation()
        {
            var all = HomesteadStation.AllStations;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].stationKind == HomesteadStationKind.PetPen) return;

            Material lit = _farm != null ? _farm.spriteLitMaterial : null;
            Material unlit = _farm != null ? _farm.spriteUnlitMaterial : null;
            var go = new GameObject("PetPen");
            go.SetActive(false);
            go.transform.position = PenPosition;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArtFactory.GetPetPenSprite();
            sr.sortingOrder = 7;
            if (lit != null) sr.sharedMaterial = lit;
            var prompt = new GameObject("StationPrompt");
            prompt.transform.SetParent(go.transform, false);
            prompt.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            var psr = prompt.AddComponent<SpriteRenderer>();
            psr.sprite = PixelArtFactory.GetTalkBubbleSprite();
            psr.sortingOrder = 45;
            if (unlit != null) psr.sharedMaterial = unlit;
            var station = go.AddComponent<HomesteadStation>();
            station.stationKind = HomesteadStationKind.PetPen;
            station.actionLabel = "PEN";
            station.interactRadius = 1.9f;
            station.promptIndicator = prompt.transform;
            OffscreenCullable.Ensure(go, 1.4f, isStatic: true);
            go.SetActive(true);
        }

        // ------------------------------------------------------------------ per frame

        private void Update()
        {
            if (FrontierGameLoop.AtMenuStage) return;   // menu stage (#208)
            if (_farm == null) { _farm = FrontierFarmManager.Instance; if (_farm == null) return; }
            PetState pet = _farm.Pet;
            if (pet == null || !pet.HasPet) { SetPetActive(false); ShowSpots(false); return; }

            EnsureAvatar(pet.Species);
            var dungeon = FrontierDungeonManager.Instance;
            if (dungeon != null && dungeon.InDungeon) { SetPetActive(false); ShowSpots(false); return; }

            SetPetActive(true);
            int day = _farm.CurrentDay;
            if (day != _spotsDay) RollSpots(day);

            var player = PlayerController2D.Instance;
            bool out_ = pet.IsOutWithPlayer && player != null;
            ShowSpots(out_ && pet.FindsLeftToday(day) > 0);

            float dt = Time.deltaTime;
            _sinceRequest += dt;
            Vector2 pos = _petGo.transform.position;

            if (!out_)
            {
                // Hungry or told to stay: back to the pen for a nap.
                _wasOut = false;
                _digTarget = -1;
                MoveTowards(ref pos, (Vector2)PenPosition + PenRestOffset, pet.Species.MoveSpeed * 0.6f, dt, out _);
                _avatar.SetMood(pet.IsHungry ? PetAvatar.Mood.Sleepy : PetAvatar.Mood.Idle);
                _petGo.transform.position = pos;
                return;
            }

            Vector2 ppos = player.transform.position;
            if (!_wasOut)
            {
                // Just tamed / fed / called: hop to the player's side.
                _wasOut = true;
                if ((pos - ppos).sqrMagnitude > PetCompanion.WarpDistance * PetCompanion.WarpDistance) pos = ppos + new Vector2(-0.9f, -0.2f);
            }

            bool digKnown = false;
            float digDist = 999f;
            if (_spotsShown)
            {
                int h = _digTarget >= 0 && _digGrid.IsValid(_digTarget) ? _digTarget : _digGrid.QueryNearest(pos, pet.Species.ForageRadius, DigLayer);
                if (h >= 0) { _digTarget = h; digKnown = true; digDist = Vector2.Distance(pos, _digGrid.GetPosition(h)); }
            }
            PetOverworldAction act = PetCompanion.ChooseOverworld(Vector2.Distance(pos, ppos), digKnown, digDist, pet.FindsLeftToday(day) > 0);

            switch (act)
            {
                case PetOverworldAction.Warp:
                    pos = ppos + new Vector2(-0.9f, -0.2f);
                    CancelPath();
                    _avatar.SetMood(PetAvatar.Mood.Idle);
                    break;
                case PetOverworldAction.Idle:
                    _digTimer = 0f;
                    _avatar.SetMood(PetAvatar.Mood.Idle);
                    break;
                case PetOverworldAction.Follow:
                    _digTimer = 0f;
                    FollowPath(ref pos, ppos + new Vector2(-0.9f, -0.2f), pet.Species.MoveSpeed, dt);
                    _avatar.SetMood(PetAvatar.Mood.Walk);
                    break;
                case PetOverworldAction.GoToDig:
                    _digTimer = 0f;
                    MoveTowards(ref pos, _digGrid.GetPosition(_digTarget), pet.Species.MoveSpeed, dt, out _);
                    _avatar.SetMood(PetAvatar.Mood.Walk);
                    break;
                case PetOverworldAction.Dig:
                    _digTimer += dt;
                    _avatar.SetMood(PetAvatar.Mood.Dig);
                    if (_digTimer >= PetCompanion.DigSeconds) FinishDig(pet, day);
                    break;
            }
            _petGo.transform.position = pos;
        }

        private void FinishDig(PetState pet, int day)
        {
            _digTimer = 0f;
            int handle = _digTarget;
            _digTarget = -1;
            if (handle < 0 || !_digGrid.IsValid(handle)) return;
            int slot = _digGrid.GetPayload(handle);
            _digGrid.Remove(handle);
            if (slot >= 0 && slot < _spotCount)
            {
                _spotHandle[slot] = -1;
                if (_spotGo[slot] != null) _spotGo[slot].SetActive(false);
            }
            if (!pet.TryUseFind(day)) return;
            _farm.AddPetFind(PetForage.Roll(pet.Species.Role, day, slot >= 0 && slot < _spotCount ? _spotIdx[slot] : 0));
        }

        // ------------------------------------------------------------------ movement

        private void FollowPath(ref Vector2 pos, Vector2 goal, float speed, float dt)
        {
            var dayCycle = FrontierDayCycleManager.Instance;
            NavGrid2D nav = dayCycle != null ? dayCycle.NavGrid : null;
            bool inNav = nav != null && InNav(nav, pos) && InNav(nav, goal);
            if (!inNav)
            {
                CancelPath();
                MoveTowards(ref pos, goal, speed, dt, out _);
                return;
            }
            if (!_pathPending && PetCompanion.NeedsRepath(_pathGoal, goal, _hasPath, _sinceRequest))
            {
                _pathPending = true;
                _pathGoal = goal;
                _sinceRequest = 0f;
                dayCycle.RequestNpcPath(NavRequesterId, pos, goal, _path, _onPath);
            }
            if (!_hasPath || _pathIndex >= _path.Count)
            {
                MoveTowards(ref pos, goal, speed, dt, out _);
                return;
            }
            MoveTowards(ref pos, _path[_pathIndex], speed, dt, out bool arrived);
            if (arrived) _pathIndex++;
        }

        private void HandlePathReady(bool found)
        {
            _pathPending = false;
            _hasPath = found && _path.Count > 0;
            _pathIndex = 0;
        }

        private void CancelPath()
        {
            if (_pathPending) FrontierDayCycleManager.Instance?.NavQueue?.Cancel(NavRequesterId);
            _pathPending = false;
            _hasPath = false;
        }

        private static bool InNav(NavGrid2D nav, Vector2 p) =>
            p.x >= nav.Origin.x && p.y >= nav.Origin.y && p.x < nav.Origin.x + nav.Width * nav.CellSize && p.y < nav.Origin.y + nav.Height * nav.CellSize;

        private void MoveTowards(ref Vector2 pos, Vector2 target, float speed, float dt, out bool arrived)
        {
            Vector2 d = target - pos;
            float dist = d.magnitude;
            arrived = dist < 0.12f;
            if (arrived) return;
            float step = Mathf.Min(dist, speed * dt);
            pos += d / dist * step;
            if (Mathf.Abs(d.x) > 0.05f) _avatar.Face(d.x < 0f);
        }

        // ------------------------------------------------------------------ dig spots

        private void RollSpots(int day)
        {
            _spotsDay = day;
            _digGrid.Clear();
            _digTarget = -1;
            _spotCount = PetForage.PickSpots(day, DigCandidates.Length, SpotsPerDay, _spotIdx);
            Material lit = _farm != null ? _farm.spriteLitMaterial : null;
            for (int i = 0; i < SpotsPerDay; i++)
            {
                if (_spotGo[i] == null)
                {
                    var go = new GameObject("PetDigSpot_" + i);
                    go.SetActive(false);
                    go.transform.SetParent(transform, false);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = PixelArtFactory.GetDigSpotSprite();
                    sr.sortingOrder = 5;
                    if (lit != null) sr.sharedMaterial = lit;
                    OffscreenCullable.Ensure(go, 0.6f, isStatic: true);
                    _spotGo[i] = go;
                }
                _spotHandle[i] = -1;
                if (i < _spotCount)
                {
                    Vector2 p = DigCandidates[_spotIdx[i]];
                    _spotGo[i].transform.position = p;
                    _spotHandle[i] = _digGrid.Insert(p, DigLayer, i);
                }
            }
            _spotsShown = false;
            ApplySpotVisibility(false);
        }

        private void ShowSpots(bool show)
        {
            if (show == _spotsShown) return;
            _spotsShown = show;
            if (!show) _digTarget = -1;
            ApplySpotVisibility(show);
        }

        private void ApplySpotVisibility(bool show)
        {
            for (int i = 0; i < SpotsPerDay; i++)
                if (_spotGo[i] != null) _spotGo[i].SetActive(show && i < _spotCount && _spotHandle[i] >= 0);
        }

        // ------------------------------------------------------------------ avatar

        private void EnsureAvatar(PetSpeciesDef species)
        {
            if (_petGo != null && _builtSpecies == species.Id) return;
            if (_petGo == null)
            {
                _petGo = new GameObject("PetCompanion");
                _petGo.SetActive(false);
                _petGo.transform.SetParent(transform, false);
                _petGo.transform.position = (Vector2)PenPosition + PenRestOffset;
                var body = new GameObject("Body");
                body.transform.SetParent(_petGo.transform, false);
                body.transform.localPosition = new Vector3(0f, 0.3f, 0f);
                var sr = body.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 17;
                if (_farm != null && _farm.spriteLitMaterial != null) sr.sharedMaterial = _farm.spriteLitMaterial;
                _avatar = _petGo.AddComponent<PetAvatar>();
                _avatar.Init(sr);
                // Added last so its OnEnable sees PetAvatar as an IOffscreenAware listener (#56 note).
                OffscreenCullable.Ensure(_petGo, 0.8f, isStatic: false);
            }
            _avatar.SetSprite(PixelArtFactory.GetPetSprite(species.Id));
            _builtSpecies = species.Id;
        }

        private void SetPetActive(bool active)
        {
            if (_petGo == null || _petGo.activeSelf == active) return;
            if (!active) CancelPath();
            _petGo.SetActive(active);
        }
    }

    /// <summary>The pet's look: facing, a little hop when walking, a dig wiggle, a slow breathe when napping. Skips work off-screen.</summary>
    public sealed class PetAvatar : MonoBehaviour, IOffscreenAware
    {
        public enum Mood { Idle, Walk, Dig, Sleepy }

        private SpriteRenderer _body;
        private Transform _bodyT;
        private Mood _mood;
        private float _t;
        private bool _onScreen = true;

        public void Init(SpriteRenderer body)
        {
            _body = body;
            _bodyT = body.transform;
        }

        public void SetSprite(Sprite s) { if (_body != null) _body.sprite = s; }
        public void SetMood(Mood m) => _mood = m;
        public void Face(bool left) { if (_body != null) _body.flipX = left; }
        public void SetOnScreen(bool onScreen) => _onScreen = onScreen;

        private void Update()
        {
            if (FrontierGameLoop.AtMenuStage) return;   // menu stage (#208)
            if (!_onScreen || _bodyT == null) return;
            _t += Time.deltaTime;
            float y = 0.3f, x = 0f;
            switch (_mood)
            {
                case Mood.Walk: y += Mathf.Abs(Mathf.Sin(_t * 12f)) * 0.08f; break;
                case Mood.Dig: x = Mathf.Sin(_t * 30f) * 0.04f; y -= 0.03f; break;
                case Mood.Sleepy: y -= 0.02f + Mathf.Sin(_t * 2f) * 0.015f; break;
            }
            _bodyT.localPosition = new Vector3(x, y, 0f);
        }
    }
}
