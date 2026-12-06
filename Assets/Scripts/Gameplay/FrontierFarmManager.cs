using System;
using System.IO;
using System.Threading.Tasks;
using ProjectFrontier.Farm;
using ProjectFrontier.Net;
using ProjectFrontier.Social;
using ProjectFrontier.World;
using UnityEngine;

namespace ProjectFrontier
{
    /// <summary>
    /// Scene owner of the West Homestead chunked crop plots, player inventory/gold/recipes/buffs,
    /// zero-per-frame-cost timestamp-delta catch-up, event-driven plot sprites, and local+Cloud persistence (#19).
    /// </summary>
    public class FrontierFarmManager : MonoBehaviour
    {
        public static FrontierFarmManager Instance { get; private set; }

        private int _slot = 1;   // slot this manager loaded with (#148); never changes after Awake
        public const string CloudKey = "farm";
        public const string LocalFileName = "frontier_farm.json";

        [Header("Homestead Grid Layout")]
        public Vector2 plotGridOrigin = new Vector2(-21.5f, -3.5f);
        public float plotCellSize = 1.0f;
        public int chunksX = ChunkedFarmGrid.DefaultChunksX;
        public int chunksY = ChunkedFarmGrid.DefaultChunksY;
        public Transform plotsRoot;
        public SpriteRenderer plotCursorRenderer;
        public Material spriteLitMaterial;
        public Material spriteUnlitMaterial;

        [Header("Baked 16-PPU Sprites (optional; falls back to PixelArtFactory)")]
        public Sprite soilUntilledSprite;
        public Sprite soilTilledSprite;
        public Sprite soilWateredSprite;
        public Sprite cropStage1Sprite;
        public Sprite cropStage2Sprite;
        public Sprite cropStage3Sprite;
        public Sprite cropMoonmintMatureSprite;
        public Sprite cropSunpetalMatureSprite;
        public Sprite cropEmberrootMatureSprite;
        public Sprite plotCursorSprite;

        [Header("Persistence")]
        public float cloudSaveIntervalSeconds = 30f;

        public ChunkedFarmGrid Grid { get; private set; }
        public InventoryState Inventory { get; private set; }
        /// <summary>Energy bar state (#69).</summary>
        public EnergyState Energy { get; } = new EnergyState();
        /// <summary>Homestead trees and the axe (#232). Saved in the optional <c>grove</c> block.</summary>
        public TreeGrove Grove { get; private set; }
        public AxeState Axe { get; } = new AxeState();
        private float _treeTickTimer;
        public const float TreeChopRadius = 1.7f;
        private const double MaxOfflineTreeSec = 7d * 24d * 3600d;

        /// <summary>Character creation (#149): name and placeholder look, saved as optional farm save fields.</summary>
        public string PlayerName { get; private set; } = PlayerProfileRules.DefaultName;
        public int PlayerLook { get; private set; }
        /// <summary>Area picked on the map screen (#150); farm until more areas exist.</summary>
        public string LastArea { get; private set; } = AreaCatalog.DefaultId;

        public void SetLastArea(string id)
        {
            string next = AreaCatalog.ResolveOrDefault(id, CurrentDay);
            if (next == LastArea) return;
            LastArea = next;
            SaveNow(forceCloud: false);
        }

        /// <summary>Applies creation results to the loaded slot and saves.</summary>
        public void SetProfile(string name, int look)
        {
            PlayerName = PlayerProfileRules.NameOrDefault(name);
            PlayerLook = PlayerProfileRules.ClampLook(look);
            SaveSlots.SaveBlockedSlot = 0;   // a NEW GAME on a just-deleted slot must be able to save
            SaveNow(forceCloud: false);
        }
        /// <summary>Raid key whose aftermath coins are already in this farm's save (#75).</summary>
        public int LastRaidAftermathKey { get; private set; }

        /// <summary>Record that the raid's coins are applied and write the farm save at once (#75: coins and marker land in one file write).</summary>
        public void CommitRaidAftermath(int raidKey)
        {
            LastRaidAftermathKey = raidKey;
            SaveNow(forceCloud: false);
        }
        /// <summary>The player's companion (#23); saved in the same farm slot as the inventory.</summary>
        public PetState Pet { get; private set; }
        public string LastSaveStatus => _cloud != null ? _cloud.LastStatus : "Local cache";
        /// <summary>True when farm/inventory changed since the last local save.</summary>
        public bool HasUnsavedChanges => _dirty;

        public long NowUnixMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + _debugClockOffsetMs;
        public int CurrentDay => FrontierDayCycleManager.Instance != null
            ? FrontierDayCycleManager.Instance.CurrentDay
            : (FrontierSocialManager.Instance != null ? FrontierSocialManager.Instance.State.Day : 1);

        public event Action<string> StatusFeedback;
        public event Action<string, int> CropHarvested;
        public event Action<string, int> ItemCrafted;
        /// <summary>A potion was drunk (#22: the combat manager applies Heal to the player's ruins HP).</summary>
        public event Action<ItemDef> PotionUsed;
        /// <summary>Bram forged a new gear tier (#22).</summary>
        public event Action<GearTierDef> GearForged;
        /// <summary>A pet was tamed, fed, upgraded or changed follow mode (#23).</summary>
        public event Action PetChanged;

        private SpriteRenderer[] _soilRenderers;
        private SpriteRenderer[] _cropRenderers;
        private FrontierDayCycleManager _dayCycle;
        private string _localPath;
        private bool _dirty;
        private long _localSavedAt;
        private long _cloudBaselineAt;
        private long _cloudLastAttemptAt;
        private CloudSyncGate<FarmSaveData> _cloud;
        private long _debugClockOffsetMs;
        private float _buffPruneTimer;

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

            EnsureSprites();
            Grid = new ChunkedFarmGrid(Mathf.Max(1, chunksX), Mathf.Max(1, chunksY));
            Inventory = new InventoryState(seedStarterKit: true);
            Pet = new PetState();
            Grove = new TreeGrove();
            HomesteadTreesView.Create(Grove, transform, spriteLitMaterial);

