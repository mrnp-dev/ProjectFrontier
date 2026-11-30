using System.Collections.Generic;
using ProjectFrontier.Combat;
using ProjectFrontier.Dungeon;
using ProjectFrontier.Farm;
using ProjectFrontier.Social;
using ProjectFrontier.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectFrontier
{
    /// <summary>
    /// Frontier Ruins combat (#22): the player's sword chain, dodge roll and salves; pooled enemies driven by utility AI,
    /// context steering and a spatial hash; loot drops and chests; the Mossback Warden fight; Lyra as an optional ally;
    /// and Bram's forge on the village side (<see cref="HomesteadStationKind.Forge"/>).
    /// <para>Cozy rules: every enemy attack is telegraphed, being knocked out only sends the player home through
    /// <see cref="FrontierDungeonManager.ReportPlayerDowned"/>, and everything picked up is already in the saved
    /// inventory, so nothing is ever lost.</para>
    /// <para>Budget: no Instantiate/Destroy during play (all pools are prewarmed on first load), no LINQ, no per-frame
    /// allocation, at most a quarter of the enemies think each frame, and no physics bodies (grid collision against the
    /// floor layout). No LLM calls. Self-bootstraps like the dungeon manager.</para>
    /// </summary>
    public sealed partial class FrontierCombatManager : MonoBehaviour, IDungeonContentProvider
    {
        private const int MaxEnemies = 12;
        private const int MaxProjectiles = 16;
        private const int MaxPickups = 24;
        private const int MaxChests = 4;
        private const int MaxSparks = 6;
        private const int BossPayload = 1000;
        private const int PlayerPayload = 2000;
        private const int AllyPayload = 2001;
        /// <summary>The player's pet (#23), also on the Ally layer; see FrontierCombatManager.Pet.cs.</summary>
        private const int PetPayload = 2002;
        private const float PlayerRadius = 0.32f;
        private const float PickupMagnetRadius = 1.7f;
        private const float PickupCollectRadius = 0.45f;
        private const float ChestOpenRadius = 0.95f;
        private const float ProjectileSpeed = 4.6f;
        private const float ProjectileLife = 2.4f;
        private const float ProjectileRadius = 0.22f;
        private const float GateToggleRadius = 3.2f;

        public static FrontierCombatManager Instance { get; private set; }

        /// <summary>#24/#37 hook: replace to drive ally behaviour from personality + morale.</summary>
        public static IAllyStanceSource AllyStanceSource { get; set; } = new DefaultAllyStance();

        public PlayerCombatState Player { get; private set; }
        public int ActiveEnemyCount => _activeCount;
        public bool LyraWanted { get; set; } = true;
        public bool LyraInParty => _lyra != null && _lyra.activeSelf;

        private readonly SpatialHashGrid _grid = new SpatialHashGrid(2f, 64, 128);
        private readonly ContextSteering _steering = new ContextSteering();
        private readonly HitstopClock _hitstop = new HitstopClock();
        private readonly int[] _query = new int[32];
        private readonly LootDrop[] _drops = new LootDrop[8];

        private FrontierDungeonManager _dungeon;
        private FrontierFarmManager _farm;
        private FrontierCombatHud _hud;
        private Material _mat;
        private Transform _poolRoot;
        private bool _built, _registered;
        private int _frame;
        private int _playerHandle = -1;

        // enemies
        private readonly EnemyAgent[] _agents = new EnemyAgent[MaxEnemies];
        private readonly EnemyAgent[] _active = new EnemyAgent[MaxEnemies];
        private int _activeCount;
        private PrewarmedPool<EnemyAgent> _enemyPool;

        // projectiles
        private sealed class Projectile
        {
            public Transform T;
            public Vector2 Pos, Vel;
            public float Life;
            public int Damage;
        }
        private readonly Projectile[] _projectiles = new Projectile[MaxProjectiles];
        private int _projectileCount;
        private PrewarmedPool<Projectile> _projectilePool;

        // pickups
        private sealed class Pickup
        {
            public Transform T;
            public SpriteRenderer R;
            public Vector2 Pos, Vel;
            public string ItemId;
            public int Count;
            public float Age;
            public int Handle = -1;
        }
        private readonly Pickup[] _pickups = new Pickup[MaxPickups];
        private int _pickupCount;
        private PrewarmedPool<Pickup> _pickupPool;

        // chests (positions from the layout's loot spawns)
        private readonly SpriteRenderer[] _chests = new SpriteRenderer[MaxChests];
        private readonly bool[] _chestOpen = new bool[MaxChests];
        private readonly int[] _chestHandle = new int[MaxChests];
        private int _chestCount;

        // fx
        private SpriteRenderer _slash, _slamRing;
        private float _slashTime;
        private readonly SpriteRenderer[] _sparks = new SpriteRenderer[MaxSparks];
        private readonly float[] _sparkTime = new float[MaxSparks];
        private int _sparkNext;

        // boss
        private readonly EnemyBrain _bossBrain = new EnemyBrain();
        private readonly WardenPattern _warden = new WardenPattern();
        private int _bossHandle = -1;
        private Vector2 _bossSpawn;
        private bool _bossFightLive;

        // Lyra
        private GameObject _lyra;
        private SpriteRenderer _lyraBody;
        private int _lyraHp, _lyraHandle = -1;
        private float _lyraAttackCd, _lyraFlash;
        private Vector2 _lyraKnock;
        private bool _lyraDownedThisRun;

        // player visuals
        private SpriteRenderer[] _playerRenderers;
        private Vector2 _dodgeDir;
        private Vector2 _playerKnock;

        // cached strings (TMP SetText formats; built once)
        private readonly Dictionary<string, string> _pickupFormats = new Dictionary<string, string>(12);
        private const string HealFormat = "+{0}";
        private static readonly Color DamageColor = new Color(1f, 0.96f, 0.82f, 1f);
        private static readonly Color CritColor = new Color(1f, 0.78f, 0.3f, 1f);
        private static readonly Color HurtColor = new Color(1f, 0.45f, 0.42f, 1f);
        private static readonly Color HealColor = new Color(0.55f, 1f, 0.6f, 1f);

        // ------------------------------------------------------------------ bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            AllyStanceSource = new DefaultAllyStance();
        }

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
            new GameObject("FrontierCombatManager").AddComponent<FrontierCombatManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Player = new PlayerCombatState(CombatMath.BaseMaxHp);
        }

        private void Start()
        {
            _farm = FrontierFarmManager.Instance;
            if (_farm != null)
            {
                _farm.PotionUsed += HandlePotionUsed;
                _farm.GearForged += HandleGearForged;
            }
            _hud = FrontierCombatHud.Build(FindFirstObjectByType<FrontierShellUI>());
            if (_hud != null && _hud.LyraToggle != null) _hud.LyraToggle.onClick.AddListener(ToggleLyra);
            EnsureForgeStation();
            TryRegister();
        }

        private void OnDestroy()
        {
            if (_farm != null)
            {
                _farm.PotionUsed -= HandlePotionUsed;
                _farm.GearForged -= HandleGearForged;
            }
            if (_dungeon != null)
            {
                _dungeon.UnregisterContentProvider(this);
                _dungeon.RunEnded -= HandleRunEnded;
            }
            if (Instance == this) Instance = null;
        }

        private void TryRegister()
        {
            if (_registered) return;
            _dungeon = FrontierDungeonManager.Instance;
            if (_dungeon == null) return;
            _registered = true;
            _dungeon.RunEnded += HandleRunEnded;
            _dungeon.RegisterContentProvider(this);
        }

        /// <summary>
        /// Bram's forge counter (#22), placed at runtime in front of the forge building (no scene edit). Kept more than
        /// Bram's talk radius away from his usual spot, because a nearby NPC's talk prompt wins over stations.
        /// </summary>
        public static readonly Vector3 ForgeStationPosition = new Vector3(-6.6f, -5.5f, 0f);

        private void EnsureForgeStation()
        {
            var all = HomesteadStation.AllStations;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].stationKind == HomesteadStationKind.Forge) return;
            }
            var go = new GameObject("BramForgeStation");
            go.SetActive(false);
            go.transform.position = ForgeStationPosition;
            var prompt = new GameObject("StationPrompt");
            prompt.transform.SetParent(go.transform, false);
            prompt.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            var psr = prompt.AddComponent<SpriteRenderer>();
            psr.sprite = PixelArtFactory.GetTalkBubbleSprite();
            psr.sortingOrder = 45;
            var farm = FrontierFarmManager.Instance;
            if (farm != null && farm.spriteUnlitMaterial != null) psr.sharedMaterial = farm.spriteUnlitMaterial;
            var station = go.AddComponent<HomesteadStation>();
            station.stationKind = HomesteadStationKind.Forge;
            station.actionLabel = "FORGE";
            station.interactRadius = 1.6f;
            station.promptIndicator = prompt.transform;
            go.SetActive(true);
        }

        // ------------------------------------------------------------------ IDungeonContentProvider

        public void OnFloorLoaded(DungeonFloorContext floor)
        {
            BuildPools();
            ClearFloorContent();
            if (_playerRenderers == null && PlayerController2D.Instance != null)
                _playerRenderers = PlayerController2D.Instance.GetComponentsInChildren<SpriteRenderer>(true);

            DungeonFloorLayout layout = floor.Layout;
            if (floor.FloorNumber == 1 || Player.IsDowned) Player.ResetFull(CombatMath.PlayerMaxHp(ArmorTier()));
            _hitstop.Reset();

            var player = PlayerController2D.Instance;
            if (player != null) _playerHandle = _grid.Insert(player.transform.position, CombatLayers.Player, PlayerPayload);

            var rng = new DungeonRng(DungeonSeeds.ForFloor(Run().Day, floor.FloorNumber) ^ 0x22C0B);
            for (int i = 0; i < layout.EnemySpawns.Count; i++)
            {
                EnemyDef def = EnemyRoster.PickForFloor(floor.FloorNumber, rng);
                SpawnEnemy(def, floor.CellToWorld(layout.EnemySpawns[i]), floor.FloorNumber);
            }
            for (int i = 0; i < layout.LootSpawns.Count && _chestCount < MaxChests; i++)
            {
                SpriteRenderer c = _chests[_chestCount];
                c.sprite = PixelArtFactory.GetRuinsChestSprite(false);
                c.transform.position = floor.CellToWorld(layout.LootSpawns[i]);
                c.gameObject.SetActive(true);
                _chestOpen[_chestCount] = false;
                _chestHandle[_chestCount] = _grid.Insert(c.transform.position, CombatLayers.Chest, _chestCount);
                _chestCount++;
            }

            _bossFightLive = false;
            if (layout.IsBossFloor && _dungeon.BossShell != null)
            {
                _bossSpawn = _dungeon.BossShell.transform.position;
                _bossBrain.Reset(EnemyRoster.MossbackWarden, FloorScaling.BossMultiplier, FloorScaling.BossMultiplier);
                _warden.Reset();
                _bossHandle = _grid.Insert(_bossSpawn, CombatLayers.Enemy, BossPayload);
            }

            if (floor.FloorNumber == 1) _lyraDownedThisRun = false;
            PlaceLyra(floor);
            PlacePet(floor);
            RefreshHud();
            _hud?.SetCombatVisible(true);
        }

        public void OnFloorUnloaded(DungeonFloorContext floor) => ClearFloorContent();

        public void OnBossStateChanged(DungeonFloorContext floor, MiniBossState state, Vector3 bossPosition)
        {
            switch (state)
            {
                case MiniBossState.Engaged:
                    _bossFightLive = true;
                    break;
                case MiniBossState.Dormant:
                    // Player left the arena (or was knocked out): the Warden settles back, fully rested. No penalty.
                    _bossFightLive = false;
                    _bossBrain.Reset(EnemyRoster.MossbackWarden, FloorScaling.BossMultiplier, FloorScaling.BossMultiplier);
                    _warden.Reset();
                    if (_dungeon.BossShell != null) _dungeon.BossShell.transform.position = _bossSpawn;
                    if (_bossHandle >= 0) _grid.Move(_bossHandle, _bossSpawn);
                    if (_slamRing != null) _slamRing.gameObject.SetActive(false);
                    break;
                case MiniBossState.Defeated:
                    _bossFightLive = false;
                    if (_bossHandle >= 0) { _grid.Remove(_bossHandle); _bossHandle = -1; }
                    if (_slamRing != null) _slamRing.gameObject.SetActive(false);
                    DropLoot(LootTables.MossbackWarden, bossPosition, 1.1f);
                    // Every remaining ruin creature calms down after the Warden falls.
                    for (int i = _activeCount - 1; i >= 0; i--) Despawn(_active[i], true);
                    break;
            }
        }

        private void HandleRunEnded(DungeonRunResult result)
        {
            ClearFloorContent();
            HideLyra();
            EndPetRun();
            // Knocked out or not, the player wakes with full HP, all loot and gear kept.
            Player.ResetFull(CombatMath.PlayerMaxHp(ArmorTier()));
            var player = PlayerController2D.Instance;
            if (player != null) player.ClearVelocityOverride();
            SetPlayerAlpha(1f);
            _hud?.SetCombatVisible(false);
            _farm?.SaveNow(forceCloud: true);
        }

        // ------------------------------------------------------------------ per frame

        private void Update()
        {
            if (!_registered) TryRegister();
            UpdateGateToggle();

            if (_dungeon == null || !_dungeon.InDungeon || _dungeon.CurrentFloor == null || _dungeon.IsTraveling) return;
            var player = PlayerController2D.Instance;
            if (player == null) return;
            var loop = FrontierGameLoop.Instance;
            bool paused = loop != null && (loop.State != RunState.Running || loop.ConnectionHold || loop.DialogueOpen)
                || FrontierFarmUI.IsAnyModalOpen || FrontierGuildUI.IsAnyModalOpen;
            if (paused)
            {
                player.ClearVelocityOverride();   // no sliding mid-dodge behind a menu
                return;
            }

            _frame++;
            float dt = _hitstop.Scale(Time.unscaledDeltaTime, Time.deltaTime);
            Vector2 ppos = player.transform.position;
            if (_playerHandle >= 0) _grid.Move(_playerHandle, ppos);

            Player.Tick(dt);
            HandlePlayerInput(player, ppos);
            UpdatePlayerMotion(player, dt);
            UpdateEnemies(ppos, dt);
            UpdateBoss(ppos, dt);
            UpdateLyra(ppos, dt);
            UpdatePet(ppos, dt);
            UpdateProjectiles(dt);
            UpdatePickups(ppos, dt);
            UpdateChests(ppos);
            UpdateFx(Time.deltaTime);
            RefreshHud();

            if (Player.IsDowned) _dungeon.ReportPlayerDowned();
        }

        // ------------------------------------------------------------------ player

        private void HandlePlayerInput(PlayerController2D player, Vector2 ppos)
        {
            var kb = Keyboard.current;
            // Multifunction button (#93): the context rule picks Attack / PickUp / UseTool; see AttackContext for the priority.
            AttackMode mode = ResolveAttackMode(ppos, out int pickupIndex);
            _hud?.SetAttackMode(mode);
            bool pressed = _hud != null && _hud.Attack.ConsumePress();
            bool held = _hud != null && _hud.Attack.Held && AttackContext.RepeatsWhileHeld(mode);
            if (pressed && mode == AttackMode.PickUp) { CollectPickupAt(pickupIndex, ppos); pressed = false; }
            // USE (selected toolbar tool, #96) has no tool effects yet, so it swings like Attack: a selected tool never leaves the button dead.
            bool attack = (pressed && (mode == AttackMode.Attack || mode == AttackMode.UseTool)) || held;
            bool dodge = _hud != null && _hud.Dodge.ConsumePress();
            if (_hud != null)
            {
                _hud.SetSkillCount(SkillBarRules.PlaceholderSkillCount(WeaponTier()));
                // Placeholder skills (#94): presses are consumed; the effects arrive with the skill data in iteration 3.
                for (int si = 0; si < _hud.SkillButtons.Length; si++) _hud.SkillButtons[si].ConsumePress();
            }
            bool potion = _hud != null && _hud.Potion.ConsumePress();
            if (kb != null)
            {
                attack |= kb.jKey.isPressed;
                dodge |= kb.kKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame;
                potion |= kb.qKey.wasPressedThisFrame;
            }

            if (potion) DrinkSalve();
            if (dodge && Player.TryDodge())
            {
                Vector2 dir = player.MoveInput.sqrMagnitude > 0.01f ? player.MoveInput.normalized : player.Facing;
                _dodgeDir = dir;
                SynthAudioManager.Instance?.PlayUiClick();
            }
            if (attack && Player.CanAttack) Swing(player, ppos);
        }

        private AttackMode ResolveAttackMode(Vector2 ppos, out int pickupIndex)
        {
            int near = _grid.QueryNearest(ppos, AttackContext.EngagedRange, CombatLayers.Enemy);
            float enemyDist = near >= 0 ? Vector2.Distance(_grid.GetPosition(near), ppos) : AttackContext.None;
            pickupIndex = -1;
            float best = AttackContext.None;
            for (int i = 0; i < _pickupCount; i++)
            {
                Pickup p = _pickups[i];
                if (p.Age <= 0.3f) continue;
                float d = Vector2.Distance(p.Pos, ppos);
                if (d < best) { best = d; pickupIndex = i; }
            }
            return AttackContext.Resolve(enemyDist, best, HeldToolUsable());
        }

        /// <summary>True when a toolbar tool is selected (#96). Single hook for the item model (#98 doc) later.</summary>
        private static bool HeldToolUsable()
        {
            var farm = FrontierFarmManager.Instance;
            return farm != null && farm.Inventory != null && farm.Inventory.Toolbar.HasSelection;
        }

        private void CollectPickupAt(int i, Vector2 ppos)
        {
            if (i < 0 || i >= _pickupCount) return;
            Pickup p = _pickups[i];
            Collect(p, ppos);
            _grid.Remove(p.Handle);
            p.Handle = -1;
            _pickupPool.Release(p);
            _pickups[i] = _pickups[_pickupCount - 1];
            _pickups[--_pickupCount] = null;
        }

        private void Swing(PlayerController2D player, Vector2 ppos)
        {
            int step = Player.TryAttack();
            if (step < 0) return;
            _farm?.SpendEnergy(EnergyAction.CombatSwing);   // small cost, never blocks (#69)

            // Aim assist: turn toward the nearest enemy in reach (touch-friendly).
            int near = _grid.QueryNearest(ppos, CombatMath.AimAssistRange, CombatLayers.Enemy);
            if (near >= 0) player.SetFacing(_grid.GetPosition(near) - ppos);
            Vector2 f = player.Facing;

            ShowSlash(ppos, f, step);
            SynthAudioManager.Instance?.PlaySwing();

            int damage = CombatMath.PlayerDamage(WeaponTier(), _farm != null ? _farm.GetCombatMightMultiplier() : 1f, step);
            int n = _grid.Query(ppos, CombatMath.AttackRange + 1.2f, CombatLayers.Enemy, _query);
            bool hitAny = false;
            for (int i = 0; i < n; i++)
            {
                int h = _query[i];
                // An earlier hit in this swing can free a handle (death) and loot can reuse it.
                if (!_grid.IsValid(h) || (_grid.GetLayer(h) & CombatLayers.Enemy) == 0) continue;
                Vector2 tp = _grid.GetPosition(h);
                int payload = _grid.GetPayload(h);
                if (payload == BossPayload)
                {
                    if (!_bossFightLive) continue;
                    if (!CombatMath.InSwing(ppos.x, ppos.y, f.x, f.y, tp.x, tp.y, EnemyRoster.MossbackWarden.Radius)) continue;
                    HitBoss(damage, step == 2, tp);
                    hitAny = true;
                    continue;
                }
                EnemyAgent a = payload >= 0 && payload < MaxEnemies ? _agents[payload] : null;
                if (a == null || !a.gameObject.activeSelf || a.Brain.IsDead) continue;
                if (!CombatMath.InSwing(ppos.x, ppos.y, f.x, f.y, tp.x, tp.y, a.Brain.Def.Radius)) continue;
                HitEnemy(a, damage, step == 2, tp - ppos);
                hitAny = true;
            }
            if (hitAny)
            {
                _hitstop.Trigger(step == 2 ? HitstopClock.HeavyHit : HitstopClock.LightHit);
                SynthAudioManager.Instance?.PlayHit();
            }
        }

        private void UpdatePlayerMotion(PlayerController2D player, float dt)
        {
            if (Player.IsDodging)
            {
                player.SetVelocityOverride(_dodgeDir * player.moveSpeed * PlayerCombatState.DodgeSpeedMultiplier);
                SetPlayerAlpha(0.55f);
                return;
            }
            if (Player.IsKnockedBack)
            {
                player.SetVelocityOverride(_playerKnock);
                return;
            }
            player.ClearVelocityOverride();
            // Mercy-frame blink.
            bool blink = Player.IsInvulnerable && !Player.IsDowned && (_frame / 4) % 2 == 0;
            SetPlayerAlpha(blink ? 0.4f : 1f);
        }

        private void HurtPlayer(int rawDamage, Vector2 from)
        {
            int dmg = CombatMath.DamageTaken(rawDamage, ArmorTier());
            int lost = Player.TakeHit(dmg);
            if (lost <= 0) return;
            var player = PlayerController2D.Instance;
            Vector2 ppos = player != null ? (Vector2)player.transform.position : from;
            Vector2 away = ppos - from;
            _playerKnock = (away.sqrMagnitude > 1e-4f ? away.normalized : Vector2.down) * 6f;
            _hud?.ShowNumber(ppos + new Vector2(0f, 0.6f), lost, HurtColor);
            SynthAudioManager.Instance?.PlayHurt();
            FeelManager.Instance?.Shake(0.12f);
            _hitstop.Trigger(HitstopClock.LightHit);
        }

        private void DrinkSalve()
        {
            if (_farm == null || _farm.Inventory == null) return;
            if (Player.Hp >= Player.MaxHp) return;
            if (_farm.Inventory.GetCount(ItemCatalog.PotionMoonmintSalve) <= 0) return;
            _farm.UsePotion(ItemCatalog.PotionMoonmintSalve, out _);   // heal arrives through PotionUsed
        }

        private void HandlePotionUsed(ItemDef item)
        {
            if (item == null || item.Buff != BuffKind.Heal) return;
            int healed = Player.Heal(Mathf.RoundToInt(item.BuffMagnitude));
            var player = PlayerController2D.Instance;
            if (healed > 0 && player != null) _hud?.Show((Vector2)player.transform.position + new Vector2(0f, 0.7f), HealFormat, healed, HealColor);
        }

        private void HandleGearForged(GearTierDef def)
        {
            if (def != null && def.Slot == GearSlot.Armor) Player.SetMaxHp(CombatMath.PlayerMaxHp(ArmorTier()));
        }

        private void SetPlayerAlpha(float a)
        {
            if (_playerRenderers == null) return;
            for (int i = 0; i < _playerRenderers.Length; i++)
            {
                SpriteRenderer r = _playerRenderers[i];
                if (r == null) continue;
                Color c = r.color;
                if (Mathf.Approximately(c.a, a)) continue;
                c.a = a;
                r.color = c;
            }
        }

        // ------------------------------------------------------------------ enemies

        private void SpawnEnemy(EnemyDef def, Vector2 pos, int floor)
        {
            EnemyAgent a = _enemyPool.Get();
            if (a == null) return;
            a.Brain.Reset(def, FloorScaling.ForFloor(floor), FloorScaling.ForFloor(floor));
            a.Home = pos;
            a.Velocity = a.Knock = Vector2.zero;
            a.FlashTime = 0f;
            a.WanderTimer = 0f;
            a.Phase = a.Index * 0.7f;
            a.Body.sprite = EnemySprite(def.Kind);
            a.Body.color = Color.white;
            a.transform.position = pos;
            a.Handle = _grid.Insert(pos, CombatLayers.Enemy, a.Index);
            _active[_activeCount++] = a;
            a.gameObject.SetActive(true);
        }

        private void Despawn(EnemyAgent a, bool poof)
        {
            if (a == null) return;
            if (poof) SpawnSpark(a.transform.position);
            if (a.Handle >= 0) { _grid.Remove(a.Handle); a.Handle = -1; }
            for (int i = 0; i < _activeCount; i++)
            {
                if (_active[i] != a) continue;
                _active[i] = _active[_activeCount - 1];
                _active[--_activeCount] = null;
                break;
            }
            _enemyPool.Release(a);
        }

        private void HitEnemy(EnemyAgent a, int damage, bool heavy, Vector2 dir)
        {
            EnemyEvent e = a.Brain.TakeHit(damage);
            Vector2 at = a.transform.position;
            _hud?.ShowNumber(at + new Vector2(0f, 0.55f), damage, heavy ? CritColor : DamageColor);
            SpawnSpark(at);
            a.FlashTime = 0.1f;
            float push = (heavy ? 7f : 4.5f) * (1f - a.Brain.Def.KnockbackResist);
            a.Knock = (dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector2.up) * push;
            if ((e & EnemyEvent.Died) == 0) return;
            DropLoot(LootTables.Get(a.Brain.Def.LootTableId), at, 0.5f);
            Despawn(a, true);
        }

        private void UpdateEnemies(Vector2 ppos, float dt)
        {
            DungeonFloorContext floor = _dungeon.CurrentFloor;
            DungeonFloorLayout layout = floor.Layout;
            Vector2 origin = floor.Origin;

            for (int i = _activeCount - 1; i >= 0; i--)
            {
                EnemyAgent a = _active[i];
                EnemyDef def = a.Brain.Def;
                Vector2 pos = a.transform.position;

                // Senses: nearest friendly (player or Lyra) in aggro range.
                int target = _grid.QueryNearest(pos, def.AggroRange, CombatLayers.Friendly);
                Vector2 tpos = target >= 0 ? _grid.GetPosition(target) : ppos;
                float tdist = target >= 0 ? Vector2.Distance(pos, tpos) : 999f;
                var senses = new EnemySenses(target >= 0, tdist, Vector2.Distance(pos, a.Home));

                if (a.OnScreen && StaggeredScheduler.ShouldThink(a.Index, _frame)) a.Brain.Think(senses);
                else if (!a.OnScreen && StaggeredScheduler.ShouldThink(a.Index, _frame, 16)) a.Brain.Think(senses);

                EnemyAction before = a.Brain.Action;
                EnemyEvent ev = a.Brain.Tick(dt);
                if ((ev & EnemyEvent.StrikeBegan) != 0) BeginStrike(a, pos, tpos);
                if (before == EnemyAction.Idle && a.Brain.Action == EnemyAction.Idle && a.Brain.AttackReady && target >= 0 && tdist <= def.AttackRange)
                    a.Brain.Think(senses);   // react the same frame an attack becomes possible

                Vector2 desired = DesiredVelocity(a, pos, tpos, layout, origin, dt);
                a.Velocity = Vector2.MoveTowards(a.Velocity, desired, dt * 18f);
                Vector2 delta = (a.Velocity + a.Knock) * dt;
                a.Knock = Vector2.MoveTowards(a.Knock, Vector2.zero, dt * 30f);

                if (delta.sqrMagnitude > 1e-8f)
                {
                    Vector2 he = new Vector2(def.Radius * 0.7f, def.Radius * 0.45f);
                    Vector2 moved = DungeonGridCollision.Move(layout, pos - origin, delta, he) + origin;
                    if (a.Brain.Action == EnemyAction.Strike && (moved - pos).sqrMagnitude < delta.sqrMagnitude * 0.25f)
                        a.StrikeDir = Vector2.zero;   // a charge stops at the wall
                    pos = moved;
                    a.transform.position = pos;
                    _grid.Move(a.Handle, pos);
                }

                // Contact damage only while striking, once per strike.
                if (a.Brain.Action == EnemyAction.Strike && !a.StrikeHit && def.Style != EnemyAttackStyle.Ranged)
                    StrikeContact(a, pos, def);

                if (a.OnScreen) AnimateEnemy(a, dt);
            }
        }

        private void BeginStrike(EnemyAgent a, Vector2 pos, Vector2 tpos)
        {
            Vector2 dir = tpos - pos;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector2.right;
            a.StrikeDir = dir;
            a.StrikeHit = false;
            if (a.Brain.Def.Style == EnemyAttackStyle.Ranged) FireProjectile(pos + dir * 0.4f, dir, a.Brain.Damage);
        }

        private void StrikeContact(EnemyAgent a, Vector2 pos, EnemyDef def)
        {
            float reach = def.Radius + PlayerRadius + (def.Style == EnemyAttackStyle.Melee ? 0.35f : 0.1f);
            int n = _grid.Query(pos, reach, CombatLayers.Friendly, _query);
            for (int i = 0; i < n; i++)
            {
                int payload = _grid.GetPayload(_query[i]);
                if (payload == PlayerPayload) HurtPlayer(a.Brain.Damage, pos);
                else if (payload == AllyPayload) HurtLyra(a.Brain.Damage, pos);
                else if (payload == PetPayload) HurtPet(a.Brain.Damage, pos);
                a.StrikeHit = true;
            }
        }

        private Vector2 DesiredVelocity(EnemyAgent a, Vector2 pos, Vector2 tpos, DungeonFloorLayout layout, Vector2 origin, float dt)
        {
            EnemyDef def = a.Brain.Def;
            switch (a.Brain.Action)
            {
                case EnemyAction.Strike:
                    if (def.Style == EnemyAttackStyle.Melee) return a.StrikeDir * def.MoveSpeed * 3.2f;
                    if (def.Style == EnemyAttackStyle.Charge) return a.StrikeDir * def.MoveSpeed * 5.5f;
                    return Vector2.zero;
                case EnemyAction.Windup:
                case EnemyAction.Recover:
                case EnemyAction.Stagger:
                case EnemyAction.Idle:
                    return Vector2.zero;
            }
            if (!a.OnScreen && a.Brain.Action != EnemyAction.Return) return Vector2.zero;

            _steering.Clear();
            float speed = def.MoveSpeed;
            switch (a.Brain.Action)
            {
                case EnemyAction.Chase:
                    _steering.AddInterest(tpos - pos, 1f);
                    break;
                case EnemyAction.Kite:
                    _steering.AddInterest(pos - tpos, 1f);
                    break;
                case EnemyAction.Return:
                    _steering.AddInterest(a.Home - pos, 1f);
                    speed *= 1.3f;
                    break;
                case EnemyAction.Wander:
                    a.WanderTimer -= dt;
                    if (a.WanderTimer <= 0f)
                    {
                        float ang = (a.Index * 2.39996f + _frame * 0.013f) % (Mathf.PI * 2f);
                        a.WanderDir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                        if (Vector2.Distance(pos, a.Home) > 2.5f) a.WanderDir = (a.Home - pos).normalized;
                        a.WanderTimer = 1.4f + (a.Index % 3) * 0.5f;
                    }
                    _steering.AddInterest(a.WanderDir, 0.6f);
                    speed *= 0.45f;
                    break;
            }
            // Spread out: other enemies close by are danger.
            int n = _grid.Query(pos, def.Radius * 2.6f, CombatLayers.Enemy, _query);
            for (int i = 0; i < n; i++)
            {
                if (_query[i] == a.Handle) continue;
                Vector2 d = _grid.GetPosition(_query[i]) - pos;
                _steering.AddDanger(d, 0.7f);
            }
            _steering.AddWallDanger(layout, pos - origin, 0.9f, def.Radius * 0.6f);
            return _steering.Resolve() * speed;
        }

        private void AnimateEnemy(EnemyAgent a, float dt)
        {
            a.Phase += dt * (a.Velocity.sqrMagnitude > 0.05f ? 11f : 3f);
            float bob = Mathf.Sin(a.Phase) * 0.04f;
            float squash = a.Brain.Action == EnemyAction.Windup ? a.Brain.WindupProgress * 0.18f : 0f;
            a.Visual.localScale = new Vector3(1f + squash, 1f - squash + bob, 1f);
            if (Mathf.Abs(a.Velocity.x) > 0.05f) a.Body.flipX = a.Velocity.x < 0f;

            Color c = Color.white;
            if (a.FlashTime > 0f) { a.FlashTime -= dt; c = HurtColor; }
            else if (a.Brain.Action == EnemyAction.Windup && (_frame / 3) % 2 == 0) c = new Color(1f, 1f, 0.55f, 1f);   // telegraph blink
            a.Body.color = c;
        }

        // ------------------------------------------------------------------ boss

        private void UpdateBoss(Vector2 ppos, float dt)
        {
            DungeonBossShell shell = _dungeon.BossShell;
            bool show = _bossFightLive && shell != null && shell.gameObject.activeSelf;
            _hud?.SetBoss(show, MiniBossDef.MossbackWarden.DisplayName.ToUpperInvariant(), _bossBrain.HpFraction);
            if (!show) return;

            Vector2 bpos = shell.transform.position;
            float dist = Vector2.Distance(bpos, ppos);
            WardenEvent ev = _warden.Tick(dt, dist, _bossBrain.HpFraction);
            shell.Telegraph = _warden.WindupProgress;

            if (_warden.IsWalking && dist > 1.4f)
            {
                DungeonFloorContext floor = _dungeon.CurrentFloor;
                Vector2 dir = (ppos - bpos).normalized;
                float speed = EnemyRoster.MossbackWarden.MoveSpeed * (_warden.Enraged ? 1.25f : 1f);
                Vector2 he = new Vector2(0.7f, 0.4f);
                bpos = DungeonGridCollision.Move(floor.Layout, bpos - (Vector2)floor.Origin, dir * speed * dt, he) + (Vector2)floor.Origin;
                shell.transform.position = bpos;
                if (shell.body != null && Mathf.Abs(dir.x) > 0.1f) shell.body.flipX = dir.x < 0f;
            }
            if (_bossHandle >= 0) _grid.Move(_bossHandle, bpos);

            // Slam telegraph ring grows during the wind-up.
            bool ring = _warden.Move == WardenMove.SlamWindup;
            if (_slamRing.gameObject.activeSelf != ring) _slamRing.gameObject.SetActive(ring);
            if (ring)
            {
                _slamRing.transform.position = bpos + new Vector2(0f, -0.3f);
                float s = WardenPattern.SlamRadius * 2f * Mathf.Lerp(0.35f, 1f, _warden.WindupProgress);
                _slamRing.transform.localScale = new Vector3(s / 2f, s / 2f * 0.62f, 1f);
                _slamRing.color = new Color(1f, 0.45f, 0.3f, Mathf.Lerp(0.3f, 0.85f, _warden.WindupProgress));
            }

            if (ev == WardenEvent.SlamLanded)
            {
                FeelManager.Instance?.Shake(0.25f);
                SpawnSpark(bpos + new Vector2(0f, -0.4f));
                int n = _grid.Query(bpos, WardenPattern.SlamRadius, CombatLayers.Friendly, _query);
                for (int i = 0; i < n; i++)
                {
                    int p = _grid.GetPayload(_query[i]);
                    if (p == PlayerPayload) HurtPlayer(_bossBrain.Damage, bpos);
                    else if (p == AllyPayload) HurtLyra(_bossBrain.Damage, bpos);
                    else if (p == PetPayload) HurtPet(_bossBrain.Damage, bpos);
                }
            }
            else if (ev == WardenEvent.VolleyFired)
            {
                Vector2 aim = (ppos - bpos).normalized;
                float baseAng = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
                int count = _warden.CurrentVolleyCount;
                int volleyDmg = FloorScaling.Scale(10, FloorScaling.BossMultiplier);
                for (int i = 0; i < count; i++)
                {
                    float ang = (baseAng + _warden.VolleyAngle(i)) * Mathf.Deg2Rad;
                    var d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    FireProjectile(bpos + d * 0.9f, d, volleyDmg);
                }
            }
        }

        private void HitBoss(int damage, bool heavy, Vector2 at)
        {
            EnemyEvent e = _bossBrain.TakeHit(damage);
            _hud?.ShowNumber(at + new Vector2(0f, 1.1f), damage, heavy ? CritColor : DamageColor);
            SpawnSpark(at);
            DungeonBossShell shell = _dungeon.BossShell;
            if (shell != null) shell.Flash();
            if ((e & EnemyEvent.Died) != 0) _dungeon.ReportBossDefeated();
        }

        // ------------------------------------------------------------------ Lyra

        private void UpdateGateToggle()
        {
            if (_hud == null) return;
            bool show = false;
            if (_dungeon != null && !_dungeon.InDungeon && LyraEligible())
            {
                var player = PlayerController2D.Instance;
                show = player != null && Vector2.Distance(player.transform.position, FrontierDungeonManager.RuinsGatePosition) < GateToggleRadius;
            }
            _hud.SetLyraToggle(show, LyraWanted);
        }

        private void ToggleLyra() => LyraWanted = !LyraWanted;

        private static bool LyraEligible()
        {
            var social = FrontierSocialManager.Instance;
            return social != null && AllyEligibility.CanJoin(social.Get(AllyEligibility.LyraId).State);
        }

        private void PlaceLyra(DungeonFloorContext floor)
        {
            if (!LyraWanted || _lyraDownedThisRun || !LyraEligible()) { HideLyra(); return; }
            if (_lyra == null) BuildLyra();
            if (floor.FloorNumber == 1 || !_lyra.activeSelf) _lyraHp = AllyStats.LyraMaxHp;
            var player = PlayerController2D.Instance;
            Vector2 p = player != null ? (Vector2)player.transform.position + new Vector2(-1f, 0f) : (Vector2)floor.CellToWorld(floor.Layout.Entry);
            _lyra.transform.position = p;
            _lyraKnock = Vector2.zero;
            _lyraHandle = _grid.Insert(p, CombatLayers.Ally, AllyPayload);
            _lyra.SetActive(true);
        }

        private void HideLyra()
        {
            if (_lyra != null) _lyra.SetActive(false);
            if (_lyraHandle >= 0 && _grid.IsValid(_lyraHandle)) _grid.Remove(_lyraHandle);
            _lyraHandle = -1;
        }

        private void UpdateLyra(Vector2 ppos, float dt)
        {
            if (_lyra == null || !_lyra.activeSelf) return;
            _lyraAttackCd = Mathf.Max(0f, _lyraAttackCd - dt);
            Vector2 pos = _lyra.transform.position;
            int enemy = _grid.QueryNearest(pos, 9f, CombatLayers.Enemy);
            Vector2 epos = enemy >= 0 ? _grid.GetPosition(enemy) : pos;
            bool enemyOk = enemy >= 0 && (_grid.GetPayload(enemy) != BossPayload || _bossFightLive);
            var senses = new AllySenses(Vector2.Distance(pos, ppos), enemyOk, Vector2.Distance(pos, epos), Vector2.Distance(epos, ppos), _lyraAttackCd <= 0f);
            AllyStance stance = AllyStanceSource != null ? AllyStanceSource.GetStance(AllyEligibility.LyraId, (float)_lyraHp / AllyStats.LyraMaxHp) : AllyStance.Fight;
            AllyAction act = AllyBrain.Choose(stance, senses);

            Vector2 goal = pos;
            switch (act)
            {
                case AllyAction.Follow: goal = ppos + new Vector2(-1.1f, 0.2f); break;
                case AllyAction.Engage: goal = epos; break;
                case AllyAction.Retreat: goal = pos + (pos - epos); break;
                case AllyAction.Attack:
                    _lyraAttackCd = AllyStats.LyraAttackCooldown;
                    int payload = _grid.GetPayload(enemy);
                    if (payload == BossPayload) HitBoss(AllyStats.LyraDamage, false, epos);
                    else if (payload >= 0 && payload < MaxEnemies && _agents[payload].gameObject.activeSelf)
                        HitEnemy(_agents[payload], AllyStats.LyraDamage, false, epos - pos);
                    SynthAudioManager.Instance?.PlaySwing();
                    break;
            }

            Vector2 v = Vector2.zero;
            if ((goal - pos).sqrMagnitude > 0.04f)
            {
                DungeonFloorContext floor = _dungeon.CurrentFloor;
                _steering.Clear();
                _steering.AddInterest(goal - pos, 1f);
                _steering.AddWallDanger(floor.Layout, pos - (Vector2)floor.Origin, 0.8f, 0.25f);
                v = _steering.Resolve() * AllyStats.LyraMoveSpeed;
                if (act == AllyAction.Follow && senses.DistanceToPlayer > AllyBrain.CatchUpDistance) v *= 1.4f;
            }
            Vector2 delta = (v + _lyraKnock) * dt;
            _lyraKnock = Vector2.MoveTowards(_lyraKnock, Vector2.zero, dt * 30f);
            if (delta.sqrMagnitude > 1e-8f)
            {
                DungeonFloorContext floor = _dungeon.CurrentFloor;
                pos = DungeonGridCollision.Move(floor.Layout, pos - (Vector2)floor.Origin, delta, new Vector2(0.22f, 0.14f)) + (Vector2)floor.Origin;
                _lyra.transform.position = pos;
                if (Mathf.Abs(v.x) > 0.05f) _lyraBody.flipX = v.x < 0f;
            }
            // Never lost: if she ends up stuck far behind, she catches up beside the player.
            if (Vector2.Distance(pos, ppos) > 14f) { pos = ppos + new Vector2(-0.8f, 0f); _lyra.transform.position = pos; }
            _grid.Move(_lyraHandle, pos);

            if (_lyraFlash > 0f) { _lyraFlash -= dt; _lyraBody.color = HurtColor; }
            else _lyraBody.color = Color.white;
        }

        private void HurtLyra(int rawDamage, Vector2 from)
        {
            if (_lyra == null || !_lyra.activeSelf) return;
            _lyraHp -= Mathf.Max(1, rawDamage - 2);
            _lyraFlash = 0.12f;
            Vector2 pos = _lyra.transform.position;
            Vector2 away = pos - from;
            _lyraKnock = (away.sqrMagnitude > 1e-4f ? away.normalized : Vector2.down) * 5f;
            if (_lyraHp > 0) return;
            // She's fine, she just heads back to town for the rest of this run.
            _lyraDownedThisRun = true;
            SpawnSpark(pos);
            HideLyra();
            FeelManager.Instance?.PlayMilestoneMoment("LYRA HEADS BACK TO TOWN TO PATCH UP", FrontierPalette.RivalViolet);
        }

        private void BuildLyra()
        {
            _lyra = new GameObject("LyraAlly");
            _lyra.SetActive(false);
            _lyra.transform.SetParent(PoolRoot(), false);
            var body = new GameObject("Body");
            body.transform.SetParent(_lyra.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            _lyraBody = body.AddComponent<SpriteRenderer>();
            _lyraBody.sprite = PixelArtFactory.GetCharacterBodySprite("lyra_ally", FrontierPalette.RivalViolet, FrontierPalette.InkDark);
            _lyraBody.sortingOrder = 18;
            var head = new GameObject("Head");
            head.transform.SetParent(body.transform, false);
            head.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            var hr = head.AddComponent<SpriteRenderer>();
            hr.sprite = PixelArtFactory.GetCharacterHeadSprite("lyra_ally", FrontierPalette.PlatinumHair, FrontierPalette.RivalViolet);
            hr.sortingOrder = 19;
            if (Mat() != null) { _lyraBody.sharedMaterial = Mat(); hr.sharedMaterial = Mat(); }
        }

        // ------------------------------------------------------------------ projectiles

        private void FireProjectile(Vector2 pos, Vector2 dir, int damage)
        {
            if (_projectileCount >= MaxProjectiles) return;
            Projectile p = _projectilePool.Get();
            if (p == null) return;
            p.Pos = pos;
            p.Vel = dir * ProjectileSpeed;
            p.Life = ProjectileLife;
            p.Damage = damage;
            p.T.position = pos;
            _projectiles[_projectileCount++] = p;
        }

        private void UpdateProjectiles(float dt)
        {
            if (_projectileCount == 0) return;
            DungeonFloorContext floor = _dungeon.CurrentFloor;
            for (int i = _projectileCount - 1; i >= 0; i--)
            {
                Projectile p = _projectiles[i];
                p.Life -= dt;
                p.Pos += p.Vel * dt;
                p.T.position = p.Pos;
                Vector2Int cell = floor.WorldToCell(p.Pos);
                bool dead = p.Life <= 0f || !floor.Layout.IsFloor(cell.x, cell.y);
                if (!dead)
                {
                    int n = _grid.Query(p.Pos, ProjectileRadius + PlayerRadius, CombatLayers.Friendly, _query);
                    for (int k = 0; k < n && !dead; k++)
                    {
                        int payload = _grid.GetPayload(_query[k]);
                        if (payload == PlayerPayload) { if (Player.IsInvulnerable) continue; HurtPlayer(p.Damage, p.Pos - p.Vel); }
                        else if (payload == AllyPayload) HurtLyra(p.Damage, p.Pos - p.Vel);
                        else if (payload == PetPayload) HurtPet(p.Damage, p.Pos - p.Vel);
                        dead = true;
                    }
                }
                if (!dead) continue;
                _projectilePool.Release(p);
                _projectiles[i] = _projectiles[_projectileCount - 1];
                _projectiles[--_projectileCount] = null;
            }
        }

        // ------------------------------------------------------------------ loot

        private void DropLoot(LootTable table, Vector2 at, float spread)
        {
            if (table == null) return;
            var rng = new DungeonRng(unchecked(_frame * 7919 + (int)(at.x * 31f) + (int)(at.y * 17f)));
            int n = table.Roll(rng, _drops);
            for (int i = 0; i < n; i++)
            {
                if (_pickupCount >= MaxPickups) break;
                Pickup p = _pickupPool.Get();
                if (p == null) break;
                float ang = (i + 0.5f) / n * Mathf.PI * 2f + rng.Range(0, 100) * 0.01f;
                p.ItemId = _drops[i].ItemId;
                p.Count = _drops[i].Count;
                p.Pos = at;
                p.Vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (2.2f + spread * 2f);
                p.Age = 0f;
                p.R.sprite = PixelArtFactory.GetLootIconSprite(p.ItemId);
                p.T.position = at;
                p.Handle = _grid.Insert(at, CombatLayers.Loot, _pickupCount);
                _pickups[_pickupCount++] = p;
            }
        }

        private void UpdatePickups(Vector2 ppos, float dt)
        {
            DungeonFloorContext floor = _dungeon.CurrentFloor;
            for (int i = _pickupCount - 1; i >= 0; i--)
            {
                Pickup p = _pickups[i];
                p.Age += dt;
                Vector2 toPlayer = ppos - p.Pos;
                float d = toPlayer.magnitude;
                if (p.Age > 0.35f && d < PickupMagnetRadius)
                    p.Vel = Vector2.MoveTowards(p.Vel, toPlayer / Mathf.Max(0.01f, d) * 7f, dt * 40f);
                else
                    p.Vel = Vector2.MoveTowards(p.Vel, Vector2.zero, dt * 9f);
                Vector2 next = p.Pos + p.Vel * dt;
                Vector2Int cell = floor.WorldToCell(next);
                if (floor.Layout.IsFloor(cell.x, cell.y)) p.Pos = next; else p.Vel = Vector2.zero;
                float hop = p.Age < 0.35f ? Mathf.Sin(p.Age / 0.35f * Mathf.PI) * 0.35f : Mathf.Sin(p.Age * 4f) * 0.04f;
                p.T.position = p.Pos + new Vector2(0f, hop);
                _grid.Move(p.Handle, p.Pos);

                if (p.Age > 0.3f && d < PickupCollectRadius)
                {
                    Collect(p, ppos);
                    _grid.Remove(p.Handle);
                    p.Handle = -1;
                    _pickupPool.Release(p);
                    _pickups[i] = _pickups[_pickupCount - 1];
                    _pickups[--_pickupCount] = null;
                }
            }
        }

        private void Collect(Pickup p, Vector2 ppos)
        {
            InventoryState inv = _farm != null ? _farm.Inventory : null;
            if (inv == null) return;
            // Straight into the saved inventory: leaving the ruins any way at all keeps it.
            if (p.ItemId == LootTables.GoldId) inv.AddGold(p.Count);
            else inv.AddItem(p.ItemId, p.Count);
            SynthAudioManager.Instance?.PlayPickup();
            _hud?.Show(ppos + new Vector2(0f, 0.8f), PickupFormat(p.ItemId), p.Count, FrontierPalette.HearthGold);
        }

        private string PickupFormat(string itemId)
        {
            if (_pickupFormats.TryGetValue(itemId, out string f)) return f;
            ItemDef def = ItemCatalog.GetItem(itemId);
            f = "+{0} " + (itemId == LootTables.GoldId ? "GOLD" : def != null ? def.DisplayName.ToUpperInvariant() : itemId);
            _pickupFormats[itemId] = f;
            return f;
        }

        private void UpdateChests(Vector2 ppos)
        {
            int n = _grid.Query(ppos, ChestOpenRadius, CombatLayers.Chest, _query);
            for (int i = 0; i < n; i++)
            {
                int idx = _grid.GetPayload(_query[i]);
                if (idx < 0 || idx >= _chestCount || _chestOpen[idx]) continue;
                _chestOpen[idx] = true;
                _chests[idx].sprite = PixelArtFactory.GetRuinsChestSprite(true);
                _grid.Remove(_chestHandle[idx]);
                _chestHandle[idx] = -1;
                SynthAudioManager.Instance?.PlayMilestone();
                DropLoot(LootTables.Chest, (Vector2)_chests[idx].transform.position + new Vector2(0f, -0.3f), 0.4f);
            }
        }

        // ------------------------------------------------------------------ fx

        private void ShowSlash(Vector2 ppos, Vector2 facing, int step)
        {
            _slash.gameObject.SetActive(true);
            _slash.transform.position = ppos + facing * 0.35f;
            float ang = Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg;
            _slash.transform.rotation = Quaternion.Euler(0f, 0f, ang);
            float s = step == 2 ? 1.25f : 1f;
            _slash.transform.localScale = new Vector3(s, step == 1 ? -s : s, 1f);   // alternate swing direction
            _slash.color = step == 2 ? CritColor : Color.white;
            _slashTime = 0.12f;
        }

        private void SpawnSpark(Vector2 at)
        {
            SpriteRenderer s = _sparks[_sparkNext];
            _sparkTime[_sparkNext] = 0.14f;
            _sparkNext = (_sparkNext + 1) % MaxSparks;
            s.transform.position = at;
            s.gameObject.SetActive(true);
        }

        private void UpdateFx(float dt)
        {
            if (_slashTime > 0f)
            {
                _slashTime -= dt;
                Color c = _slash.color;
                c.a = Mathf.Clamp01(_slashTime / 0.12f);
                _slash.color = c;
                if (_slashTime <= 0f) _slash.gameObject.SetActive(false);
            }
            for (int i = 0; i < MaxSparks; i++)
            {
                if (_sparkTime[i] <= 0f) continue;
                _sparkTime[i] -= dt;
                float s = 1f + (0.14f - _sparkTime[i]) * 4f;
                _sparks[i].transform.localScale = new Vector3(s, s, 1f);
                if (_sparkTime[i] <= 0f) _sparks[i].gameObject.SetActive(false);
            }
        }

        private void RefreshHud()
        {
            if (_hud == null) return;
            _hud.SetHp(Player.Hp, Player.MaxHp);
            _hud.SetPotionCount(_farm != null && _farm.Inventory != null ? _farm.Inventory.GetCount(ItemCatalog.PotionMoonmintSalve) : 0);
        }

        // ------------------------------------------------------------------ pools (built once, on the first ruins floor)

        private void BuildPools()
        {
            if (_built) return;
            _built = true;
            Transform root = PoolRoot();

            int index = 0;
            _enemyPool = new PrewarmedPool<EnemyAgent>(() => CreateEnemy(root, index++), a => { }, a => a.gameObject.SetActive(false), MaxEnemies, MaxEnemies);

            _projectilePool = new PrewarmedPool<Projectile>(() =>
            {
                var go = new GameObject("Spore");
                go.transform.SetParent(root, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = PixelArtFactory.GetSporeProjectileSprite();
                sr.sortingOrder = 22;
                if (Mat() != null) sr.sharedMaterial = Mat();
                return new Projectile { T = go.transform };
            }, p => p.T.gameObject.SetActive(true), p => p.T.gameObject.SetActive(false), MaxProjectiles, MaxProjectiles);

            _pickupPool = new PrewarmedPool<Pickup>(() =>
            {
                var go = new GameObject("Loot");
                go.transform.SetParent(root, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 17;
                if (Mat() != null) sr.sharedMaterial = Mat();
                return new Pickup { T = go.transform, R = sr };
            }, p => p.T.gameObject.SetActive(true), p => p.T.gameObject.SetActive(false), MaxPickups, MaxPickups);

            for (int i = 0; i < MaxChests; i++)
            {
                _chests[i] = MakeRenderer(root, "RuinsChest", PixelArtFactory.GetRuinsChestSprite(false), 16);
                OffscreenCullable.Ensure(_chests[i].gameObject, 0.8f, isStatic: true);
                _chestHandle[i] = -1;
            }
            for (int i = 0; i < MaxSparks; i++) _sparks[i] = MakeRenderer(root, "HitSpark", PixelArtFactory.GetHitSparkSprite(), 26);
            _slash = MakeRenderer(root, "SlashArc", PixelArtFactory.GetSlashArcSprite(), 25);
            _slamRing = MakeRenderer(root, "SlamRing", PixelArtFactory.GetSlamRingSprite(), -80);
        }

        private EnemyAgent CreateEnemy(Transform root, int index)
        {
            // Inactive while building: every component exists before OffscreenCullable's OnEnable collects listeners.
            var go = new GameObject("Enemy" + index);
            go.SetActive(false);
            go.transform.SetParent(root, false);
            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            visual.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            var body = visual.AddComponent<SpriteRenderer>();
            body.sortingOrder = 18;
            if (Mat() != null) body.sharedMaterial = Mat();
            var agent = go.AddComponent<EnemyAgent>();
            agent.Index = index;
            agent.Body = body;
            agent.Visual = visual.transform;
            OffscreenCullable.Ensure(go, 0.9f, isStatic: false);
            _agents[index] = agent;
            return agent;
        }

        private SpriteRenderer MakeRenderer(Transform root, string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            if (Mat() != null) sr.sharedMaterial = Mat();
            go.SetActive(false);
            return sr;
        }

        private void ClearFloorContent()
        {
            for (int i = _activeCount - 1; i >= 0; i--) Despawn(_active[i], false);
            for (int i = 0; i < _projectileCount; i++) { _projectilePool.Release(_projectiles[i]); _projectiles[i] = null; }
            _projectileCount = 0;
            for (int i = 0; i < _pickupCount; i++) { _pickupPool.Release(_pickups[i]); _pickups[i] = null; }
            _pickupCount = 0;
            for (int i = 0; i < _chestCount; i++) _chests[i].gameObject.SetActive(false);
            _chestCount = 0;
            if (_slamRing != null) _slamRing.gameObject.SetActive(false);
            if (_slash != null) _slash.gameObject.SetActive(false);
            _grid.Clear();
            _playerHandle = _bossHandle = _lyraHandle = _petHandle = -1;
            for (int i = 0; i < MaxChests; i++) _chestHandle[i] = -1;
            _bossFightLive = false;
        }

        private Transform PoolRoot()
        {
            if (_poolRoot == null)
            {
                _poolRoot = new GameObject("CombatPools").transform;
                _poolRoot.SetParent(transform, false);
            }
            return _poolRoot;
        }

        private Material Mat()
        {
            if (_mat == null)
            {
                var farm = _farm != null ? _farm : FrontierFarmManager.Instance;
                _mat = farm != null ? farm.spriteLitMaterial : null;
            }
            return _mat;
        }

        private static Sprite EnemySprite(EnemyKind kind) => kind switch
        {
            EnemyKind.RubbleBeetle => PixelArtFactory.GetRubbleBeetleSprite(),
            EnemyKind.Sporecap => PixelArtFactory.GetSporecapSprite(),
            _ => PixelArtFactory.GetMosslingSprite()
        };

        private DungeonRun Run() => _dungeon.Run;
        private int WeaponTier() => _farm != null && _farm.Inventory != null ? _farm.Inventory.WeaponTier : 0;
        private int ArmorTier() => _farm != null && _farm.Inventory != null ? _farm.Inventory.ArmorTier : 0;
    }
}
