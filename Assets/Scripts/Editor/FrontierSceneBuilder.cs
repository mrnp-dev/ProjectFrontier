#if UNITY_EDITOR
using System.IO;
using ProjectFrontier.Farm;
using ProjectFrontier.Guild;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ProjectFrontier.Editor
{
    /// <summary>
    /// Deterministically bakes 16-PPU Point-filtered PNG sprites into Assets/Art/Generated/
    /// and builds Milestone 1 (Oakhaven Frontier Village + touch controls + NPC chatbox + graphics presets)
    /// inside Assets/Scenes/SampleScene.unity.
    /// </summary>
    public static class FrontierSceneBuilder
    {
        private const string GeneratedArtDir = "Assets/Art/Generated";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";

        private static Sprite talkBubble;

        // Home spots (world units). Buildings: Tavern NW, Guild Hall NE, Forge SW, Pip's cottage + herb stall SE.
        private static readonly Vector3 TavernPos = new Vector3(-6.2f, 3.8f, 0f);
        private static readonly Vector3 GuildHallPos = new Vector3(6.2f, 3.8f, 0f);
        private static readonly Vector3 ForgePos = new Vector3(-6.5f, -4.2f, 0f);
        private static readonly Vector3 PipCottagePos = new Vector3(6.5f, -4.2f, 0f);
        private static readonly Vector3 HerbStallPos = new Vector3(4.3f, -4.5f, 0f);
        private static readonly Vector3 MiraTavernSpot = new Vector3(-6.7f, 1.8f, 0f);
        private static readonly Vector3 AldricGuildSpot = new Vector3(5.7f, 1.8f, 0f);
        private static readonly Vector3 BramForgeSpot = new Vector3(-4.3f, -3.3f, 0f);
        private static readonly Vector3 PipStallSpot = new Vector3(2.9f, -4.1f, 0f);
        private static readonly Vector3 LyraSquareSpot = new Vector3(1.6f, 1.6f, 0f);

        // West Homestead zone (#19): player cabin, crafting bench, rest post, and 8x4 chunked crop plots.
        private static readonly Vector3 HomesteadCottagePos = new Vector3(-18.5f, 4.2f, 0f);
        private static readonly Vector3 CraftingBenchPos = new Vector3(-15.2f, 2.1f, 0f);
        private static readonly Vector3 RestPostPos = new Vector3(-21.2f, 2.1f, 0f);

        private struct HomeSpotSprites
        {
            public Sprite forge, tavern, guildHall, anvil, barrel, questBoard, herbStall, rankLedger, guildBanner;
        }

        private struct FarmSprites
        {
            public Sprite soilUntilled, soilTilled, soilWatered;
            public Sprite cropStage1, cropStage2, cropStage3;
            public Sprite cropMoonmintMature, cropSunpetalMature, cropEmberrootMature;
            public Sprite plotCursor, craftingBench, restPost;
        }

        [MenuItem("ProjectFrontier/Rebuild Milestone 1 Village Scene")]
        public static void BuildMilestone1Scene()
        {
            // Ensure crisp 16-PPU sprite PNG assets exist on disk so Edit Mode, Play Mode, and Builds all serialize them.
            Directory.CreateDirectory(GeneratedArtDir);
            Sprite grass0 = SaveSpriteAsset("tile_grass_0", PixelArtFactory.GetGrassTile(0));
            Sprite grass1 = SaveSpriteAsset("tile_grass_1", PixelArtFactory.GetGrassTile(1));
            Sprite grass2 = SaveSpriteAsset("tile_grass_2", PixelArtFactory.GetGrassTile(2));
            Sprite dirt0 = SaveSpriteAsset("tile_dirt_0", PixelArtFactory.GetDirtTile(0));
            Sprite dirt1 = SaveSpriteAsset("tile_dirt_1", PixelArtFactory.GetDirtTile(1));
            Sprite cobble = SaveSpriteAsset("tile_cobble", PixelArtFactory.GetCobbleTile());

            Sprite heroBody = SaveSpriteAsset("hero_body", PixelArtFactory.GetCharacterBodySprite("hero", FrontierPalette.FrontierTeal, FrontierPalette.TimberDark));
            Sprite heroHead = SaveSpriteAsset("hero_head", PixelArtFactory.GetCharacterHeadSprite("hero", FrontierPalette.TimberDark, FrontierPalette.Terracotta));
            // Vertical-slice cast: one baked head/body pair per villager (npc_<id>_head/body.png)
            var castHeads = new System.Collections.Generic.Dictionary<CastLook, Sprite>();
            var castBodies = new System.Collections.Generic.Dictionary<CastLook, Sprite>();
            foreach (CastLook look in System.Enum.GetValues(typeof(CastLook)))
            {
                string id = look.ToString().ToLowerInvariant();
                castHeads[look] = SaveSpriteAsset($"npc_{id}_head", PixelArtFactory.GetCastHeadSprite(look));
                castBodies[look] = SaveSpriteAsset($"npc_{id}_body", PixelArtFactory.GetCastBodySprite(look));
            }

            Sprite foot = SaveSpriteAsset("char_foot", PixelArtFactory.GetCharacterFootSprite());
            Sprite heroScarf = SaveSpriteAsset("hero_scarf", PixelArtFactory.GetScarfSprite(FrontierPalette.Terracotta));
            Sprite shadow = SaveSpriteAsset("char_shadow", PixelArtFactory.GetGroundShadowSprite());

            Sprite lanternShard = SaveSpriteAsset("pickup_lantern", PixelArtFactory.GetLanternShardSprite());
            Sprite cottage = SaveSpriteAsset("prop_cottage", PixelArtFactory.GetCottageSprite());
            var homeSprites = new HomeSpotSprites
            {
                forge = SaveSpriteAsset("prop_forge", PixelArtFactory.GetBuildingSprite(BuildingStyle.Forge)),
                tavern = SaveSpriteAsset("prop_tavern", PixelArtFactory.GetBuildingSprite(BuildingStyle.Tavern)),
                guildHall = SaveSpriteAsset("prop_guildhall", PixelArtFactory.GetBuildingSprite(BuildingStyle.GuildHall)),
                anvil = SaveSpriteAsset("prop_anvil", PixelArtFactory.GetAnvilSprite()),
                barrel = SaveSpriteAsset("prop_barrel", PixelArtFactory.GetBarrelSprite()),
                questBoard = SaveSpriteAsset("prop_questboard", PixelArtFactory.GetQuestBoardSprite()),
                herbStall = SaveSpriteAsset("prop_herbstall", PixelArtFactory.GetHerbStallSprite()),
                rankLedger = SaveSpriteAsset("prop_rankledger", PixelArtFactory.GetRankLedgerSprite()),
                guildBanner = SaveSpriteAsset("prop_guildbanner", PixelArtFactory.GetGuildBannerSprite())
            };
            Sprite pine = SaveSpriteAsset("prop_pine", PixelArtFactory.GetPineTreeSprite());
            Sprite lanternPost = SaveSpriteAsset("prop_lanternpost", PixelArtFactory.GetLanternPostSprite());
            Sprite hearth = SaveSpriteAsset("prop_hearth", PixelArtFactory.GetHearthBrazierSprite());
            Sprite fence = SaveSpriteAsset("prop_fence", PixelArtFactory.GetFenceSprite());
            var farmSprites = new FarmSprites
            {
                soilUntilled = SaveSpriteAsset("tile_soil_untilled", PixelArtFactory.GetSoilTileSprite(0)),
                soilTilled = SaveSpriteAsset("tile_soil_tilled", PixelArtFactory.GetSoilTileSprite(1)),
                soilWatered = SaveSpriteAsset("tile_soil_watered", PixelArtFactory.GetSoilTileSprite(2)),
                cropStage1 = SaveSpriteAsset("crop_stage_1", PixelArtFactory.GetCropStageSprite(1)),
                cropStage2 = SaveSpriteAsset("crop_stage_2", PixelArtFactory.GetCropStageSprite(2)),
                cropStage3 = SaveSpriteAsset("crop_stage_3", PixelArtFactory.GetCropStageSprite(3)),
                cropMoonmintMature = SaveSpriteAsset("crop_mature_moonmint", PixelArtFactory.GetMatureCropSprite(ItemCatalog.CropMoonmint)),
                cropSunpetalMature = SaveSpriteAsset("crop_mature_sunpetal", PixelArtFactory.GetMatureCropSprite(ItemCatalog.CropSunpetal)),
                cropEmberrootMature = SaveSpriteAsset("crop_mature_emberroot", PixelArtFactory.GetMatureCropSprite(ItemCatalog.CropEmberroot)),
                plotCursor = SaveSpriteAsset("ui_plot_cursor", PixelArtFactory.GetPlotCursorSprite()),
                craftingBench = SaveSpriteAsset("prop_craftingbench", PixelArtFactory.GetCraftingBenchSprite()),
                restPost = SaveSpriteAsset("prop_restpost", PixelArtFactory.GetRestPostSprite())
            };

            Sprite uiSolid = SaveSpriteAsset("ui_solid", PixelArtFactory.GetSolidUiSprite());
            talkBubble = SaveSpriteAsset("ui_talk_bubble", PixelArtFactory.GetTalkBubbleSprite());
            Sprite uiPanel = SaveSpriteAsset("ui_panel", PixelArtFactory.GetUiPanelSprite(), border: new Vector4(4, 4, 4, 4));
            Sprite uiJoyRing = SaveSpriteAsset("ui_joy_ring", PixelArtFactory.GetCircleUiSprite("ui_joy_ring", 48, FrontierPalette.WithAlpha(FrontierPalette.SlatePanel, 0.55f), FrontierPalette.BrassBorder));
            Sprite uiJoyKnob = SaveSpriteAsset("ui_joy_knob", PixelArtFactory.GetCircleUiSprite("ui_joy_knob", 28, FrontierPalette.HearthGold, FrontierPalette.InkDark));

            // Create a dedicated URP 2D Sprite Lit material so zero renderers ever touch Default-Material.
            Material spriteLitMat = EnsureSpriteMaterial("Assets/Art/Generated/FrontierSpriteLit.mat", "Universal Render Pipeline/2D/Sprite-Lit-Default");
            Material spriteUnlitMat = EnsureSpriteMaterial("Assets/Art/Generated/FrontierSpriteUnlit.mat", "Universal Render Pipeline/2D/Sprite-Unlit-Default");

            // Open SampleScene and preserve baseline Main Camera, Global Light 2D, Global Volume.
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            CleanupPreviousBuildRoots(scene);

            // Ensure Main Camera has CinemachineBrain + PixelPerfectCamera (480x270 @ 16 PPU)
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                mainCam = camGo.AddComponent<Camera>();
            }
            mainCam.orthographic = true;
            mainCam.orthographicSize = 8.4375f; // 270 / (2 * 16)
            mainCam.backgroundColor = FrontierPalette.DeepPine;
            mainCam.allowMSAA = false;
            mainCam.allowDynamicResolution = false;
            mainCam.transform.position = new Vector3(0f, 0f, -10f);
            if (mainCam.GetComponent<AudioListener>() == null) mainCam.gameObject.AddComponent<AudioListener>();
            var ppCam = mainCam.GetComponent<PixelPerfectCamera>() ?? mainCam.gameObject.AddComponent<PixelPerfectCamera>();
            ppCam.assetsPPU = 16;
            ppCam.refResolutionX = 480;
            ppCam.refResolutionY = 270;
            ppCam.cropFrame = PixelPerfectCamera.CropFrame.None; // fill any phone aspect; no letter/pillar boxes
            var brain = mainCam.GetComponent<CinemachineBrain>() ?? mainCam.gameObject.AddComponent<CinemachineBrain>();
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;

            // Ensure Managers root
            var managersGo = new GameObject("GameSystems");
            var gameLoop = managersGo.AddComponent<FrontierGameLoop>();
            var gfxMgr = managersGo.AddComponent<GraphicsSettingsManager>();
            var audioMgr = managersGo.AddComponent<SynthAudioManager>();
            var feelMgr = managersGo.AddComponent<FeelManager>();
            var liveMgr = managersGo.AddComponent<FrontierLiveManager>();
            managersGo.AddComponent<FrontierSocialManager>();
            managersGo.AddComponent<FrontierLlmManager>();
            managersGo.AddComponent<FrontierDayCycleManager>();
            managersGo.AddComponent<FrontierSunLight>();
            var farmMgr = managersGo.AddComponent<FrontierFarmManager>();
            managersGo.AddComponent<FrontierGuildManager>();
            var impulseSrc = managersGo.AddComponent<CinemachineImpulseSource>();
            feelMgr.impulseSource = impulseSrc;

            // Assign URP tier assets via SerializedObject on GraphicsSettingsManager
            var soGfx = new SerializedObject(gfxMgr);
            soGfx.FindProperty("lowAsset").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Graphics/URP2D_Low.asset");
            soGfx.FindProperty("mediumAsset").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Graphics/URP2D_Medium.asset");
            soGfx.FindProperty("highAsset").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Graphics/URP2D_High.asset");
            soGfx.ApplyModifiedPropertiesWithoutUndo();

            // Build Oakhaven Village World + West Homestead (#19)
            var worldRoot = new GameObject("VillageWorld");
            BuildVillageGround(worldRoot.transform, new[] { grass0, grass1, grass2 }, new[] { dirt0, dirt1 }, cobble, spriteLitMat);
            BuildVillageProps(worldRoot.transform, cottage, homeSprites, pine, lanternPost, hearth, fence, spriteLitMat, spriteUnlitMat);
            BuildHomesteadZone(worldRoot.transform, farmMgr, cottage, pine, fence, farmSprites, spriteLitMat, spriteUnlitMat);

            // Build Hero Player
            var playerGo = BuildCharacter("HeroPlayer", new Vector3(0f, -1.6f, 0f), heroBody, heroHead, foot, heroScarf, shadow, spriteLitMat, sortBase: 20);
            var rb = playerGo.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            var playerCol = playerGo.AddComponent<CircleCollider2D>();
            playerCol.radius = 0.4f;
            var playerCtrl = playerGo.AddComponent<PlayerController2D>();

            // Build the 8-NPC vertical-slice cast at their home spots (persona cards in Assets/Data/Personas)
            var npcRoot = new GameObject("Villagers");
            npcRoot.transform.SetParent(worldRoot.transform, false);
            BuildNpc(npcRoot.transform, "Npc_Bram", BramForgeSpot, castBodies[CastLook.Bram], castHeads[CastLook.Bram], foot, shadow, spriteLitMat, spriteUnlitMat,
                NpcPersonaSeeds.Bram(), grantsBonusShard: false);
            BuildNpc(npcRoot.transform, "Npc_Mira", MiraTavernSpot, castBodies[CastLook.Mira], castHeads[CastLook.Mira], foot, shadow, spriteLitMat, spriteUnlitMat,
                NpcPersonaSeeds.Mira(), grantsBonusShard: true);
            BuildNpc(npcRoot.transform, "Npc_Aldric", AldricGuildSpot, castBodies[CastLook.Aldric], castHeads[CastLook.Aldric], foot, shadow, spriteLitMat, spriteUnlitMat,
                NpcPersonaSeeds.Aldric(), grantsBonusShard: false);
            BuildNpc(npcRoot.transform, "Npc_Lyra", LyraSquareSpot, castBodies[CastLook.Lyra], castHeads[CastLook.Lyra], foot, shadow, spriteLitMat, spriteUnlitMat,
                NpcPersonaSeeds.Lyra(), grantsBonusShard: false);
            BuildNpc(npcRoot.transform, "Npc_Pip", PipStallSpot, castBodies[CastLook.Pip], castHeads[CastLook.Pip], foot, shadow, spriteLitMat, spriteUnlitMat,
                NpcPersonaSeeds.Pip(), grantsBonusShard: false);
            // #36 raid adventurers, placed at their morning schedule slots (NpcScheduleAgent moves them from there).
            BuildNpc(npcRoot.transform, "Npc_Tobin", MorningSpot("tobin"), castBodies[CastLook.Tobin], castHeads[CastLook.Tobin], foot, shadow, spriteLitMat, spriteUnlitMat,
                NpcPersonaSeeds.Tobin(), grantsBonusShard: false);
            BuildNpc(npcRoot.transform, "Npc_Cassian", MorningSpot("cassian"), castBodies[CastLook.Cassian], castHeads[CastLook.Cassian], foot, shadow, spriteLitMat, spriteUnlitMat,
                NpcPersonaSeeds.Cassian(), grantsBonusShard: false);
            BuildNpc(npcRoot.transform, "Npc_Greta", MorningSpot("greta"), castBodies[CastLook.Greta], castHeads[CastLook.Greta], foot, shadow, spriteLitMat, spriteUnlitMat,
                NpcPersonaSeeds.Greta(), grantsBonusShard: false);

            // Build 5 Lantern Shard Pickups around the village square
            Vector3[] shardPositions =
            {
                new Vector3(-3.2f, -1.4f, 0f),
                new Vector3(3.4f, -1.4f, 0f),
                new Vector3(-4.5f, 2.5f, 0f),
                new Vector3(2.9f, 3.5f, 0f),
                new Vector3(0f, -4.4f, 0f)
            };
            for (int i = 0; i < shardPositions.Length; i++)
            {
                BuildLanternShard(worldRoot.transform, $"LanternShard_{i + 1}", shardPositions[i], lanternShard, shadow, spriteUnlitMat);
            }

            // Build Cinemachine 3 Virtual Camera + Rig
            var vcamGo = new GameObject("FrontierVirtualCamera");
            vcamGo.transform.position = new Vector3(0f, 0f, -10f);
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            vcam.Lens.OrthographicSize = 8.4375f;
            vcam.Lens.NearClipPlane = 0.1f;
            vcam.Lens.FarClipPlane = 50f;
            var composer = vcamGo.AddComponent<CinemachinePositionComposer>();
            composer.Damping = new Vector3(0.45f, 0.45f, 0f);
            composer.CameraDistance = 10f;
            vcamGo.AddComponent<CinemachineImpulseListener>();

            var rig = vcamGo.AddComponent<FrontierCameraRig>();
            rig.playerTarget = playerGo.transform;
            rig.virtualCamera = vcam;

            // Build EventSystem (New Input System UI Module) + uGUI Shell Canvas
            BuildEventSystem();
            BuildShellCanvas(feelMgr, uiSolid, uiPanel, uiJoyRing, uiJoyKnob);

            // Register SampleScene in Build Settings so SceneManager.LoadScene(0) works in Play Mode & Builds
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            // Cleanly enforce Android minSdk 25+ (Unity 6 minimum)
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        private static void CleanupPreviousBuildRoots(Scene scene)
        {
            string[] managedNames = { "GameSystems", "VillageWorld", "HeroPlayer", "FrontierVirtualCamera", "FrontierCanvas", "EventSystem", "CameraTargetAnchor" };
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var target in managedNames)
                {
                    if (root.name == target)
                    {
                        Object.DestroyImmediate(root);
                        break;
                    }
                }
            }
        }

        private static void BuildVillageGround(Transform parent, Sprite[] grass, Sprite[] dirt, Sprite cobble, Material mat)
        {
            var groundRoot = new GameObject("GroundTiles");
            groundRoot.transform.SetParent(parent, false);

            // One tiled renderer under the authored tiles so wide phones / camera edges never show void.
            var underlayGo = new GameObject("GrassUnderlay");
            underlayGo.transform.SetParent(groundRoot.transform, false);
            underlayGo.transform.position = new Vector3(-6f, 0f, 0.1f);
            var underlay = underlayGo.AddComponent<SpriteRenderer>();
            underlay.sprite = grass[0];
            underlay.sharedMaterial = mat;
            underlay.drawMode = SpriteDrawMode.Tiled;
            underlay.tileMode = SpriteTileMode.Continuous;
            underlay.size = new Vector2(84f, 44f);
            underlay.sortingOrder = -101;
            for (int y = -9; y <= 9; y++)
            for (int x = -26; x <= 15; x++)
            {
                bool isPlaza = (Mathf.Abs(x) <= 2 && Mathf.Abs(y) <= 2)
                    || (x >= 4 && x <= 9 && y >= 2 && y <= 4);
                bool isCrossPath = (Mathf.Abs(x) <= 1 && y >= -7 && y <= 6)
                    || (Mathf.Abs(y) <= 1 && x >= -13 && x <= 10)
                    || ((y == 1 || y == 2) && x >= -22 && x <= -13);
                Sprite tile;
                if (isPlaza) tile = cobble;
                else if (isCrossPath) tile = dirt[Mathf.Abs(x * 7 + y * 13) % dirt.Length];
                else tile = grass[Mathf.Abs(x * 11 + y * 5) % grass.Length];

                var tileGo = new GameObject($"Tile_{x}_{y}");
                tileGo.transform.SetParent(groundRoot.transform, false);
                tileGo.transform.position = new Vector3(x, y, 0f);
                var sr = tileGo.AddComponent<SpriteRenderer>();
                sr.sprite = tile;
                sr.sharedMaterial = mat;
                sr.sortingOrder = -100;
            }
        }

        private static void BuildVillageProps(Transform parent, Sprite cottage, HomeSpotSprites home, Sprite pine, Sprite lanternPost, Sprite hearth, Sprite fence, Material mat, Material unlitMat)
        {
            var propsRoot = new GameObject("VillageProps");
            propsRoot.transform.SetParent(parent, false);

            // Central Hearth Brazier + warm 2D point light
            var hearthGo = SpawnProp(propsRoot.transform, "VillageHearth", new Vector3(0f, 0.2f, 0f), hearth, mat, sortOrder: 5, addCollider: true);
            AddPointLight2D(hearthGo.transform, new Vector3(0f, 0.25f, 0f), FrontierPalette.HearthGold, 1.35f, 4.6f);

            // Home-spot buildings framing the square
            SpawnProp(propsRoot.transform, "Tavern_Mira", TavernPos, home.tavern, mat, sortOrder: 8, addCollider: true);
            SpawnProp(propsRoot.transform, "Barrel_1", TavernPos + new Vector3(-2.2f, -0.9f, 0f), home.barrel, mat, sortOrder: 9, addCollider: true);
            SpawnProp(propsRoot.transform, "Barrel_2", TavernPos + new Vector3(-2.9f, -1.05f, 0f), home.barrel, mat, sortOrder: 9, addCollider: true);

            // Adventurers Guild Hall Precinct (NE): Guild Hall, interactive Quest Board, Rank Ledger podium, banners (#20)
            var guildHallGo = SpawnProp(propsRoot.transform, "GuildHall_Aldric", GuildHallPos, home.guildHall, mat, sortOrder: 8, addCollider: true);
            AddPointLight2D(guildHallGo.transform, new Vector3(0f, -1.1f, 0f), FrontierPalette.HearthGold, 1.05f, 3.6f);
            var questBoardGo = SpawnProp(propsRoot.transform, "QuestBoard", GuildHallPos + new Vector3(2.2f, -0.9f, 0f), home.questBoard, mat, sortOrder: 9, addCollider: true);
            AddPointLight2D(questBoardGo.transform, new Vector3(0f, 0.55f, 0f), FrontierPalette.HearthGold, 0.85f, 2.8f);
            AttachStation(questBoardGo, HomesteadStationKind.GuildBoard, "BOUNTIES", 2.2f, unlitMat, new Vector3(0f, 1.2f, 0f));
            var rankLedgerGo = SpawnProp(propsRoot.transform, "GuildRankLedger", GuildHallPos + new Vector3(-2.1f, -0.9f, 0f), home.rankLedger, mat, sortOrder: 9, addCollider: true);
            AttachStation(rankLedgerGo, HomesteadStationKind.GuildLedger, "RANK", 2.0f, unlitMat, new Vector3(0f, 1.2f, 0f));
            SpawnProp(propsRoot.transform, "GuildBanner_L", GuildHallPos + new Vector3(-2.5f, 0.7f, 0f), home.guildBanner, mat, sortOrder: 10, addCollider: false);
            SpawnProp(propsRoot.transform, "GuildBanner_R", GuildHallPos + new Vector3(2.8f, 0.7f, 0f), home.guildBanner, mat, sortOrder: 10, addCollider: false);

            var forgeGo = SpawnProp(propsRoot.transform, "Forge_Bram", ForgePos, home.forge, mat, sortOrder: 12, addCollider: true);
            AddPointLight2D(forgeGo.transform, new Vector3(-0.5f, -0.9f, 0f), FrontierPalette.EmberOrange, 0.9f, 2.4f);
            SpawnProp(propsRoot.transform, "Anvil", BramForgeSpot + new Vector3(-0.2f, -1.2f, 0f), home.anvil, mat, sortOrder: 13, addCollider: true);

            SpawnProp(propsRoot.transform, "Cottage_Pip", PipCottagePos, cottage, mat, sortOrder: 12, addCollider: true);
            var herbStallGo = SpawnProp(propsRoot.transform, "HerbStall_Pip", HerbStallPos, home.herbStall, mat, sortOrder: 13, addCollider: true);
            AttachStation(herbStallGo, HomesteadStationKind.PipShop, "SHOP", 2.1f, unlitMat, new Vector3(0f, 1.15f, 0f));

            // Lantern posts with toggleable 2D point lights (respects GraphicsSettingsManager Low/Med/High)
            Vector3[] postCoords = { new Vector3(-2.6f, 2.2f, 0f), new Vector3(2.6f, 2.2f, 0f), new Vector3(-2.6f, -2.5f, 0f), new Vector3(2.6f, -2.5f, 0f) };
            for (int i = 0; i < postCoords.Length; i++)
            {
                var lp = SpawnProp(propsRoot.transform, $"LanternPost_{i + 1}", postCoords[i], lanternPost, mat, sortOrder: 10, addCollider: false);
                AddPointLight2D(lp.transform, new Vector3(0.18f, 0.35f, 0f), FrontierPalette.HearthGold, 1.05f, 3.6f);
            }

            // Pine tree perimeter (west road gateway left open for West Homestead path)
            Vector3[] pineCoords =
            {
                new Vector3(-11.5f, 6.2f, 0f), new Vector3(-9.5f, 6.6f, 0f), new Vector3(-3.2f, 6.4f, 0f),
                new Vector3(3.2f, 6.4f, 0f), new Vector3(9.5f, 6.6f, 0f), new Vector3(11.5f, 6.2f, 0f),
                new Vector3(-11.8f, 3.0f, 0f), new Vector3(11.8f, 1.5f, 0f),
                new Vector3(-11.5f, -6.2f, 0f), new Vector3(-9.2f, -6.5f, 0f), new Vector3(9.2f, -6.5f, 0f), new Vector3(11.5f, -6.2f, 0f)
            };
            for (int i = 0; i < pineCoords.Length; i++)
            {
                SpawnProp(propsRoot.transform, $"PineTree_{i + 1}", pineCoords[i], pine, mat, sortOrder: 14, addCollider: false);
            }

            // Timber fences along north/south road edges
            for (int x = -8; x <= 8; x += 2)
            {
                if (Mathf.Abs(x) <= 2) continue;
                SpawnProp(propsRoot.transform, $"FenceN_{x}", new Vector3(x, 5.5f, 0f), fence, mat, sortOrder: 6, addCollider: false);
                SpawnProp(propsRoot.transform, $"FenceS_{x}", new Vector3(x, -6.0f, 0f), fence, mat, sortOrder: 6, addCollider: false);
            }
        }

        private static void BuildHomesteadZone(Transform parent, FrontierFarmManager farmMgr, Sprite cottage, Sprite pine, Sprite fence, FarmSprites farm, Material litMat, Material unlitMat)
        {
            var homesteadRoot = new GameObject("HomesteadRoot");
            homesteadRoot.transform.SetParent(parent, false);

            // Player homestead cabin + warm porch light
            var cabinGo = SpawnProp(homesteadRoot.transform, "HomesteadCottage", HomesteadCottagePos, cottage, litMat, sortOrder: 8, addCollider: true);
            AddPointLight2D(cabinGo.transform, new Vector3(0f, -1.1f, 0f), FrontierPalette.HearthGold, 1.0f, 3.4f);

            // Crafting bench (herbs -> potions/buffs)
            var benchGo = SpawnProp(homesteadRoot.transform, "CraftingBench", CraftingBenchPos, farm.craftingBench, litMat, sortOrder: 12, addCollider: true);
            AttachStation(benchGo, HomesteadStationKind.CraftingBench, "CRAFT", 2.0f, unlitMat, new Vector3(0f, 1.15f, 0f));

            // Rest post (day skip -> timestamp-delta crop catch-up)
            var restGo = SpawnProp(homesteadRoot.transform, "HomesteadRestPost", RestPostPos, farm.restPost, litMat, sortOrder: 12, addCollider: true);
            AddPointLight2D(restGo.transform, new Vector3(0f, 0.35f, 0f), FrontierPalette.HearthGold, 0.95f, 3.2f);
            AttachStation(restGo, HomesteadStationKind.RestBed, "REST", 1.9f, unlitMat, new Vector3(0f, 1.2f, 0f));

            // Timber fences & western pines framing the homestead meadow
            for (int x = -22; x <= -14; x += 2)
            {
                if (x != -18 && x != -20)
                    SpawnProp(homesteadRoot.transform, $"HomesteadFenceN_{x}", new Vector3(x, 5.5f, 0f), fence, litMat, sortOrder: 6, addCollider: false);
                SpawnProp(homesteadRoot.transform, $"HomesteadFenceS_{x}", new Vector3(x, -5.4f, 0f), fence, litMat, sortOrder: 6, addCollider: false);
            }
            Vector3[] westPines =
            {
                new Vector3(-24.2f, 5.5f, 0f),
                new Vector3(-24.5f, 1.5f, 0f),
                new Vector3(-24.2f, -4.8f, 0f),
                new Vector3(-14.2f, -5.8f, 0f)
            };
            for (int i = 0; i < westPines.Length; i++)
            {
                SpawnProp(homesteadRoot.transform, $"HomesteadPine_{i + 1}", westPines[i], pine, litMat, sortOrder: 14, addCollider: false);
            }

            // Pre-baked 8x4 chunked plot renderers (zero per-plot MonoBehaviours; driven purely on-mutation)
            var plotsRootGo = new GameObject("FarmPlots");
            plotsRootGo.transform.SetParent(homesteadRoot.transform, false);

            farmMgr.plotGridOrigin = new Vector2(-21.5f, -3.5f);
            farmMgr.plotCellSize = 1.0f;
            farmMgr.chunksX = ChunkedFarmGrid.DefaultChunksX;
            farmMgr.chunksY = ChunkedFarmGrid.DefaultChunksY;
            farmMgr.plotsRoot = plotsRootGo.transform;
            farmMgr.spriteLitMaterial = litMat;
            farmMgr.spriteUnlitMaterial = unlitMat;
            farmMgr.soilUntilledSprite = farm.soilUntilled;
            farmMgr.soilTilledSprite = farm.soilTilled;
            farmMgr.soilWateredSprite = farm.soilWatered;
            farmMgr.cropStage1Sprite = farm.cropStage1;
            farmMgr.cropStage2Sprite = farm.cropStage2;
            farmMgr.cropStage3Sprite = farm.cropStage3;
            farmMgr.cropMoonmintMatureSprite = farm.cropMoonmintMature;
            farmMgr.cropSunpetalMatureSprite = farm.cropSunpetalMature;
            farmMgr.cropEmberrootMatureSprite = farm.cropEmberrootMature;
            farmMgr.plotCursorSprite = farm.plotCursor;

            int width = farmMgr.chunksX * FarmChunk.Size;
            int height = farmMgr.chunksY * FarmChunk.Size;
            for (int gy = 0; gy < height; gy++)
            for (int gx = 0; gx < width; gx++)
            {
                var slotGo = new GameObject($"Plot_{gx}_{gy}");
                slotGo.transform.SetParent(plotsRootGo.transform, false);
                slotGo.transform.position = farmMgr.PlotToWorld(gx, gy);
                var soilSr = slotGo.AddComponent<SpriteRenderer>();
                soilSr.sprite = farm.soilUntilled;
                soilSr.sharedMaterial = litMat;
                soilSr.sortingOrder = -90;

                var cropGo = new GameObject("Crop");
                cropGo.transform.SetParent(slotGo.transform, false);
                cropGo.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                var cropSr = cropGo.AddComponent<SpriteRenderer>();
                cropSr.sharedMaterial = litMat;
                cropSr.sortingOrder = 4;
                cropSr.enabled = false;
            }

            var cursorGo = new GameObject("PlotCursor");
            cursorGo.transform.SetParent(plotsRootGo.transform, false);
            var cursorSr = cursorGo.AddComponent<SpriteRenderer>();
            cursorSr.sprite = farm.plotCursor;
            cursorSr.sharedMaterial = unlitMat;
            cursorSr.sortingOrder = 15;
            cursorSr.enabled = false;
            farmMgr.plotCursorRenderer = cursorSr;
        }

        private static void AttachStation(GameObject target, HomesteadStationKind kind, string label, float radius, Material unlitMat, Vector3 promptOffset)
        {
            var promptGo = MakeSpriteChild(target.transform, "StationPrompt", talkBubble, unlitMat, promptOffset, 45);
            promptGo.SetActive(false);
            var st = target.AddComponent<HomesteadStation>();
            st.stationKind = kind;
            st.actionLabel = label;
            st.interactRadius = radius;
            st.promptIndicator = promptGo.transform;
        }

        private static GameObject SpawnProp(Transform parent, string name, Vector3 pos, Sprite sprite, Material mat, int sortOrder, bool addCollider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = mat;
            sr.sortingOrder = sortOrder;
            if (addCollider)
            {
                var box = go.AddComponent<BoxCollider2D>();
                box.size = new Vector2(sprite.bounds.size.x * 0.72f, sprite.bounds.size.y * 0.42f);
                box.offset = new Vector2(0f, -sprite.bounds.size.y * 0.2f);
            }
            return go;
        }

        private static void AddPointLight2D(Transform parent, Vector3 localPos, Color color, float intensity, float outerRadius)
        {
            var lGo = new GameObject("PointLight2D");
            lGo.transform.SetParent(parent, false);
            lGo.transform.localPosition = localPos;
            var l2d = lGo.AddComponent<Light2D>();
            l2d.lightType = Light2D.LightType.Point;
            l2d.color = color;
            l2d.intensity = intensity;
            l2d.pointLightInnerRadius = outerRadius * 0.25f;
            l2d.pointLightOuterRadius = outerRadius;
            l2d.falloffIntensity = 0.65f;
        }

        private static GameObject BuildCharacter(string name, Vector3 pos, Sprite body, Sprite head, Sprite foot, Sprite scarf, Sprite shadow, Material mat, int sortBase)
        {
            var root = new GameObject(name);
            root.transform.position = pos;
            var visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(root.transform, false);

            var shGo = MakeSpriteChild(visualRoot.transform, "GroundShadow", shadow, mat, new Vector3(0f, -0.44f, 0f), sortBase - 2);
            var lFoot = MakeSpriteChild(visualRoot.transform, "LeftFoot", foot, mat, new Vector3(-0.18f, -0.34f, 0f), sortBase);
            var rFoot = MakeSpriteChild(visualRoot.transform, "RightFoot", foot, mat, new Vector3(0.18f, -0.34f, 0f), sortBase);
            var bodyGo = MakeSpriteChild(visualRoot.transform, "Body", body, mat, new Vector3(0f, 0f, 0f), sortBase + 1);
            var headGo = MakeSpriteChild(visualRoot.transform, "Head", head, mat, new Vector3(0f, 0.56f, 0f), sortBase + 2);
            GameObject scarfGo = scarf != null ? MakeSpriteChild(bodyGo.transform, "Scarf", scarf, mat, new Vector3(-0.34f, 0.16f, 0f), sortBase) : null;

            var motion = root.AddComponent<CharacterMotion2D>();
            motion.visualRoot = visualRoot.transform;
            motion.bodyTransform = bodyGo.transform;
            motion.headTransform = headGo.transform;
            motion.leftFootTransform = lFoot.transform;
            motion.rightFootTransform = rFoot.transform;
            motion.scarfTransform = scarfGo != null ? scarfGo.transform : null;
            return root;
        }

        private static Vector3 MorningSpot(string npcId)
        {
            Vector2 p = ProjectFrontier.World.NpcScheduleTable.GetTargetWorldPosition(npcId, ProjectFrontier.World.DayPhase.Morning);
            return new Vector3(p.x, p.y, 0f);
        }

        private static void BuildNpc(Transform parent, string name, Vector3 pos, Sprite body, Sprite head, Sprite foot, Sprite shadow, Material litMat, Material unlitMat,
            NpcPersona persona, bool grantsBonusShard)
        {
            var npcGo = BuildCharacter(name, pos, body, head, foot, null, shadow, litMat, sortBase: 18);
            npcGo.transform.SetParent(parent, true);

            // Pixel-art speech bubble talk indicator (world-space TMP smears at 480x270).
            var promptGo = MakeSpriteChild(npcGo.transform, "TalkPrompt", talkBubble, unlitMat, new Vector3(0f, 1.3f, 0f), 45);

            var npc = npcGo.AddComponent<VillageNpc>();
            npc.persona = persona;
            npc.grantsBonusShardOnFirstTalk = grantsBonusShard;
            npc.portraitHeadSprite = head;
            npc.portraitBodySprite = body;
            npc.accentColor = VillageNpc.ResolveDefaultAccent(persona != null ? persona.npcId : name);
            npc.promptIndicator = promptGo.transform;
            npcGo.AddComponent<NpcScheduleAgent>();
        }

        private static void BuildLanternShard(Transform parent, string name, Vector3 pos, Sprite sprite, Sprite shadow, Material unlitMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            MakeSpriteChild(go.transform, "Shadow", shadow, unlitMat, new Vector3(0f, -0.45f, 0f), 15);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = unlitMat;
            sr.sortingOrder = 16;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.55f;
            go.AddComponent<LanternShardPickup>();
            AddPointLight2D(go.transform, Vector3.zero, FrontierPalette.HearthGold, 0.85f, 2.4f);
        }

        private static GameObject MakeSpriteChild(Transform parent, string name, Sprite sprite, Material mat, Vector3 localPos, int sortOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = mat;
            sr.sortingOrder = sortOrder;
            return go;
        }

        private static void BuildEventSystem()
        {
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }

        private static void BuildShellCanvas(FeelManager feelMgr, Sprite uiSolid, Sprite uiPanel, Sprite uiJoyRing, Sprite uiJoyKnob)
        {
            var canvasGo = new GameObject("FrontierCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var shell = canvasGo.AddComponent<FrontierShellUI>();

            // 1. TITLE SCREEN (live village visible behind soft scrim)
            var titleRoot = CreateFullRect(canvasGo.transform, "TitleScreen");
            var titleScrim = CreateImage(titleRoot.transform, "TitleScrim", uiSolid, FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0.42f), raycast: false);
            StretchFill(titleScrim.rectTransform);

            var titleBanner = CreateImage(titleRoot.transform, "TitleCard", uiPanel, FrontierPalette.WithAlpha(FrontierPalette.SlatePanel, 0.88f), raycast: false);
            titleBanner.type = UnityEngine.UI.Image.Type.Sliced;
            SetAnchored(titleBanner.rectTransform, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 150f));

            var titleTxt = CreateStyledTmp(titleBanner.transform, "GameTitleText", "PROJECT FRONTIER", 54f, FrontierPalette.HearthGold, TextAlignmentOptions.Center);
            titleTxt.textWrappingMode = TextWrappingModes.NoWrap;
            SetAnchored(titleTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(720f, 76f));
            var subtitleTxt = CreateStyledTmp(titleBanner.transform, "SubtitleText", "OAKHAVEN VILLAGE · 16-PPU ANDROID VERTICAL SLICE", 18f, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
            SetAnchored(subtitleTxt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(720f, 30f));

            var startBtn = CreateStyledButton(titleRoot.transform, "TitleStartButton", uiPanel, "TAP OR PRESS ANY KEY TO START", 24f, FrontierPalette.WithAlpha(FrontierPalette.SlatePanel, 0.88f), FrontierPalette.CreamParchment, out var startLabel);
            SetAnchored(startBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.24f), new Vector2(0.5f, 0.24f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 68f));

            shell.titleRoot = titleRoot;
            shell.titlePromptText = startLabel;
            shell.titleStartButton = startBtn;

            // 2. GAMEPLAY HUD
            var hudRoot = CreateFullRect(canvasGo.transform, "GameplayHUD");
            shell.hudRoot = hudRoot;

            // Top-Left Goal & Progress Card
            var goalCard = CreateImage(hudRoot.transform, "GoalCard", uiPanel, FrontierPalette.WithAlpha(FrontierPalette.SlatePanel, 0.90f), raycast: false);
            goalCard.type = UnityEngine.UI.Image.Type.Sliced;
            SetAnchored(goalCard.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(430f, 108f));

            shell.goalText = CreateStyledTmp(goalCard.transform, "GoalText", "LANTERNS 0/5 · LIGHT THE HEARTH", 20f, FrontierPalette.HearthGold, TextAlignmentOptions.Left);
            shell.goalText.textWrappingMode = TextWrappingModes.NoWrap;
            shell.goalText.enableAutoSizing = true;
            shell.goalText.fontSizeMin = 14f;
            shell.goalText.fontSizeMax = 20f;
            SetAnchored(shell.goalText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(-28f, 32f));

            var barBg = CreateImage(goalCard.transform, "ProgressBarBg", uiSolid, FrontierPalette.InkDark, raycast: false);
            SetAnchored(barBg.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(-28f, 16f));
            var barFill = CreateImage(barBg.transform, "ProgressBarFill", uiSolid, FrontierPalette.HearthGold, raycast: false);
            barFill.type = UnityEngine.UI.Image.Type.Filled;
            barFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            barFill.fillAmount = 0f;
            StretchFill(barFill.rectTransform, 2f, 2f);
            shell.progressFillImage = barFill;

            shell.timerText = CreateStyledTmp(goalCard.transform, "TimerText", "DAY 1 \u00B7 MORNING 06:00", 18f, FrontierPalette.CreamParchment, TextAlignmentOptions.Left);
            shell.timerText.textWrappingMode = TextWrappingModes.NoWrap;
            shell.timerText.enableAutoSizing = false;
            SetAnchored(shell.timerText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(14f, 10f), new Vector2(-28f, 28f));

            // Top-Right Controls (GFX Badge + Pause)
            var gfxBtn = CreateStyledButton(hudRoot.transform, "HudGfxButton", uiPanel, "GFX: LOW", 18f, FrontierPalette.SlatePanel, FrontierPalette.HearthGold, out var gfxLbl);
            SetAnchored(gfxBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-150f, -20f), new Vector2(150f, 54f));
            shell.hudSettingsButton = gfxBtn;
            shell.presetBadgeText = gfxLbl;

            var pauseBtn = CreateStyledButton(hudRoot.transform, "HudPauseButton", uiPanel, "PAUSE", 18f, FrontierPalette.SlatePanel, FrontierPalette.CreamParchment, out _);
            SetAnchored(pauseBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(114f, 54f));
            shell.hudPauseButton = pauseBtn;

            // Touch controls live in a safe-area container (#35) so notches, rounded corners and the gesture bar
            // never cover them. Built before the chatbox / farm / guild UI so those later siblings win raycasts.
            var touchSafe = CreateFullRect(hudRoot.transform, "TouchSafeArea");
            touchSafe.AddComponent<ProjectFrontier.TouchInput.SafeAreaFitter>();

            // Floating joystick: transparent movement zone = lower-left 40% x 60% of the safe area.
            // Touching anywhere in it moves the ring under the thumb; release returns it to rest.
            var joyZone = CreateImage(touchSafe.transform, "TouchJoystickZone", uiSolid, new Color(1f, 1f, 1f, 0f), raycast: true);
            SetAnchored(joyZone.rectTransform, Vector2.zero, new Vector2(0.4f, 0.6f), Vector2.zero, Vector2.zero, Vector2.zero);

            // Ring 176 (was 150); rest bottom-left corner at (150, 120) instead of (36, 34).
            const float joySize = 176f;
            var joyBg = CreateImage(joyZone.transform, "TouchJoystickBg", uiJoyRing, Color.white, raycast: false);
            SetAnchored(joyBg.rectTransform, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(150f + joySize * 0.5f, 120f + joySize * 0.5f), new Vector2(joySize, joySize));
            var joyKnob = CreateImage(joyBg.transform, "TouchJoystickKnob", uiJoyKnob, Color.white, raycast: false);
            SetAnchored(joyKnob.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f * joySize / 150f, 64f * joySize / 150f));
            var joyCtrl = joyZone.gameObject.AddComponent<VirtualJoystickUI>();
            joyCtrl.zone = joyZone.rectTransform;
            joyCtrl.background = joyBg.rectTransform;
            joyCtrl.handle = joyKnob.rectTransform;
            joyCtrl.maxRadius = 46f * joySize / 150f;   // same 46/150 travel ratio as before -> same feel
            joyCtrl.restPosition = joyBg.rectTransform.anchoredPosition;
            joyCtrl.floating = true;
            shell.touchJoystickRoot = joyZone.gameObject;

            // Bottom-Right Touch Interact Button (inside the safe area)
            var talkBtn = CreateStyledButton(touchSafe.transform, "TouchInteractButton", uiPanel, "TALK", 22f, FrontierPalette.FrontierTeal, FrontierPalette.CreamParchment, out var talkLbl);
            SetAnchored(talkBtn.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-36f, 44f), new Vector2(148f, 92f));
            shell.hudInteractButton = talkBtn;
            shell.hudInteractLabel = talkLbl;

            // Hybrid NPC Chatbox (#14: portrait + mood + 2-3 quick-reply chips + free-text input bar)
            BuildHybridChatbox(hudRoot.transform, shell, uiSolid, uiPanel);

            // Homestead Satchel, Crafting Bench & Pip's Shop UI + Gold/Seed/Buff HUD strip (#19)
            BuildFarmUi(canvasGo, hudRoot.transform, uiSolid, uiPanel);

            // Adventurers Guild Quest Board & Rank Ledger UI + top-left HUD Rank strip (#20)
            BuildGuildUi(canvasGo, hudRoot.transform, uiSolid, uiPanel);

            // 3. PAUSE & GRAPHICS/AUDIO SETTINGS SCREEN
            var pauseRoot = CreateFullRect(canvasGo.transform, "PauseScreen");
            var pauseScrim = CreateImage(pauseRoot.transform, "PauseScrim", uiSolid, FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0.72f), raycast: true);
            StretchFill(pauseScrim.rectTransform);

            var pauseCard = CreateImage(pauseRoot.transform, "PauseCard", uiPanel, FrontierPalette.SlatePanel, raycast: true);
            pauseCard.type = UnityEngine.UI.Image.Type.Sliced;
            SetAnchored(pauseCard.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 600f));

            var pauseHeader = CreateStyledTmp(pauseCard.transform, "PauseTitle", "PAUSED · SETTINGS & GRAPHICS", 30f, FrontierPalette.HearthGold, TextAlignmentOptions.Center);
            SetAnchored(pauseHeader.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(620f, 42f));

            // Graphics Preset Buttons row
            shell.presetLowButton = CreateStyledButton(pauseCard.transform, "PresetLowBtn", uiPanel, "LOW", 18f, FrontierPalette.SlatePanel, FrontierPalette.CreamParchment, out _);
            SetAnchored(shell.presetLowButton.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-216f, -74f), new Vector2(132f, 46f));
            shell.presetMedButton = CreateStyledButton(pauseCard.transform, "PresetMedBtn", uiPanel, "MEDIUM", 18f, FrontierPalette.SlatePanel, FrontierPalette.CreamParchment, out _);
            SetAnchored(shell.presetMedButton.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-72f, -74f), new Vector2(132f, 46f));
            shell.presetHighButton = CreateStyledButton(pauseCard.transform, "PresetHighBtn", uiPanel, "HIGH", 18f, FrontierPalette.SlatePanel, FrontierPalette.CreamParchment, out _);
            SetAnchored(shell.presetHighButton.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(72f, -74f), new Vector2(132f, 46f));
            shell.presetCustomButton = CreateStyledButton(pauseCard.transform, "PresetCustomBtn", uiPanel, "CUSTOM", 18f, FrontierPalette.SlatePanel, FrontierPalette.CreamParchment, out _);
            SetAnchored(shell.presetCustomButton.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(216f, -74f), new Vector2(132f, 46f));

            shell.presetDetailsText = CreateStyledTmp(pauseCard.transform, "PresetDetails", "LOW · 30 FPS · 2D Lights: OFF · PostFX: OFF · FX: 25%", 15f, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
            SetAnchored(shell.presetDetailsText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(640f, 28f));

            // Custom Toggles 2x2 Grid (FPS, 2D Lights, Post-FX, Particle Density)
            var customGrp = new GameObject("CustomGraphicsGroup", typeof(RectTransform));
            customGrp.transform.SetParent(pauseCard.transform, false);
            SetAnchored(customGrp.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -162f), new Vector2(600f, 92f));
            shell.customGraphicsGroup = customGrp;
            shell.customFpsButton = CreateStyledButton(customGrp.transform, "CustomFpsBtn", uiPanel, "FPS: 30", 16f, FrontierPalette.DeepPine, FrontierPalette.CreamParchment, out shell.customFpsLabel);
            SetAnchored(shell.customFpsButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-148f, 23f), new Vector2(284f, 40f));
            shell.customLightsButton = CreateStyledButton(customGrp.transform, "CustomLightsBtn", uiPanel, "2D LIGHTS: OFF", 16f, FrontierPalette.DeepPine, FrontierPalette.CreamParchment, out shell.customLightsLabel);
            SetAnchored(shell.customLightsButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(148f, 23f), new Vector2(284f, 40f));
            shell.customPostFxButton = CreateStyledButton(customGrp.transform, "CustomPostFxBtn", uiPanel, "POST-FX: OFF", 16f, FrontierPalette.DeepPine, FrontierPalette.CreamParchment, out shell.customPostFxLabel);
            SetAnchored(shell.customPostFxButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-148f, -23f), new Vector2(284f, 40f));
            shell.customParticlesButton = CreateStyledButton(customGrp.transform, "CustomParticlesBtn", uiPanel, "PARTICLES: 25%", 16f, FrontierPalette.DeepPine, FrontierPalette.CreamParchment, out shell.customParticlesLabel);
            SetAnchored(shell.customParticlesButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(148f, -23f), new Vector2(284f, 40f));

            // Music & SFX Sliders
            shell.musicSlider = CreateStyledSlider(pauseCard.transform, "MusicSlider", "AMBIENT / MUSIC VOL", uiSolid, new Vector2(0f, -284f));
            shell.sfxSlider = CreateStyledSlider(pauseCard.transform, "SfxSlider", "SFX VOL", uiSolid, new Vector2(0f, -356f));

            // Pause Navigation Buttons
            shell.resumeButton = CreateStyledButton(pauseCard.transform, "ResumeBtn", uiPanel, "RESUME", 22f, FrontierPalette.FrontierTeal, FrontierPalette.CreamParchment, out _);
            SetAnchored(shell.resumeButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 34f), new Vector2(175f, 58f));
            shell.pauseRestartButton = CreateStyledButton(pauseCard.transform, "PauseRestartBtn", uiPanel, "RESTART", 22f, FrontierPalette.SlatePanel, FrontierPalette.HearthGold, out _);
            SetAnchored(shell.pauseRestartButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(175f, 58f));
            shell.pauseTitleButton = CreateStyledButton(pauseCard.transform, "PauseTitleBtn", uiPanel, "TITLE", 22f, FrontierPalette.SlatePanel, FrontierPalette.CreamParchment, out _);
            SetAnchored(shell.pauseTitleButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(190f, 34f), new Vector2(175f, 58f));
            shell.pauseRoot = pauseRoot;

            // 4. END SCREEN (Won / Lost)
            var endRoot = CreateFullRect(canvasGo.transform, "EndScreen");
            var endScrim = CreateImage(endRoot.transform, "EndScrim", uiSolid, FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0.72f), raycast: true);
            StretchFill(endScrim.rectTransform);
            var endCard = CreateImage(endRoot.transform, "EndCard", uiPanel, FrontierPalette.SlatePanel, raycast: true);
            endCard.type = UnityEngine.UI.Image.Type.Sliced;
            SetAnchored(endCard.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 360f));

            shell.endTitleText = CreateStyledTmp(endCard.transform, "EndTitleText", "OAKHAVEN HEARTH LIT!", 38f, FrontierPalette.HearthGold, TextAlignmentOptions.Center);
            SetAnchored(shell.endTitleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(580f, 56f));
            shell.endStatsText = CreateStyledTmp(endCard.transform, "EndStatsText", "LANTERNS: 5/5", 20f, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
            SetAnchored(shell.endStatsText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(580f, 132f));

            shell.endRestartButton = CreateStyledButton(endCard.transform, "EndRestartBtn", uiPanel, "PLAY AGAIN", 22f, FrontierPalette.FrontierTeal, FrontierPalette.CreamParchment, out _);
            SetAnchored(shell.endRestartButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-118f, 36f), new Vector2(204f, 60f));
            shell.endTitleButton = CreateStyledButton(endCard.transform, "EndTitleBtn", uiPanel, "TITLE", 22f, FrontierPalette.SlatePanel, FrontierPalette.HearthGold, out _);
            SetAnchored(shell.endTitleButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(118f, 36f), new Vector2(204f, 60f));
            shell.endRoot = endRoot;

            // 5. FEEL OVERLAYS (Flash + Milestone Banner + 0.3s Fade)
            var flashImg = CreateImage(canvasGo.transform, "MilestoneFlash", uiSolid, FrontierPalette.WithAlpha(FrontierPalette.HearthGold, 0f), raycast: false);
            StretchFill(flashImg.rectTransform);
            flashImg.gameObject.SetActive(false);

            var bannerImg = CreateImage(canvasGo.transform, "MilestoneBanner", uiPanel, FrontierPalette.SlatePanel, raycast: false);
            bannerImg.type = UnityEngine.UI.Image.Type.Sliced;
            SetAnchored(bannerImg.rectTransform, new Vector2(0.5f, 0.78f), new Vector2(0.5f, 0.78f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 88f));
            var bannerTmp = CreateStyledTmp(bannerImg.transform, "MilestoneBannerText", "VILLAGE LIT!", 38f, FrontierPalette.HearthGold, TextAlignmentOptions.Center);
            StretchFill(bannerTmp.rectTransform, 10f, 10f);
            bannerImg.gameObject.SetActive(false);

            var fadeImg = CreateImage(canvasGo.transform, "TransitionFade", uiSolid, FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0f), raycast: false);
            StretchFill(fadeImg.rectTransform);
            fadeImg.gameObject.SetActive(false);

            feelMgr.flashOverlay = flashImg;
            feelMgr.floatingTextMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Generated/TmpUiOutline.mat");
            feelMgr.milestoneBannerRoot = bannerImg.rectTransform;
            feelMgr.milestoneBannerText = bannerTmp;
            shell.fadeOverlay = fadeImg;
        }

        private static GameObject CreateFullRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            StretchFill(go.GetComponent<RectTransform>());
            return go;
        }

        private static UnityEngine.UI.Image CreateImage(Transform parent, string name, Sprite sprite, Color color, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        private static TextMeshProUGUI CreateStyledTmp(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = FontStyles.Bold;
            tmp.characterSpacing = 3.5f;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.fontSharedMaterial = EnsureOutlinedTmpMaterial(tmp.font, "Assets/Art/Generated/TmpUiOutline.mat", 0.18f);
            return tmp;
        }

        private static void BuildHybridChatbox(Transform hudParent, FrontierShellUI shell, Sprite uiSolid, Sprite uiPanel)
        {
            var dlgPanel = CreateImage(hudParent, "NpcChatbox", uiPanel, FrontierPalette.WithAlpha(FrontierPalette.SlatePanel, 0.96f), raycast: true);
            dlgPanel.type = UnityEngine.UI.Image.Type.Sliced;
            SetAnchored(dlgPanel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(920f, 316f));
            shell.dialogueRoot = dlgPanel.gameObject;

            var dlgBackdrop = CreateImage(dlgPanel.transform, "ChatboxBacking", uiSolid, FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0.96f), raycast: false);
            StretchFill(dlgBackdrop.rectTransform, 4f, 4f);

            var chatbox = dlgPanel.gameObject.AddComponent<HybridChatboxUI>();
            chatbox.panelRect = dlgPanel.rectTransform;
            chatbox.restingBottomY = 18f;
            shell.hybridChatbox = chatbox;

            // 1. Header Row (speaker name, standing pill, delta toast, mood badge, close button)
            var headerGo = new GameObject("HeaderRow", typeof(RectTransform));
            headerGo.transform.SetParent(dlgPanel.transform, false);
            SetAnchored(headerGo.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(-32f, 38f));

            var speakerTxt = CreateStyledTmp(headerGo.transform, "SpeakerName", "VILLAGER", 20f, FrontierPalette.HearthGold, TextAlignmentOptions.Left);
            speakerTxt.textWrappingMode = TextWrappingModes.NoWrap;
            speakerTxt.overflowMode = TextOverflowModes.Truncate;
            speakerTxt.enableAutoSizing = true;
            speakerTxt.fontSizeMin = 14f;
            speakerTxt.fontSizeMax = 20f;
            SetAnchored(speakerTxt.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(360f, 34f));
            chatbox.speakerNameText = speakerTxt;
            shell.dialogueSpeakerText = speakerTxt;

            var standingBg = CreateImage(headerGo.transform, "StandingBadge", uiPanel, FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0.88f), raycast: false);
            standingBg.type = UnityEngine.UI.Image.Type.Sliced;
            SetAnchored(standingBg.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(368f, 0f), new Vector2(124f, 28f));
            var standingTxt = CreateStyledTmp(standingBg.transform, "StandingLabel", "NEUTRAL", 13f, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
            standingTxt.textWrappingMode = TextWrappingModes.NoWrap;
            standingTxt.enableAutoSizing = true;
            standingTxt.fontSizeMin = 10f;
            standingTxt.fontSizeMax = 13f;
            StretchFill(standingTxt.rectTransform, 6f, 2f);
            chatbox.standingBadgeText = standingTxt;

            var deltaTxt = CreateStyledTmp(headerGo.transform, "DeltaToast", string.Empty, 13f, FrontierPalette.HearthGold, TextAlignmentOptions.Left);
            deltaTxt.textWrappingMode = TextWrappingModes.NoWrap;
            deltaTxt.overflowMode = TextOverflowModes.Truncate;
            deltaTxt.enableAutoSizing = true;
            deltaTxt.fontSizeMin = 10f;
            deltaTxt.fontSizeMax = 13f;
            SetAnchored(deltaTxt.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(112f, 0f), new Vector2(-772f, 28f));
            chatbox.deltaToastText = deltaTxt;

            var shopBtn = CreateStyledButton(headerGo.transform, "ShopButton", uiPanel, "SHOP", 14f, FrontierPalette.HerbOlive, FrontierPalette.CreamParchment, out var shopLbl);
            SetAnchored(shopBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(86f, 30f));
            shopBtn.gameObject.SetActive(false);
            chatbox.shopButton = shopBtn;
            chatbox.shopButtonLabel = shopLbl;

            var moodBg = CreateImage(headerGo.transform, "MoodBadge", uiPanel, FrontierPalette.ForgeSoot, raycast: false);
            moodBg.type = UnityEngine.UI.Image.Type.Sliced;
            SetAnchored(moodBg.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-54f, 0f), new Vector2(118f, 30f));
            var moodTxt = CreateStyledTmp(moodBg.transform, "MoodLabel", "NEUTRAL", 13f, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
            moodTxt.textWrappingMode = TextWrappingModes.NoWrap;
            moodTxt.enableAutoSizing = true;
            moodTxt.fontSizeMin = 10f;
            moodTxt.fontSizeMax = 13f;
            StretchFill(moodTxt.rectTransform, 6f, 2f);
            chatbox.moodBadgeBackground = moodBg;
            chatbox.moodBadgeText = moodTxt;

            var closeBtn = CreateStyledButton(headerGo.transform, "CloseButton", uiPanel, "X", 18f, FrontierPalette.WithAlpha(FrontierPalette.DuskAlert, 0.85f), FrontierPalette.CreamParchment, out _);
            SetAnchored(closeBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(44f, 34f));
            chatbox.closeButton = closeBtn;

            // 2. Content Row (framed pixel-art portrait + player echo + readable 1-2 sentence reply)
            var contentGo = new GameObject("ContentRow", typeof(RectTransform));
            contentGo.transform.SetParent(dlgPanel.transform, false);
            SetAnchored(contentGo.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(-32f, 118f));

            var portraitFrame = CreateImage(contentGo.transform, "PortraitFrame", uiPanel, FrontierPalette.HearthGold, raycast: false);
            portraitFrame.type = UnityEngine.UI.Image.Type.Sliced;
            SetAnchored(portraitFrame.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(104f, 108f));
            chatbox.portraitRoot = portraitFrame.rectTransform;
            chatbox.portraitFrameImage = portraitFrame;

            var portraitBg = CreateImage(portraitFrame.transform, "PortraitBackdrop", uiSolid, FrontierPalette.InkDark, raycast: false);
            StretchFill(portraitBg.rectTransform, 6f, 6f);

            var portraitBody = CreateImage(portraitBg.transform, "PortraitBody", uiSolid, Color.white, raycast: false);
            portraitBody.preserveAspect = true;
            SetAnchored(portraitBody.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -15f), new Vector2(58f, 58f));
            chatbox.portraitBodyImage = portraitBody;

            var portraitHead = CreateImage(portraitBg.transform, "PortraitHead", uiSolid, Color.white, raycast: false);
            portraitHead.preserveAspect = true;
            SetAnchored(portraitHead.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 16f), new Vector2(58f, 58f));
            chatbox.portraitHeadImage = portraitHead;

            var moodBar = CreateImage(portraitFrame.transform, "PortraitMoodBar", uiSolid, FrontierPalette.ForgeSoot, raycast: false);
            SetAnchored(moodBar.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 5f), new Vector2(-12f, 7f));
            chatbox.portraitMoodBarImage = moodBar;

            var dialogueCol = new GameObject("DialogueColumn", typeof(RectTransform));
            dialogueCol.transform.SetParent(contentGo.transform, false);
            var colRt = dialogueCol.GetComponent<RectTransform>();
            colRt.anchorMin = Vector2.zero;
            colRt.anchorMax = Vector2.one;
            colRt.offsetMin = new Vector2(118f, 0f);
            colRt.offsetMax = Vector2.zero;

            var echoTxt = CreateStyledTmp(dialogueCol.transform, "PlayerEcho", string.Empty, 13f, FrontierPalette.WithAlpha(FrontierPalette.CreamParchment, 0.72f), TextAlignmentOptions.Left);
            echoTxt.textWrappingMode = TextWrappingModes.NoWrap;
            echoTxt.overflowMode = TextOverflowModes.Truncate;
            echoTxt.characterSpacing = 1.5f;
            SetAnchored(echoTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 20f));
            chatbox.playerEchoText = echoTxt;

            var bodyTxt = CreateStyledTmp(dialogueCol.transform, "DialogueBody", "Welcome to Oakhaven!", 20f, FrontierPalette.CreamParchment, TextAlignmentOptions.TopLeft);
            bodyTxt.textWrappingMode = TextWrappingModes.Normal;
            bodyTxt.overflowMode = TextOverflowModes.Truncate;
            bodyTxt.enableAutoSizing = true;
            bodyTxt.fontSizeMin = 15f;
            bodyTxt.fontSizeMax = 20f;
            bodyTxt.characterSpacing = 1.5f;
            bodyTxt.lineSpacing = 4f;
            var bodyRt = bodyTxt.rectTransform;
            bodyRt.anchorMin = Vector2.zero;
            bodyRt.anchorMax = Vector2.one;
            bodyRt.offsetMin = new Vector2(0f, 18f);
            bodyRt.offsetMax = new Vector2(0f, -22f);
            chatbox.dialogueBodyText = bodyTxt;
            shell.dialogueBodyText = bodyTxt;

            var statusTxt = CreateStyledTmp(dialogueCol.transform, "StatusHint", string.Empty, 12f, FrontierPalette.BrassBorder, TextAlignmentOptions.Right);
            statusTxt.textWrappingMode = TextWrappingModes.NoWrap;
            SetAnchored(statusTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 18f));
            chatbox.statusHintText = statusTxt;

            // 3. Quick-Reply Chips Row (2-3 touch-friendly chips managed by HorizontalLayoutGroup)
            var chipsRow = new GameObject("QuickReplyRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            chipsRow.transform.SetParent(dlgPanel.transform, false);
            SetAnchored(chipsRow.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(-32f, 52f));
            var hlg = chipsRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            chatbox.quickReplyButtons = new UnityEngine.UI.Button[3];
            chatbox.quickReplyLabels = new TextMeshProUGUI[3];
            for (int i = 0; i < 3; i++)
            {
                var chipBtn = CreateStyledButton(chipsRow.transform, $"QuickReplyChip_{i}", uiPanel, $"Option {i + 1}", 14f, FrontierPalette.WithAlpha(FrontierPalette.ElderIndigo, 0.92f), FrontierPalette.CreamParchment, out var chipLbl);
                chipLbl.textWrappingMode = TextWrappingModes.Normal;
                chipLbl.overflowMode = TextOverflowModes.Truncate;
                chipLbl.enableAutoSizing = true;
                chipLbl.fontSizeMin = 11f;
                chipLbl.fontSizeMax = 14f;
                chipLbl.characterSpacing = 1f;
                StretchFill(chipLbl.rectTransform, 10f, 4f);
                chatbox.quickReplyButtons[i] = chipBtn;
                chatbox.quickReplyLabels[i] = chipLbl;
            }

            // 4. Free-Text Input Bar + Send Button
            var inputRow = new GameObject("InputRow", typeof(RectTransform));
            inputRow.transform.SetParent(dlgPanel.transform, false);
            SetAnchored(inputRow.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(-32f, 48f));

            var inputBg = CreateImage(inputRow.transform, "MessageInput", uiPanel, FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0.96f), raycast: true);
            inputBg.type = UnityEngine.UI.Image.Type.Sliced;
            var inputRt = inputBg.rectTransform;
            inputRt.anchorMin = Vector2.zero;
            inputRt.anchorMax = Vector2.one;
            inputRt.offsetMin = Vector2.zero;
            inputRt.offsetMax = new Vector2(-126f, 0f);

            var textArea = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            textArea.transform.SetParent(inputBg.transform, false);
            var textAreaRt = textArea.GetComponent<RectTransform>();
            StretchFill(textAreaRt, 12f, 6f);

            var placeholderTxt = CreateStyledTmp(textArea.transform, "Placeholder", "Say something...", 17f, FrontierPalette.WithAlpha(FrontierPalette.CreamParchment, 0.48f), TextAlignmentOptions.MidlineLeft);
            placeholderTxt.fontStyle = FontStyles.Italic;
            placeholderTxt.characterSpacing = 1.2f;
            placeholderTxt.textWrappingMode = TextWrappingModes.NoWrap;
            placeholderTxt.overflowMode = TextOverflowModes.Truncate;
            StretchFill(placeholderTxt.rectTransform, 0f, 0f);

            var inputTxt = CreateStyledTmp(textArea.transform, "Text", string.Empty, 17f, FrontierPalette.CreamParchment, TextAlignmentOptions.MidlineLeft);
            inputTxt.fontStyle = FontStyles.Normal;
            inputTxt.characterSpacing = 1.2f;
            inputTxt.textWrappingMode = TextWrappingModes.NoWrap;
            StretchFill(inputTxt.rectTransform, 0f, 0f);

            var inputField = inputBg.gameObject.AddComponent<TMP_InputField>();
            inputField.targetGraphic = inputBg;
            inputField.textViewport = textAreaRt;
            inputField.textComponent = inputTxt;
            inputField.placeholder = placeholderTxt;
            inputField.fontAsset = inputTxt.font;
            inputField.characterLimit = ProjectFrontier.Llm.TurnPromptBuilder.MaxPlayerMessageChars;
            inputField.lineType = TMP_InputField.LineType.SingleLine;
            inputField.keyboardType = TouchScreenKeyboardType.Default;
            inputField.shouldHideMobileInput = true;
            inputField.resetOnDeActivation = false;
            inputField.restoreOriginalTextOnEscape = false;
            inputField.customCaretColor = true;
            inputField.caretColor = FrontierPalette.HearthGold;
            inputField.selectionColor = FrontierPalette.WithAlpha(FrontierPalette.FrontierTeal, 0.42f);
            chatbox.messageInputField = inputField;
            chatbox.inputPlaceholderText = placeholderTxt;

            var sendBtn = CreateStyledButton(inputRow.transform, "SendButton", uiPanel, "SEND", 18f, FrontierPalette.FrontierTeal, FrontierPalette.CreamParchment, out var sendLbl);
            SetAnchored(sendBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(116f, 48f));
            chatbox.sendButton = sendBtn;
            chatbox.sendButtonLabel = sendLbl;

            dlgPanel.gameObject.SetActive(false);
        }

        private static void BuildFarmUi(GameObject canvasGo, Transform hudParent, Sprite uiSolid, Sprite uiPanel)
        {
            var farmUi = canvasGo.AddComponent<FrontierFarmUI>();
            farmUi.panelSprite = uiPanel;
            farmUi.solidSprite = uiSolid;
            farmUi.tmpOutlineMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Generated/TmpUiOutline.mat");

            // 1. Compact HUD Gold/Seed Strip + Bag Button (top-right, directly under GFX/PAUSE)
            var goldStrip = CreateImage(hudParent, "HudGoldStrip", uiPanel, FrontierPalette.WithAlpha(FrontierPalette.SlatePanel, 0.90f), raycast: false);
            goldStrip.type = UnityEngine.UI.Image.Type.Sliced;
            SetAnchored(goldStrip.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-136f, -84f), new Vector2(224f, 44f));
            var goldSeedTxt = CreateStyledTmp(goldStrip.transform, "HudGoldSeedText", "50G · MOONMINT (3)", 15f, FrontierPalette.HearthGold, TextAlignmentOptions.Center);
            goldSeedTxt.textWrappingMode = TextWrappingModes.NoWrap;
            goldSeedTxt.overflowMode = TextOverflowModes.Truncate;
            goldSeedTxt.enableAutoSizing = true;
            goldSeedTxt.fontSizeMin = 11f;
            goldSeedTxt.fontSizeMax = 15f;
            goldSeedTxt.characterSpacing = 1.5f;
            StretchFill(goldSeedTxt.rectTransform, 8f, 4f);
            farmUi.hudGoldSeedText = goldSeedTxt;

            var bagBtn = CreateStyledButton(hudParent, "HudBagButton", uiPanel, "BAG", 18f, FrontierPalette.FrontierTeal, FrontierPalette.CreamParchment, out _);
            SetAnchored(bagBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -84f), new Vector2(102f, 44f));
            farmUi.hudBagButton = bagBtn;

            // Active Potion Buff Badge (hidden until a potion buff is active)
            var buffBadge = CreateImage(hudParent, "HudBuffBadge", uiPanel, FrontierPalette.WithAlpha(FrontierPalette.ElderIndigo, 0.92f), raycast: false);
            buffBadge.type = UnityEngine.UI.Image.Type.Sliced;
            SetAnchored(buffBadge.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -136f), new Vector2(336f, 30f));
            var buffTxt = CreateStyledTmp(buffBadge.transform, "HudBuffText", string.Empty, 13f, FrontierPalette.HearthGold, TextAlignmentOptions.Center);
            buffTxt.textWrappingMode = TextWrappingModes.NoWrap;
            buffTxt.overflowMode = TextOverflowModes.Truncate;
            buffTxt.enableAutoSizing = true;
            buffTxt.fontSizeMin = 10f;
            buffTxt.fontSizeMax = 13f;
            buffTxt.characterSpacing = 1.4f;
            StretchFill(buffTxt.rectTransform, 8f, 2f);
            buffBadge.gameObject.SetActive(false);
            farmUi.hudBuffBadgeRoot = buffBadge.gameObject;
            farmUi.hudBuffBadgeText = buffTxt;

            // 2. Modal Shell (Bag / Crafting Bench / Pip's Herb Shop)
            var modalRoot = CreateFullRect(hudParent, "FarmModal");
            var modalScrim = CreateImage(modalRoot.transform, "FarmModalScrim", uiSolid, FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0.72f), raycast: true);
            StretchFill(modalScrim.rectTransform);

            var modalCard = CreateImage(modalRoot.transform, "FarmModalCard", uiPanel, FrontierPalette.SlatePanel, raycast: true);
            modalCard.type = UnityEngine.UI.Image.Type.Sliced;
            SetAnchored(modalCard.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 520f));

            // Header Row
            var modalTitle = CreateStyledTmp(modalCard.transform, "ModalTitle", "HOMESTEAD SATCHEL", 20f, FrontierPalette.HearthGold, TextAlignmentOptions.Left);
            modalTitle.textWrappingMode = TextWrappingModes.NoWrap;
            modalTitle.overflowMode = TextOverflowModes.Truncate;
            modalTitle.enableAutoSizing = true;
            modalTitle.fontSizeMin = 13f;
            modalTitle.fontSizeMax = 20f;
            SetAnchored(modalTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(510f, 36f));

            var modalGold = CreateStyledTmp(modalCard.transform, "ModalGold", "GOLD: 50G", 18f, FrontierPalette.CreamParchment, TextAlignmentOptions.Right);
            modalGold.textWrappingMode = TextWrappingModes.NoWrap;
            modalGold.enableAutoSizing = true;
            modalGold.fontSizeMin = 13f;
            modalGold.fontSizeMax = 18f;
            SetAnchored(modalGold.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-72f, -14f), new Vector2(156f, 36f));

            var modalClose = CreateStyledButton(modalCard.transform, "ModalCloseBtn", uiPanel, "X", 18f, FrontierPalette.WithAlpha(FrontierPalette.DuskAlert, 0.88f), FrontierPalette.CreamParchment, out _);
            SetAnchored(modalClose.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(46f, 36f));

            // Tab Bar
            var tabsRow = new GameObject("TabRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabsRow.transform.SetParent(modalCard.transform, false);
            SetAnchored(tabsRow.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(-36f, 40f));
            var tabHlg = tabsRow.GetComponent<HorizontalLayoutGroup>();
            tabHlg.spacing = 10f;
            tabHlg.childAlignment = TextAnchor.MiddleCenter;
            tabHlg.childControlWidth = true;
            tabHlg.childControlHeight = true;
            tabHlg.childForceExpandWidth = true;
            tabHlg.childForceExpandHeight = true;

            var tabBag = CreateStyledButton(tabsRow.transform, "TabBagBtn", uiPanel, "BAG", 16f, FrontierPalette.FrontierTeal, FrontierPalette.CreamParchment, out _);
            var tabCraft = CreateStyledButton(tabsRow.transform, "TabCraftBtn", uiPanel, "CRAFT", 16f, FrontierPalette.SlatePanel, FrontierPalette.CreamParchment, out _);
            var tabShop = CreateStyledButton(tabsRow.transform, "TabShopBtn", uiPanel, "PIP SHOP", 16f, FrontierPalette.SlatePanel, FrontierPalette.CreamParchment, out _);

            // Standing / Active Seed Subheader
            var standingTxt = CreateStyledTmp(modalCard.transform, "ModalStandingText", "ACTIVE SEED: MOONMINT", 14f, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
            standingTxt.textWrappingMode = TextWrappingModes.NoWrap;
            standingTxt.overflowMode = TextOverflowModes.Truncate;
            standingTxt.enableAutoSizing = true;
            standingTxt.fontSizeMin = 11f;
            standingTxt.fontSizeMax = 14f;
            SetAnchored(standingTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(-36f, 24f));

            // Scrollable Content Area
            var scrollGo = new GameObject("ContentScrollView", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(modalCard.transform, false);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(18f, 44f);
            scrollRt.offsetMax = new Vector2(-18f, -134f);
            var scrollBg = scrollGo.GetComponent<UnityEngine.UI.Image>();
            scrollBg.sprite = uiSolid;
            scrollBg.color = FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0.45f);
            scrollBg.raycastTarget = true;

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            var viewportRt = viewportGo.GetComponent<RectTransform>();
            StretchFill(viewportRt, 4f, 4f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(viewportGo.transform, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = Vector2.zero;
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(6, 6, 6, 6);
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scrollRect = scrollGo.GetComponent<ScrollRect>();
            scrollRect.viewport = viewportRt;
            scrollRect.content = contentRt;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 24f;

            // Footer Feedback Toast
            var toastTxt = CreateStyledTmp(modalCard.transform, "FeedbackToast", string.Empty, 14f, FrontierPalette.HearthGold, TextAlignmentOptions.Center);
            toastTxt.textWrappingMode = TextWrappingModes.NoWrap;
            toastTxt.overflowMode = TextOverflowModes.Truncate;
            toastTxt.enableAutoSizing = true;
            toastTxt.fontSizeMin = 11f;
            toastTxt.fontSizeMax = 14f;
            SetAnchored(toastTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(-36f, 28f));

            farmUi.modalRoot = modalRoot;
            farmUi.modalTitleText = modalTitle;
            farmUi.modalGoldText = modalGold;
            farmUi.modalStandingText = standingTxt;
            farmUi.feedbackToastText = toastTxt;
            farmUi.closeButton = modalClose;
            farmUi.tabBagButton = tabBag;
            farmUi.tabCraftButton = tabCraft;
            farmUi.tabShopButton = tabShop;
            farmUi.contentContainer = contentRt;

            modalRoot.SetActive(false);
        }

        private static void BuildGuildUi(GameObject canvasGo, Transform hudParent, Sprite uiSolid, Sprite uiPanel)
        {
            var guildUi = canvasGo.AddComponent<FrontierGuildUI>();
            guildUi.panelSprite = uiPanel;
            guildUi.solidSprite = uiSolid;
            guildUi.tmpOutlineMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Generated/TmpUiOutline.mat");

            // 1. Compact HUD Guild Rank Strip + GUILD button (top-left, cleanly below GoalCard)
            var rankStrip = CreateImage(hudParent, "HudGuildRankStrip", uiPanel, FrontierPalette.WithAlpha(FrontierPalette.SlatePanel, 0.90f), raycast: false);
            rankStrip.type = UnityEngine.UI.Image.Type.Sliced;
            SetAnchored(rankStrip.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -136f), new Vector2(312f, 38f));
            var rankTxt = CreateStyledTmp(rankStrip.transform, "HudGuildRankText", "RANK: BRONZE · 0/100 XP", 14f, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
            rankTxt.textWrappingMode = TextWrappingModes.NoWrap;
            rankTxt.overflowMode = TextOverflowModes.Truncate;
            rankTxt.enableAutoSizing = true;
            rankTxt.fontSizeMin = 10f;
            rankTxt.fontSizeMax = 14f;
            rankTxt.characterSpacing = 1.4f;
            StretchFill(rankTxt.rectTransform, 8f, 4f);
            guildUi.hudRankSummaryText = rankTxt;

            var guildBtn = CreateStyledButton(hudParent, "HudGuildButton", uiPanel, "GUILD", 16f, FrontierPalette.GuildNavy, FrontierPalette.HearthGold, out _);
            SetAnchored(guildBtn.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(344f, -136f), new Vector2(110f, 38f));
            guildUi.hudGuildButton = guildBtn;

            // 2. Modal Shell (Adventurers Guild Quest Board / Active Contracts / Rank Ledger)
            var modalRoot = CreateFullRect(hudParent, "GuildModal");
            var modalScrim = CreateImage(modalRoot.transform, "GuildModalScrim", uiSolid, FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0.72f), raycast: true);
            StretchFill(modalScrim.rectTransform);

            var modalCard = CreateImage(modalRoot.transform, "GuildModalCard", uiPanel, FrontierPalette.SlatePanel, raycast: true);
            modalCard.type = UnityEngine.UI.Image.Type.Sliced;
            SetAnchored(modalCard.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 520f));

            // Header Row
            var modalTitle = CreateStyledTmp(modalCard.transform, "GuildModalTitle", "ADVENTURERS GUILD · QUEST BOARD", 20f, FrontierPalette.HearthGold, TextAlignmentOptions.Left);
            modalTitle.textWrappingMode = TextWrappingModes.NoWrap;
            modalTitle.overflowMode = TextOverflowModes.Truncate;
            modalTitle.enableAutoSizing = true;
            modalTitle.fontSizeMin = 13f;
            modalTitle.fontSizeMax = 20f;
            SetAnchored(modalTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(490f, 36f));

            var modalRank = CreateStyledTmp(modalCard.transform, "GuildModalRank", "BRONZE · 0 XP", 16f, FrontierPalette.CreamParchment, TextAlignmentOptions.Right);
            modalRank.textWrappingMode = TextWrappingModes.NoWrap;
            modalRank.enableAutoSizing = true;
            modalRank.fontSizeMin = 11f;
            modalRank.fontSizeMax = 16f;
            SetAnchored(modalRank.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-72f, -14f), new Vector2(180f, 36f));

            var modalClose = CreateStyledButton(modalCard.transform, "GuildModalCloseBtn", uiPanel, "X", 18f, FrontierPalette.WithAlpha(FrontierPalette.DuskAlert, 0.88f), FrontierPalette.CreamParchment, out _);
            SetAnchored(modalClose.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(46f, 36f));

            // Tab Bar
            var tabsRow = new GameObject("GuildTabRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabsRow.transform.SetParent(modalCard.transform, false);
            SetAnchored(tabsRow.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(-36f, 40f));
            var tabHlg = tabsRow.GetComponent<HorizontalLayoutGroup>();
            tabHlg.spacing = 10f;
            tabHlg.childAlignment = TextAnchor.MiddleCenter;
            tabHlg.childControlWidth = true;
            tabHlg.childControlHeight = true;
            tabHlg.childForceExpandWidth = true;
            tabHlg.childForceExpandHeight = true;

            var tabBoard = CreateStyledButton(tabsRow.transform, "TabBoardBtn", uiPanel, "BOARD", 16f, FrontierPalette.GuildNavy, FrontierPalette.CreamParchment, out _);
            var tabActive = CreateStyledButton(tabsRow.transform, "TabActiveBtn", uiPanel, "ACTIVE", 16f, FrontierPalette.SlatePanel, FrontierPalette.CreamParchment, out _);
            var tabRank = CreateStyledButton(tabsRow.transform, "TabRankBtn", uiPanel, "RANK", 16f, FrontierPalette.SlatePanel, FrontierPalette.CreamParchment, out _);

            // Subheader
            var subTxt = CreateStyledTmp(modalCard.transform, "GuildModalSubheader", "DAY 1 BOUNTIES · ACTIVE 0/2", 13f, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
            subTxt.textWrappingMode = TextWrappingModes.NoWrap;
            subTxt.overflowMode = TextOverflowModes.Truncate;
            subTxt.enableAutoSizing = true;
            subTxt.fontSizeMin = 10f;
            subTxt.fontSizeMax = 13f;
            SetAnchored(subTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(-36f, 24f));

            // Scrollable Content Area
            var scrollGo = new GameObject("GuildScrollView", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(modalCard.transform, false);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(18f, 44f);
            scrollRt.offsetMax = new Vector2(-18f, -134f);
            var scrollBg = scrollGo.GetComponent<UnityEngine.UI.Image>();
            scrollBg.sprite = uiSolid;
            scrollBg.color = FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0.45f);
            scrollBg.raycastTarget = true;

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            var viewportRt = viewportGo.GetComponent<RectTransform>();
            StretchFill(viewportRt, 4f, 4f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(viewportGo.transform, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = Vector2.zero;
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(6, 6, 6, 6);
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scrollRect = scrollGo.GetComponent<ScrollRect>();
            scrollRect.viewport = viewportRt;
            scrollRect.content = contentRt;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 24f;

            // Footer Feedback Toast
            var toastTxt = CreateStyledTmp(modalCard.transform, "GuildFeedbackToast", string.Empty, 14f, FrontierPalette.HearthGold, TextAlignmentOptions.Center);
            toastTxt.textWrappingMode = TextWrappingModes.NoWrap;
            toastTxt.overflowMode = TextOverflowModes.Truncate;
            toastTxt.enableAutoSizing = true;
            toastTxt.fontSizeMin = 11f;
            toastTxt.fontSizeMax = 14f;
            SetAnchored(toastTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(-36f, 28f));

            guildUi.modalRoot = modalRoot;
            guildUi.modalTitleText = modalTitle;
            guildUi.modalRankBadgeText = modalRank;
            guildUi.modalSubheaderText = subTxt;
            guildUi.feedbackToastText = toastTxt;
            guildUi.closeButton = modalClose;
            guildUi.tabBoardButton = tabBoard;
            guildUi.tabActiveButton = tabActive;
            guildUi.tabRankButton = tabRank;
            guildUi.contentContainer = contentRt;

            modalRoot.SetActive(false);
        }

        private static UnityEngine.UI.Button CreateStyledButton(Transform parent, string name, Sprite panelSprite, string label, float fontSize, Color bgColor, Color textColor, out TextMeshProUGUI labelOut)
        {
            var img = CreateImage(parent, name, panelSprite, bgColor, raycast: true);
            img.type = UnityEngine.UI.Image.Type.Sliced;
            var btn = img.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            labelOut = CreateStyledTmp(img.transform, "Label", label, fontSize, textColor, TextAlignmentOptions.Center);
            StretchFill(labelOut.rectTransform, 8f, 6f);
            return btn;
        }

        private static UnityEngine.UI.Slider CreateStyledSlider(Transform parent, string name, string title, Sprite uiSolid, Vector2 pos)
        {
            var container = new GameObject(name + "Group", typeof(RectTransform));
            container.transform.SetParent(parent, false);
            SetAnchored(container.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, new Vector2(540f, 56f));

            var lbl = CreateStyledTmp(container.transform, "Title", title, 16f, FrontierPalette.CreamParchment, TextAlignmentOptions.Left);
            SetAnchored(lbl.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 24f));

            var sliderGo = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Slider));
            sliderGo.transform.SetParent(container.transform, false);
            SetAnchored(sliderGo.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(0f, 24f));

            var bg = CreateImage(sliderGo.transform, "Background", uiSolid, FrontierPalette.InkDark, raycast: false);
            StretchFill(bg.rectTransform, 0f, 6f);

            var fillArea = CreateFullRect(sliderGo.transform, "Fill Area");
            var fill = CreateImage(fillArea.transform, "Fill", uiSolid, FrontierPalette.HearthGold, raycast: false);
            StretchFill(fill.rectTransform, 0f, 6f);

            var handleArea = CreateFullRect(sliderGo.transform, "Handle Slide Area");
            var handle = CreateImage(handleArea.transform, "Handle", uiSolid, FrontierPalette.CreamParchment, raycast: true);
            handle.rectTransform.sizeDelta = new Vector2(18f, 24f);

            var slider = sliderGo.GetComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.8f;
            return slider;
        }

        private static void StretchFill(RectTransform rt, float padX = 0f, float padY = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static void SetAnchored(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
        }

        private static Sprite SaveSpriteAsset(string name, Sprite runtimeSprite, Vector4 border = default)
        {
            string path = $"{GeneratedArtDir}/{name}.png";
            byte[] png = runtimeSprite.texture.EncodeToPNG();
            File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 16f;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.spriteBorder = border;
                var tis = new TextureImporterSettings();
                importer.ReadTextureSettings(tis);
                tis.spriteMeshType = SpriteMeshType.FullRect; // required for Tiled draw mode, cheap for 16px sprites
                importer.SetTextureSettings(tis);
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Material EnsureOutlinedTmpMaterial(TMP_FontAsset font, string assetPath, float width)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(font.material) { name = Path.GetFileNameWithoutExtension(assetPath) };
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            mat.EnableKeyword("OUTLINE_ON");
            mat.SetFloat("_OutlineWidth", width);
            mat.SetColor("_OutlineColor", FrontierPalette.InkDark);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureSpriteMaterial(string assetPath, string shaderName)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null) return existing;
            Shader sh = Shader.Find(shaderName) ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = Path.GetFileNameWithoutExtension(assetPath) };
            AssetDatabase.CreateAsset(mat, assetPath);
            return mat;
        }
    }
}
#endif