            _slot = SaveSlots.Active;
            _localPath = Path.Combine(Application.persistentDataPath, SaveSlots.LocalFile(LocalFileName, _slot));
            FarmSaveData local = ReadLocal();
            if (local != null)
            {
                Inventory.LoadFrom(local.inventory);
                Energy.LoadFrom(local.energy);   // old saves: -1 = full
                LastRaidAftermathKey = Math.Max(0, local.lastRaidAftermathKey);
                PlayerName = PlayerProfileRules.NameOrDefault(local.playerName);
                PlayerLook = PlayerProfileRules.ClampLook(local.look);
                LastArea = AreaCatalog.ResolveOrDefault(local.lastArea, 1);
                Pet.LoadFrom(local.pet);
                Grove.LoadFrom(local.grove, Axe, OfflineTreeSec(local.savedAtUnixMs));   // old saves: grove missing = trees standing, axe full (#232)
                Grid.LoadFromSaveData(local.plots);
                _localSavedAt = local.savedAtUnixMs;
                _cloudBaselineAt = Math.Max(0L, local.cloudBaselineAt);   // v1 saves: 0 = never synced (#33)
                _cloudLastAttemptAt = Math.Max(0L, local.cloudLastAttemptAt);   // pre-#55 saves: 0 = no attempt recorded
            }
            if (local == null && SaveSlots.PendingName != null)   // NEW GAME picked on a slot that needed a reload (#149)
            {
                PlayerName = PlayerProfileRules.NameOrDefault(SaveSlots.PendingName);
                PlayerLook = PlayerProfileRules.ClampLook(SaveSlots.PendingLook);
            }
            SaveSlots.PendingName = null;
            _cloud = CreateCloudGate(_localSavedAt, _cloudBaselineAt, _cloudLastAttemptAt);

            Grid.PlotChanged += HandlePlotChanged;
            Inventory.Changed += HandleInventoryChanged;
            Pet.Changed += HandlePetChanged;
            Energy.BecameTired += HandleBecameTired;
            var hudGo = new GameObject("FarmHud", typeof(RectTransform), typeof(RunHudGate));
            hudGo.transform.SetParent(transform, false);
            var hudRt = (RectTransform)hudGo.transform;
            hudRt.anchorMin = Vector2.zero; hudRt.anchorMax = Vector2.one; hudRt.offsetMin = hudRt.offsetMax = Vector2.zero;
            StatusHud.Create(hudRt, Energy);
            IntroHintsHud.Create(hudRt, SaveSlots.Active);
            ToolbarHud.Create(hudRt, Inventory.Toolbar);
            Pet.CatchUpDays(CurrentDay);

            BindOrCreatePlotVisuals();
            // Evaluate offline timestamp-delta catch-up once on load (zero per-frame cost).
            int caughtUp = Grid.CatchUpAll(CurrentDay, NowUnixMs);
            Inventory.PruneExpiredBuffs(NowUnixMs);
            RefreshAllPlotVisuals();
            if (caughtUp > 0) _dirty = true;
        }

        private async void Start()
        {
            _dayCycle = FrontierDayCycleManager.Instance;
            if (_dayCycle != null)
            {
                _dayCycle.DayAdvanced += HandleDayAdvanced;
                _dayCycle.PhaseChanged += HandlePhaseChanged;
                // Re-sync against synced day count in case DayClock synced after Awake.
                if (Grid.CatchUpAll(CurrentDay, NowUnixMs) > 0) _dirty = true;
                Pet.CatchUpDays(CurrentDay);
            }
            await _cloud.ReconcileAsync();   // retried from Update until a read succeeds (#48)
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            if (Grid != null) Grid.PlotChanged -= HandlePlotChanged;
            if (Inventory != null) Inventory.Changed -= HandleInventoryChanged;
            if (Pet != null) Pet.Changed -= HandlePetChanged;
            if (_dayCycle != null)
            {
                _dayCycle.DayAdvanced -= HandleDayAdvanced;
                _dayCycle.PhaseChanged -= HandlePhaseChanged;
            }
            Instance = null;
        }

        private void Update()
        {
            _cloud?.Tick();   // retries the cloud read until it succeeds, then any pending write (#48)
            TickTrees();
            // Zero per-frame crop ticks! Only prune active potion buffs at 1 Hz when a buff is running.
            if (Inventory == null || Inventory.ActiveBuffs.Count == 0) return;
            _buffPruneTimer += Time.unscaledDeltaTime;
            if (_buffPruneTimer >= 1f)
            {
                _buffPruneTimer = 0f;
                Inventory.PruneExpiredBuffs(NowUnixMs);
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveNow(forceCloud: true);
        }

        private void OnApplicationQuit() => SaveNow(forceCloud: true);

        // ------------------------------------------------------------------ world targeting

        public Vector3 PlotToWorld(int gx, int gy)
        {
            return new Vector3(
                plotGridOrigin.x + gx * plotCellSize,
                plotGridOrigin.y + gy * plotCellSize,
                0f);
        }

        public bool TryGetTargetPlot(Vector2 playerPos, out int gx, out int gy)
        {
            gx = -1;
            gy = -1;
            if (Grid == null) return false;

            float minX = plotGridOrigin.x - plotCellSize * 1.05f;
            float maxX = plotGridOrigin.x + (Grid.Width - 1) * plotCellSize + plotCellSize * 1.05f;
            float minY = plotGridOrigin.y - plotCellSize * 1.05f;
            float maxY = plotGridOrigin.y + (Grid.Height - 1) * plotCellSize + plotCellSize * 1.05f;
            if (playerPos.x < minX || playerPos.x > maxX || playerPos.y < minY || playerPos.y > maxY)
                return false;

            int cx = Mathf.Clamp(Mathf.RoundToInt((playerPos.x - plotGridOrigin.x) / plotCellSize), 0, Grid.Width - 1);
            int cy = Mathf.Clamp(Mathf.RoundToInt((playerPos.y - plotGridOrigin.y) / plotCellSize), 0, Grid.Height - 1);
            Vector3 cellPos = PlotToWorld(cx, cy);
            float distSq = ((Vector2)cellPos - playerPos).sqrMagnitude;
            if (distSq > (plotCellSize * 1.35f) * (plotCellSize * 1.35f))
                return false;

            gx = cx;
            gy = cy;
            return true;
        }

        public void UpdatePlotCursor(bool visible, int gx, int gy)
        {
            if (plotCursorRenderer == null) return;
            if (!visible || Grid == null || !Grid.InBounds(gx, gy))
            {
                if (plotCursorRenderer.enabled) plotCursorRenderer.enabled = false;
                return;
            }
            plotCursorRenderer.transform.position = PlotToWorld(gx, gy);
            if (!plotCursorRenderer.enabled) plotCursorRenderer.enabled = true;
        }

        public PlotActionKind PeekPlotAction(int gx, int gy)
        {
            return Grid != null ? Grid.PeekAction(gx, gy, Inventory, CurrentDay, NowUnixMs) : PlotActionKind.None;
        }

        public static string GetPlotActionLabel(PlotActionKind kind) => kind switch
        {
            PlotActionKind.Till => "TILL",
            PlotActionKind.Plant => "PLANT",
            PlotActionKind.Water => "WATER",
            PlotActionKind.Harvest => "HARVEST",
            PlotActionKind.NeedSeeds => "SEEDS?",
            PlotActionKind.GrowingInfo => "CHECK",
            _ => "FARM"
        };

        // ------------------------------------------------------------------ gameplay actions

        // ------------------------------------------------------------------ trees (#232)

        private float OfflineTreeSec(long savedAtUnixMs)
        {
            if (savedAtUnixMs <= 0) return 0f;
            double sec = (NowUnixMs - savedAtUnixMs) / 1000d;
            return (float)Math.Max(0d, Math.Min(MaxOfflineTreeSec, sec));
        }

        /// <summary>Stumps regrow on game time; the loop only runs while a stump exists, so a full grove costs nothing.</summary>
        private void TickTrees()
        {
            if (Grove == null || !Grove.AnyFelled) return;
            _treeTickTimer += Time.deltaTime;
            if (_treeTickTimer < 1f) return;
            float elapsed = _treeTickTimer;
            _treeTickTimer = 0f;
            if (Grove.Advance(elapsed) > 0) _dirty = true;
        }

        /// <summary>
        /// One axe swing at the nearest standing tree around <paramref name="x"/>, <paramref name="y"/>. Returns false
        /// (so the caller falls back to the plot action) when the axe is not selected or no tree is in reach.
        /// </summary>
        public bool TryChopNearestTree(float x, float y)
        {
            if (Grove == null || Inventory == null) return false;
            if (Inventory.Toolbar.SelectedToolId != ItemCatalog.ToolAxe) return false;
            if (!Grove.TryFindNearest(x, y, TreeChopRadius, out int index)) return false;

            GroveChop chop = Grove.Chop(index, Axe);
            TreeSpot spot = Grove.Spot(index);
            var at = new Vector3(spot.X, spot.Y + 1.2f, 0f);
            if (chop.AxeWasBroken)
            {
                StatusFeedback?.Invoke("Your axe is broken.");
                return true;
            }
            if (!chop.Landed) return true;   // wrong tier: nothing happened and nothing was spent

            _dirty = true;
            PlayerController2D.Instance?.Motion?.PlayPickupPop();
            if (chop.Outcome == ChopOutcome.Felled)
            {
                if (chop.Wood > 0) Inventory.AddItem(ItemCatalog.Wood, chop.Wood);
                FeelManager.Instance?.PlayPickupFeedback(at, "+" + chop.Wood + " Wood");
                SynthAudioManager.Instance?.PlayPickup();
            }
            if (chop.AxeBrokeNow) StatusFeedback?.Invoke("Your axe broke.");
            return true;
        }

        public PlotActionResult InteractWithPlot(int gx, int gy)
        {
            if (Grid == null || Inventory == null)
                return new PlotActionResult(PlotActionKind.None, false, string.Empty);

            PlotActionResult result = Grid.SmartInteract(gx, gy, Inventory, CurrentDay, NowUnixMs);
            Vector3 worldPos = PlotToWorld(gx, gy);

            if (result.Succeeded)
            {
                _dirty = true;
                if (TryEnergyAction(result.Action, out EnergyAction spent)) Energy.Spend(spent);   // after the action succeeded; never blocks (#69)
                PlayerController2D.Instance?.Motion?.PlayPickupPop();
                if (result.Action == PlotActionKind.Harvest)
                {
                    SynthAudioManager.Instance?.PlayPickup();
                    FeelManager.Instance?.PlayPickupFeedback(worldPos + Vector3.up * 0.25f, result.Message);
                    CropHarvested?.Invoke(result.ItemId, result.Quantity);
                }
                else
                {
                    SynthAudioManager.Instance?.PlayUiClick();
                    FeelManager.Instance?.PlayPickupFeedback(worldPos + Vector3.up * 0.15f, result.Message);
                }
                SaveNow(forceCloud: false);
            }
            else if (!string.IsNullOrEmpty(result.Message))
            {
                SynthAudioManager.Instance?.PlayUiClick();
                FeelManager.Instance?.PlayPickupFeedback(worldPos + Vector3.up * 0.2f, result.Message);
            }

            if (!string.IsNullOrEmpty(result.Message))
                StatusFeedback?.Invoke(result.Message);

            return result;
        }

        public RelationshipState GetPipStanding()
        {
            var social = FrontierSocialManager.Instance;
            return social != null ? social.Get("pip").State : RelationshipState.Neutral;
        }

        public bool CraftRecipe(string recipeId, out string message)
        {
            message = string.Empty;
            if (Inventory == null) return false;

            if (!Inventory.TryCraft(recipeId, out ItemDef crafted))
            {
                RecipeDef def = ItemCatalog.GetRecipe(recipeId);
                message = def != null && !Inventory.IsRecipeUnlocked(def.Id)
                    ? "RECIPE LOCKED · BUY AT PIP'S"
                    : "NOT ENOUGH HERBS";
                StatusFeedback?.Invoke(message);
                return false;
            }

            _dirty = true;
            SynthAudioManager.Instance?.PlayPickup();
            message = $"CRAFTED {crafted.DisplayName.ToUpperInvariant()}";
            if (PlayerController2D.Instance != null)
            {
                PlayerController2D.Instance.Motion?.PlayPickupPop();
                FeelManager.Instance?.PlayPickupFeedback(PlayerController2D.Instance.transform.position + Vector3.up * 0.5f, message);
            }
            SaveNow(forceCloud: false);
            ItemCrafted?.Invoke(crafted.Id, 1);
            StatusFeedback?.Invoke(message);
            return true;
        }

        public bool BuySeedFromPip(string seedItemId, int quantity, out string message)
        {
            message = string.Empty;
            if (Inventory == null) return false;

            RelationshipState standing = GetPipStanding();
            if (!Inventory.TryBuySeed(seedItemId, quantity, standing, out int cost))
            {
                message = "NOT ENOUGH GOLD";
                StatusFeedback?.Invoke(message);
                return false;
            }

            _dirty = true;
            SynthAudioManager.Instance?.PlayPickup();
            ItemDef item = ItemCatalog.GetItem(seedItemId);
            string name = item != null ? item.DisplayName.ToUpperInvariant() : seedItemId;
            message = $"BOUGHT {quantity}X {name} (-{cost}G)";
            SaveNow(forceCloud: false);
            StatusFeedback?.Invoke(message);
            return true;
        }

        public bool BuyRecipeFromPip(string recipeId, out string message)
        {
            message = string.Empty;
            if (Inventory == null) return false;

            RelationshipState standing = GetPipStanding();
            if (!Inventory.TryBuyRecipe(recipeId, standing, out int cost))
            {
                message = Inventory.IsRecipeUnlocked(recipeId) ? "ALREADY UNLOCKED" : "NOT ENOUGH GOLD";
                StatusFeedback?.Invoke(message);
                return false;
            }

            _dirty = true;
            SynthAudioManager.Instance?.PlayMilestone();
            RecipeDef r = ItemCatalog.GetRecipe(recipeId);
            message = $"UNLOCKED {(r != null ? r.DisplayName.ToUpperInvariant() : recipeId)} (-{cost}G)";
            SaveNow(forceCloud: false);
            StatusFeedback?.Invoke(message);
            return true;
        }

        public bool SellItemToPip(string itemId, int quantity, out string message)
        {
            message = string.Empty;
            if (Inventory == null) return false;

            if (!Inventory.TrySellItem(itemId, quantity, out int earned))
            {
                message = "NONE TO SELL";
                StatusFeedback?.Invoke(message);
                return false;
            }

            _dirty = true;
            SynthAudioManager.Instance?.PlayPickup();
            ItemDef item = ItemCatalog.GetItem(itemId);
            string name = item != null ? item.DisplayName.ToUpperInvariant() : itemId;
            message = $"SOLD {quantity}X {name} (+{earned}G)";
            SaveNow(forceCloud: false);
            StatusFeedback?.Invoke(message);
            return true;
        }

        public RelationshipState GetBramStanding()
        {
            var social = FrontierSocialManager.Instance;
            return social != null ? social.Get("bram").State : RelationshipState.Neutral;
        }

        /// <summary>Bram forges the next weapon/armour tier from gold + ruins loot (#22).</summary>
        /// <summary>Bram's repair counter (#236): one confirmed repair, gold deducted once, then saved.</summary>
        public bool RepairGear(GearInstance gear, out string message)
        {
            message = string.Empty;
            if (Inventory == null) return false;
            RepairRefusal refusal = Inventory.RepairGear(gear);
            if (refusal != RepairRefusal.None)
            {
                message = RepairServiceText.RefusalText(refusal).ToUpperInvariant();
                StatusFeedback?.Invoke(message);
                return false;
            }
            _dirty = true;
            SynthAudioManager.Instance?.PlayMilestone();
            GearDef def = GearDefs.Get(gear.DefId);
            message = "REPAIRED " + (def != null ? def.Name.ToUpperInvariant() : "GEAR");
            SaveNow(forceCloud: true);
            StatusFeedback?.Invoke(message);
            return true;
        }

        public bool ForgeUpgrade(GearSlot slot, out string message)
        {
            message = string.Empty;
            if (Inventory == null) return false;
            RelationshipState bram = GetBramStanding();
            if (!Inventory.TryForge(slot, bram, out GearTierDef forged, out int cost))
            {
                Inventory.CanForge(slot, bram, out _, out string missing);
                message = missing == "MAXED" ? "BRAM: \"CAN'T BETTER THAT ONE.\"" : missing == "NEED GOLD" ? "NOT ENOUGH GOLD" : "NEED MORE RUINS LOOT";
                StatusFeedback?.Invoke(message);
                return false;
            }

            _dirty = true;
            SynthAudioManager.Instance?.PlayMilestone();
            message = $"FORGED {forged.DisplayName.ToUpperInvariant()} (-{cost}G)";
            if (PlayerController2D.Instance != null)
            {
                PlayerController2D.Instance.Motion?.PlayPickupPop();
                FeelManager.Instance?.PlayPickupFeedback(PlayerController2D.Instance.transform.position + Vector3.up * 0.5f, message);
            }
            SaveNow(forceCloud: true);
            GearForged?.Invoke(forged);
            StatusFeedback?.Invoke(message);
            return true;
        }

        // ------------------------------------------------------------------ Pets (#23)

        public bool TamePet(string speciesId, out string message)
        {
            message = string.Empty;
            if (Pet == null || Inventory == null) return false;
            RelationshipState pip = GetPipStanding();
            if (!Pet.TryTame(speciesId, Inventory, pip, CurrentDay, out int cost))
            {
                Pet.CanTame(speciesId, Inventory, pip, out _, out string missing);
                message = missing switch
                {
                    "PIP WON'T HELP" => "PIP: \"I DON'T TRUST YOU WITH A BEAST.\"",
                    "NEED CROPS" => "PIP: \"BRING THE CROPS IT LIKES FIRST.\"",
                    "NEED GOLD" => "NOT ENOUGH GOLD",
                    "ALREADY HAVE A PET" => "YOU ALREADY HAVE A COMPANION",
                    _ => "CAN'T TAME THAT"
                };
                StatusFeedback?.Invoke(message);
                return false;
            }
            SynthAudioManager.Instance?.PlayMilestone();
            message = $"{Pet.Species.DisplayName.ToUpperInvariant()} JOINED YOU! (-{cost}G) IT LIVES IN YOUR HOMESTEAD PEN";
            SaveNow(forceCloud: true);
            StatusFeedback?.Invoke(message);
            return true;
        }

        public bool FeedPet(string herbId, out string message)
        {
            message = string.Empty;
            if (Pet == null || !Pet.HasPet) return false;
            bool wasHungry = Pet.IsHungry;
            if (!Pet.TryFeed(herbId, Inventory, CurrentDay, out int bond))
            {
                message = Pet.Fullness >= PetState.MaxFullness ? "TOO FULL TO EAT" : "NO HERBS TO GIVE";
                StatusFeedback?.Invoke(message);
                return false;
            }
            SynthAudioManager.Instance?.PlayUiClick();
            string name = Pet.Species.DisplayName.ToUpperInvariant();
            message = bond > 0 ? $"{name} MUNCHES HAPPILY (+{bond} BOND)" : $"{name} MUNCHES HAPPILY";
            if (wasHungry && !Pet.IsHungry) message += " · READY TO ROAM";
            StatusFeedback?.Invoke(message);
            return true;
        }

        public bool UpgradePet(out string message)
        {
            message = string.Empty;
            if (Pet == null || !Pet.HasPet) return false;
            if (!Pet.TryUpgrade(Inventory, out PetUpgradeDef up))
            {
                Pet.CanUpgrade(Inventory, out _, out string missing);
                message = missing == "MAXED" ? "BEST GEAR ALREADY" : missing == "NEED GOLD" ? "NOT ENOUGH GOLD"
                    : missing != null && missing.StartsWith("NEED BOND") ? "SPEND MORE TIME TOGETHER FIRST" : "NEED MORE RUINS LOOT";
                StatusFeedback?.Invoke(message);
                return false;
            }
            SynthAudioManager.Instance?.PlayMilestone();
            message = $"{Pet.Species.DisplayName.ToUpperInvariant()} GOT A {up.DisplayName.ToUpperInvariant()}!";
            SaveNow(forceCloud: true);
            StatusFeedback?.Invoke(message);
            return true;
        }

        public void SetPetFollowing(bool following)
        {
            if (Pet == null || !Pet.HasPet) return;
            Pet.SetFollowing(following);
            StatusFeedback?.Invoke(following ? $"{Pet.Species.DisplayName.ToUpperInvariant()} WILL FOLLOW YOU" : $"{Pet.Species.DisplayName.ToUpperInvariant()} STAYS IN THE PEN");
        }

        /// <summary>The pet dug something up on the overworld (gathering assist).</summary>
        public void AddPetFind(PetFind find)
        {
            if (Inventory == null || string.IsNullOrEmpty(find.ItemId) || find.Count <= 0) return;
            Inventory.AddItem(find.ItemId, find.Count);
            ItemDef def = ItemCatalog.GetItem(find.ItemId);
            string msg = $"{(Pet != null && Pet.HasPet ? Pet.Species.DisplayName.ToUpperInvariant() : "PET")} DUG UP {find.Count}x {(def != null ? def.DisplayName.ToUpperInvariant() : find.ItemId)}";
            if (PlayerController2D.Instance != null)
                FeelManager.Instance?.PlayPickupFeedback(PlayerController2D.Instance.transform.position + Vector3.up * 0.5f, msg);
            StatusFeedback?.Invoke(msg);
        }

        /// <summary>Bram buys ruins loot (ore, parts, relics) at its sell price.</summary>
        public bool SellLootToBram(string itemId, int quantity, out string message)
        {
            message = string.Empty;
            if (Inventory == null || ForgeCatalog.GetBramBuyPrice(itemId) <= 0) return false;
            if (!Inventory.TrySellItem(itemId, quantity, out int earned))
            {
                message = "NONE TO SELL";
                StatusFeedback?.Invoke(message);
                return false;
            }
            _dirty = true;
            SynthAudioManager.Instance?.PlayPickup();
            ItemDef item = ItemCatalog.GetItem(itemId);
            message = $"SOLD {quantity}X {(item != null ? item.DisplayName.ToUpperInvariant() : itemId)} (+{earned}G)";
            SaveNow(forceCloud: false);
            StatusFeedback?.Invoke(message);
            return true;
        }

        public bool UsePotion(string potionItemId, out string message)
        {
            message = string.Empty;
            if (Inventory == null) return false;

            if (!Inventory.TryUsePotion(potionItemId, NowUnixMs, out ItemDef used))
            {
                message = "NO POTION IN BAG";
                StatusFeedback?.Invoke(message);
                return false;
            }

            _dirty = true;
            SynthAudioManager.Instance?.PlayPickup();
            message = used.Buff switch
            {
                BuffKind.Heal => $"HEALED +{Mathf.RoundToInt(used.BuffMagnitude)} HP",
                BuffKind.Swiftness => $"SWIFTNESS +{Mathf.RoundToInt(used.BuffMagnitude * 100f)}% ({Mathf.RoundToInt(used.BuffDurationSeconds)}S)",
                BuffKind.EmberMight => $"EMBER MIGHT +{Mathf.RoundToInt(used.BuffMagnitude * 100f)}% ({Mathf.RoundToInt(used.BuffDurationSeconds)}S)",
                _ => $"USED {used.DisplayName.ToUpperInvariant()}"
            };
            if (PlayerController2D.Instance != null)
            {
                PlayerController2D.Instance.Motion?.PlayPickupPop();
                FeelManager.Instance?.PlayPickupFeedback(PlayerController2D.Instance.transform.position + Vector3.up * 0.5f, message);
            }
            SaveNow(forceCloud: false);
            PotionUsed?.Invoke(used);
            StatusFeedback?.Invoke(message);
            return true;
        }

        public float GetMovementSpeedMultiplier()
        {
            float tired = EnergyRules.SpeedMultiplier(Energy.Current);   // 0 energy = slower, never stopped (#69)
            if (Inventory == null || Inventory.ActiveBuffs.Count == 0) return tired;
            return (1f + Inventory.GetBuffBonus(BuffKind.Swiftness, NowUnixMs)) * tired;
        }

        private static bool TryEnergyAction(PlotActionKind kind, out EnergyAction action)
        {
            switch (kind)
            {
                case PlotActionKind.Till: action = EnergyAction.Till; return true;
                case PlotActionKind.Plant: action = EnergyAction.Plant; return true;
                case PlotActionKind.Water: action = EnergyAction.Water; return true;
                case PlotActionKind.Harvest: action = EnergyAction.Harvest; return true;
                default: action = default; return false;
            }
        }

        /// <summary>A combat swing costs a little energy (#69). Never blocks the swing.</summary>
        public void SpendEnergy(EnergyAction action)
        {
            Energy.Spend(action);
            _dirty = true;
        }

        /// <summary>Eat a crop/herb for a partial energy refill (#69).</summary>
        public bool EatItem(string itemId, out string message)
        {
            message = string.Empty;
            ItemDef def = Inventory != null ? ItemCatalog.GetItem(itemId) : null;
            int restore = def != null ? EnergyRules.FoodRestore(def.Category) : 0;
            if (restore <= 0 || !Inventory.TryConsumeItem(itemId, 1)) { message = "NOTHING TO EAT"; StatusFeedback?.Invoke(message); return false; }
            Energy.Restore(restore);
            _dirty = true;
            message = $"ATE {def.DisplayName.ToUpperInvariant()}  +{restore} ENERGY";
            SynthAudioManager.Instance?.PlayPickup();
            SaveNow(forceCloud: false);
            StatusFeedback?.Invoke(message);
            return true;
        }

        private void HandleBecameTired() => StatusFeedback?.Invoke("TIRED... REST OR EAT SOMETHING");

        public float GetCombatMightMultiplier()
        {
            if (Inventory == null || Inventory.ActiveBuffs.Count == 0) return 1f;
            return 1f + Inventory.GetBuffBonus(BuffKind.EmberMight, NowUnixMs);
        }

        /// <summary>Advances the offline timestamp clock and runs timestamp-delta catch-up immediately (for verification).</summary>
        public int ForceAdvanceOfflineSeconds(double seconds)
        {
            if (seconds <= 0.0 || Grid == null) return 0;
            _debugClockOffsetMs += (long)(seconds * 1000.0);
            int changed = Grid.CatchUpAll(CurrentDay, NowUnixMs);
            Inventory?.PruneExpiredBuffs(NowUnixMs);
            if (changed > 0)
            {
                _dirty = true;
                SaveNow(forceCloud: false);
            }
            return changed;
        }

        /// <summary>Resets Homestead plots and inventory to a clean starter kit.</summary>
        public void ResetToStarterState()
        {
            _debugClockOffsetMs = 0;
            Grid?.ClearAll();
            Inventory?.Reset(seedStarterKit: true);
            RefreshAllPlotVisuals();
            _dirty = true;
            SaveNow(forceCloud: false);
        }

        // ------------------------------------------------------------------ day/phase catch-up & visuals

        private void HandleDayAdvanced(int newDay)
        {
            if (Grid == null) return;
            if (Energy.Current < EnergyRules.MaxEnergy) { Energy.RestoreFull(); _dirty = true; }   // a night's sleep (#69)
            int changed = Grid.CatchUpAll(newDay, NowUnixMs);
            if (Pet != null && Pet.CatchUpDays(newDay) > 0) changed++;
            if (changed > 0)
            {
                _dirty = true;
                SaveNow(forceCloud: true);
            }
        }

        private void HandlePhaseChanged(DayPhase prev, DayPhase next)
        {
            if (Grid == null) return;
            if (Grid.CatchUpAll(CurrentDay, NowUnixMs) > 0)
            {
                _dirty = true;
                SaveNow(forceCloud: false);
            }
        }

        private void HandlePlotChanged(int gx, int gy, PlotCell cell)
        {
            _dirty = true;
            ApplyPlotVisual(gx, gy, cell);
        }

        private void HandleInventoryChanged() => _dirty = true;

        private void HandlePetChanged()
        {
            _dirty = true;
            PetChanged?.Invoke();
        }

        private void EnsureSprites()
        {
            if (soilUntilledSprite == null) soilUntilledSprite = PixelArtFactory.GetSoilTileSprite(0);
            if (soilTilledSprite == null) soilTilledSprite = PixelArtFactory.GetSoilTileSprite(1);
            if (soilWateredSprite == null) soilWateredSprite = PixelArtFactory.GetSoilTileSprite(2);
            if (cropStage1Sprite == null) cropStage1Sprite = PixelArtFactory.GetCropStageSprite(1);
            if (cropStage2Sprite == null) cropStage2Sprite = PixelArtFactory.GetCropStageSprite(2);
            if (cropStage3Sprite == null) cropStage3Sprite = PixelArtFactory.GetCropStageSprite(3);
            if (cropMoonmintMatureSprite == null) cropMoonmintMatureSprite = PixelArtFactory.GetMatureCropSprite(ItemCatalog.CropMoonmint);
            if (cropSunpetalMatureSprite == null) cropSunpetalMatureSprite = PixelArtFactory.GetMatureCropSprite(ItemCatalog.CropSunpetal);
            if (cropEmberrootMatureSprite == null) cropEmberrootMatureSprite = PixelArtFactory.GetMatureCropSprite(ItemCatalog.CropEmberroot);
            if (plotCursorSprite == null) plotCursorSprite = PixelArtFactory.GetPlotCursorSprite();
        }

        private void BindOrCreatePlotVisuals()
        {
            int total = Grid.Width * Grid.Height;
            _soilRenderers = new SpriteRenderer[total];
            _cropRenderers = new SpriteRenderer[total];

            if (plotsRoot == null)
            {
                var existing = GameObject.Find("FarmPlots");
                if (existing != null) plotsRoot = existing.transform;
                else
                {
                    var go = new GameObject("FarmPlots");
                    plotsRoot = go.transform;
                }
            }

            Material lit = spriteLitMaterial;
            if (lit == null)
            {
                var any = FindFirstObjectByType<SpriteRenderer>();
                lit = any != null ? any.sharedMaterial : null;
            }

            for (int gy = 0; gy < Grid.Height; gy++)
            for (int gx = 0; gx < Grid.Width; gx++)
            {
                int idx = gy * Grid.Width + gx;
                string slotName = $"Plot_{gx}_{gy}";
                Transform slot = plotsRoot.Find(slotName);
                if (slot == null)
                {
                    var slotGo = new GameObject(slotName);
                    slotGo.transform.SetParent(plotsRoot, false);
                    slotGo.transform.position = PlotToWorld(gx, gy);
                    var soilSr = slotGo.AddComponent<SpriteRenderer>();
                    soilSr.sortingOrder = -90;
                    if (lit != null) soilSr.sharedMaterial = lit;

                    var cropGo = new GameObject("Crop");
                    cropGo.transform.SetParent(slotGo.transform, false);
                    cropGo.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                    var cropSr = cropGo.AddComponent<SpriteRenderer>();
                    cropSr.sortingOrder = 4;
                    if (lit != null) cropSr.sharedMaterial = lit;

                    _soilRenderers[idx] = soilSr;
                    _cropRenderers[idx] = cropSr;
                }
                else
                {
                    _soilRenderers[idx] = slot.GetComponent<SpriteRenderer>();
                    Transform cropTr = slot.Find("Crop");
                    _cropRenderers[idx] = cropTr != null ? cropTr.GetComponent<SpriteRenderer>() : null;
                }
            }

            if (plotCursorRenderer == null)
            {
                Transform existingCursor = plotsRoot.Find("PlotCursor");
                if (existingCursor != null)
                {
                    plotCursorRenderer = existingCursor.GetComponent<SpriteRenderer>();
                }
                else
                {
                    var cursorGo = new GameObject("PlotCursor");
                    cursorGo.transform.SetParent(plotsRoot, false);
                    plotCursorRenderer = cursorGo.AddComponent<SpriteRenderer>();
                    plotCursorRenderer.sprite = plotCursorSprite;
                    plotCursorRenderer.sortingOrder = 15;
                    if (spriteUnlitMaterial != null) plotCursorRenderer.sharedMaterial = spriteUnlitMaterial;
                }
            }
            if (plotCursorRenderer != null)
            {
                if (plotCursorRenderer.sprite == null) plotCursorRenderer.sprite = plotCursorSprite;
                plotCursorRenderer.enabled = false;
            }
        }

        public void RefreshAllPlotVisuals()
        {
            if (Grid == null || _soilRenderers == null) return;
            for (int gy = 0; gy < Grid.Height; gy++)
            for (int gx = 0; gx < Grid.Width; gx++)
            {
                ApplyPlotVisual(gx, gy, Grid.GetCell(gx, gy));
            }
        }

        private void ApplyPlotVisual(int gx, int gy, PlotCell cell)
        {
            if (Grid == null || !Grid.InBounds(gx, gy) || _soilRenderers == null) return;
            int idx = gy * Grid.Width + gx;
            SpriteRenderer soilSr = _soilRenderers[idx];
            if (soilSr != null)
            {
                soilSr.sprite = cell.Soil switch
                {
                    SoilState.Watered => soilWateredSprite,
                    SoilState.Tilled => soilTilledSprite,
                    _ => soilUntilledSprite
                };
            }

            SpriteRenderer cropSr = _cropRenderers[idx];
            if (cropSr != null)
            {
                if (!cell.HasCrop)
                {
                    cropSr.enabled = false;
                    cropSr.sprite = null;
                }
                else
                {
                    cropSr.enabled = true;
                    cropSr.sprite = ResolveCropSprite(cell);
                }
            }
        }

        private Sprite ResolveCropSprite(PlotCell cell)
        {
            switch (cell.Stage)
            {
                case CropGrowthStage.Seedling: return cropStage1Sprite;
                case CropGrowthStage.Sprout: return cropStage2Sprite;
                case CropGrowthStage.Growing: return cropStage3Sprite;
                case CropGrowthStage.Mature:
                    if (cell.CropId == ItemCatalog.CropSunpetal) return cropSunpetalMatureSprite;
                    if (cell.CropId == ItemCatalog.CropEmberroot) return cropEmberrootMatureSprite;
                    return cropMoonmintMatureSprite;
                default: return null;
            }
        }

        // ------------------------------------------------------------------ persistence

        /// <summary>
        /// Writes the local file synchronously and asks the cloud gate for a write. The gate blocks cloud writes until
        /// the cloud copy has been read (#48), so a sign-in that only succeeds on the startup gate's Retry can never push
        /// local state over newer cloud progress.
        /// </summary>
        public void SaveNow(bool forceCloud)
        {
            if (SaveSlots.IsSaveBlocked(_slot)) return;   // slot was just deleted (#148)
            if (Grid == null || Inventory == null) return;
            FarmSaveData snapshot = BuildSnapshot(NowUnixMs);
            bool written = WriteLocal(snapshot);
            _localSavedAt = LocalSaveStamp.Next(_localSavedAt, written, snapshot.savedAtUnixMs);
            if (_cloud != null) _cloud.LocalWriteFailed = !written;   // #63: the timer must not push under a failed write either
            if (!written) return;   // #60: keep the old stamp and push nothing under a failed one
            _dirty = false;
            _cloud?.RequestWrite(forceCloud);
        }

        private FarmSaveData BuildSnapshot(long savedAt)
        {
            var snapshot = new FarmSaveData
            {
                version = FarmSaveData.CurrentVersion,
                savedAtUnixMs = savedAt,
                cloudBaselineAt = _cloudBaselineAt,
                cloudLastAttemptAt = _cloudLastAttemptAt,
                lastDay = CurrentDay,
                energy = Energy.Current,
                lastRaidAftermathKey = LastRaidAftermathKey,
                playerName = PlayerName,
                look = PlayerLook,
                lastArea = LastArea,
                inventory = Inventory.ToSaveData(),
                pet = Pet.ToSaveData(),
                grove = Grove.ToSave(Axe)
            };
            Grid.WriteToSaveData(snapshot.plots);
            return snapshot;
        }

        /// <summary>Read-before-write cloud gate for the "farm" slot (#48).</summary>
        public CloudSyncGate<FarmSaveData> CloudGate => _cloud;
        public bool IsCloudReconciled => _cloud != null && _cloud.IsReconciled;

        private CloudSyncGate<FarmSaveData> CreateCloudGate(long startupLocalSavedAt, long startupBaselineAt, long startupLastAttemptAt) =>
            new CloudSyncGate<FarmSaveData>("Farm",
                () => PlayerSave.TryLoadAsync<FarmSaveData>(SaveSlots.CloudKey(CloudKey, _slot)),
                data => PlayerSave.SaveAsync(SaveSlots.CloudKey(CloudKey, _slot), data),
                () => BuildSnapshot(_localSavedAt),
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
        /// The cloud now holds (or this device adopted) the snapshot stamped <paramref name="baselineAt"/>: persist it
        /// in the local save right away (#33), so a kill before the next save can't leave a stale baseline behind.
        /// Unsaved changes are saved locally with a new stamp (they differ from the cloud copy); otherwise the current
        /// file is rewritten with its existing stamp.
        /// </summary>
        private void HandleCloudBaselineChanged(long baselineAt)
        {
            _cloudBaselineAt = baselineAt;
            if (Grid == null || Inventory == null) return;
            long stamp = _dirty ? NowUnixMs : _localSavedAt;
            bool written = WriteLocal(BuildSnapshot(stamp));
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
            if (Grid == null || Inventory == null) return;
            WriteLocal(BuildSnapshot(_localSavedAt));
        }

        /// <summary>The cloud copy changed since this device last synced: load it (#33 baseline rule).</summary>
        private void AdoptCloud(FarmSaveData cloud)
        {
            Inventory.LoadFrom(cloud.inventory);
            Energy.LoadFrom(cloud.energy);
            LastRaidAftermathKey = Math.Max(0, cloud.lastRaidAftermathKey);
            Pet.LoadFrom(cloud.pet);
            Grove.LoadFrom(cloud.grove, Axe, OfflineTreeSec(cloud.savedAtUnixMs));
            Pet.CatchUpDays(CurrentDay);
            Grid.LoadFromSaveData(cloud.plots);
            Grid.CatchUpAll(CurrentDay, NowUnixMs);
            RefreshAllPlotVisuals();
            if (PlayerProfileRules.HasProfile(cloud.playerName))   // restore keeps name/look (#149); old cloud copies keep the current ones
            {
                PlayerName = PlayerProfileRules.NameOrDefault(cloud.playerName);
                PlayerLook = PlayerProfileRules.ClampLook(cloud.look);
            }
            if (!string.IsNullOrEmpty(cloud.lastArea)) LastArea = AreaCatalog.ResolveOrDefault(cloud.lastArea, 1);
            cloud.cloudBaselineAt = cloud.savedAtUnixMs;   // adopted: the cloud copy is now our baseline (#33)
            cloud.cloudLastAttemptAt = 0;                  // ...and supersedes any unacknowledged push (#55)
            _cloudBaselineAt = cloud.savedAtUnixMs;
            _cloudLastAttemptAt = 0;
            bool written = WriteLocal(cloud);
            _localSavedAt = LocalSaveStamp.Next(_localSavedAt, written, cloud.savedAtUnixMs);
            if (_cloud != null) _cloud.LocalWriteFailed = !written;   // #63: the timer must not push under a failed write either
            if (!written) return;   // #60: keep the old stamp and push nothing under a failed one
            _dirty = false;
            Debug.Log("[Farm] Progress restored from cloud.");
        }

        private static bool LiveOpsAllowsWrites() =>
            FrontierLiveManager.Instance == null || FrontierLiveManager.Instance.LiveOpsEnabled;

        private FarmSaveData ReadLocal()
        {
            try
            {
                if (File.Exists(_localPath))
                    return JsonUtility.FromJson<FarmSaveData>(File.ReadAllText(_localPath));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Farm] Local save unreadable, starting fresh: {e.Message}");
            }
            return null;
        }

        /// <summary>Returns false if the write failed; callers must then keep their old stamp (#60).</summary>
        private bool WriteLocal(FarmSaveData data)
        {
            try
            {
                string tmp = _localPath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data));
                if (File.Exists(_localPath)) File.Delete(_localPath);
                File.Move(tmp, _localPath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Farm] Local save failed: {e.Message}");
                return false;
            }
        }
    }
}
