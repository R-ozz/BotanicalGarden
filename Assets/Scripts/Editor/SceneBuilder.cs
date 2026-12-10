using System.Collections.Generic;
using System.IO;
using BotanicalGarden.AI;
using BotanicalGarden.Core;
using BotanicalGarden.Data;
using BotanicalGarden.Player;
using BotanicalGarden.Systems;
using BotanicalGarden.UI;
using BotanicalGarden.World;
using NavMeshPlus.Components;
using NavMeshPlus.Extensions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using static BotanicalGarden.EditorTools.AssetImportSetup;

namespace BotanicalGarden.EditorTools
{
    /// <summary>
    /// Builds the real Unity content: prefabs (GameSystems, Player, Customer, PlantSpot) and the two scenes
    /// (Garden, Greenhouse) with sprites, colliders, NavMeshPlus surfaces (baked + saved), interactables and spawn points.
    /// Re-running is safe: scenes and prefabs are regenerated from the same data.
    /// </summary>
    public static class SceneBuilder
    {
        const string ScenesDir = "Assets/Scenes";
        const string PrefabsDir = "Assets/Prefabs";
        const int NotWalkable = 1;

        // Provided artwork
        const string ArtInterior = "Assets/Art/UI/Backgrounds/GreenhouseInterior_Empty.png";
        const string ArtMainGreenhouse = "Assets/Art/Greenhouses/MainGreenhouse_AnaSera.png";
        const string ArtSeedShop = "Assets/Art/Environment/Buildings/SeedShopOrderBoard.png";
        const string ArtRepot = "Assets/Art/Environment/Buildings/RepotSoilStation.png";
        const string ArtOpenGarden = "Assets/Art/Environment/Buildings/OpenGrowingGarden.png";
        const string ArtCompost = "Assets/Art/Environment/Buildings/CompostArea.png";

        // Placeholders (clearly named, easy to replace)
        const string PhWhite = "Assets/Art/Placeholders/PLACEHOLDER_White.png";
        const string PhCircle = "Assets/Art/Placeholders/PLACEHOLDER_Circle.png";
        const string PhRounded = "Assets/Art/Placeholders/PLACEHOLDER_UIRounded.png";
        const string PhBubble = "Assets/Art/Placeholders/PLACEHOLDER_Bubble.png";
        const string PhAlert = "Assets/Art/Placeholders/PLACEHOLDER_Alert.png";
        const string PhGrass = "Assets/Art/Placeholders/PLACEHOLDER_Grass.png";
        const string PhPath = "Assets/Art/Placeholders/PLACEHOLDER_StonePath.png";

        // Greenhouse background: pixel -> world (PPU 100, centred)
        const float BgW = 1672f, BgH = 941f;
        static Vector2 Px(float x, float y) => new Vector2((x - BgW / 2f) / 100f, (BgH / 2f - y) / 100f);

        [MenuItem("Botanical Garden/Steps/C. Build Prefabs And Scenes")]
        public static void Run()
        {
            Directory.CreateDirectory(ScenesDir);
            Directory.CreateDirectory(PrefabsDir);
            var db = GameDatabase.Instance ?? AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Resources/GameDatabase.asset");

            BuildGameSystemsPrefab();
            var player = BuildCharacterPrefab("Player", db.playerSprites, false);
            var customer = BuildCharacterPrefab("Customer", db.customerSprites[0], true);
            var spot = BuildPlantSpotPrefab();

            BuildGreenhouse(player, customer, spot);
            BuildGarden(player, spot, db);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene($"{ScenesDir}/Garden.unity", true),
                new EditorBuildSettingsScene($"{ScenesDir}/Greenhouse.unity", true),
            };
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene($"{ScenesDir}/Garden.unity");
            Debug.Log("[Botanical] Prefabs and scenes built. Build settings: Garden (0), Greenhouse (1).");
        }

        // ------------------------------------------------------------------ prefabs

        static void BuildGameSystemsPrefab()
        {
            var root = new GameObject("GameSystems");
            root.AddComponent<GameClock>();
            root.AddComponent<GameManager>();
            root.AddComponent<EconomyManager>();
            root.AddComponent<LevelManager>();
            root.AddComponent<InventoryManager>();
            root.AddComponent<PlantManager>();
            root.AddComponent<ShopManager>();
            root.AddComponent<OrderManager>();
            root.AddComponent<ExpansionManager>();
            root.AddComponent<SaveManager>();
            root.AddComponent<InputReader>();

            var es = new GameObject("EventSystem");
            es.transform.SetParent(root.transform);
            es.AddComponent<EventSystem>();
            var module = es.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();

            var uiGo = new GameObject("UI");
            uiGo.transform.SetParent(root.transform);
            var ui = uiGo.AddComponent<UIManager>();
            ui.roundedSprite = Single(PhRounded);
            ui.coinIcon = Single(PhCircle);
            ui.gemIcon = Single(PhCircle);
            ui.playerPortrait = Sub("Assets/Art/Characters/Characters_Lineup.png", "Characters_Lineup_r0_c0");
            ui.shopIcon = DataAssetBuilder.Tool(4, 4);
            ui.inventoryIcon = DataAssetBuilder.Tool(1, 6);
            ui.ordersIcon = DataAssetBuilder.Tool(4, 1);
            ui.plantIcon = DataAssetBuilder.Tool(3, 0);
            ui.waterIcon = DataAssetBuilder.Tool(0, 0);
            ui.scanIcon = DataAssetBuilder.Tool(4, 3);
            ui.sprayIcon = DataAssetBuilder.Tool(0, 2);
            ui.BuildUI();

            Directory.CreateDirectory("Assets/Resources");
            PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/GameSystems.prefab");
            Object.DestroyImmediate(root);
        }

        static GameObject BuildCharacterPrefab(string name, CharacterSpriteSet sprites, bool customer)
        {
            var root = new GameObject(name);
            root.AddComponent<UnityEngine.Rendering.SortingGroup>();
            var body = SpriteGO(root.transform, "Body", sprites.down[0], Vector2.zero, 0);
            if (customer)
            {
                var col = root.AddComponent<CapsuleCollider2D>();
                col.isTrigger = true; col.size = new Vector2(0.9f, 1.9f); col.offset = new Vector2(0, 0.95f);
            }
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.25f; agent.height = 1f; agent.baseOffset = 0f;
            agent.speed = customer ? 2.6f : 4.5f; agent.acceleration = 30f; agent.angularSpeed = 0f;
            agent.stoppingDistance = 0.08f; agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            agent.avoidancePriority = customer ? 50 : 30;
            if (!customer) agent.enabled = false;   // PlayerController enables it once the scene NavMesh is registered

            var anim = root.AddComponent<CharacterAnimator>();
            anim.sprites = sprites; anim.body = body; anim.agent = agent;

            if (customer)
            {
                var ai = root.AddComponent<CustomerAI>();
                var bubble = SpriteGO(root.transform, "Bubble", Single(PhBubble), new Vector2(0.55f, 2.25f), 50);
                bubble.transform.localScale = Vector3.one * 0.62f;
                var icon = SpriteGO(bubble.transform, "Icon", null, new Vector2(0, 0.17f), 51);
                icon.transform.localScale = Vector3.one * 0.45f;
                ai.bubble = bubble; ai.bubbleIcon = icon;
                bubble.enabled = false; icon.enabled = false;
            }
            else
            {
                root.AddComponent<PlayerController>();
                root.AddComponent<PlayerInteraction>();
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject BuildPlantSpotPrefab()
        {
            var root = new GameObject("PlantSpot");
            root.AddComponent<UnityEngine.Rendering.SortingGroup>();
            var col = root.AddComponent<CircleCollider2D>();
            col.isTrigger = true; col.radius = 0.55f; col.offset = new Vector2(0, 0.4f);
            var pc = root.AddComponent<PlantController>();
            pc.priority = 10;
            pc.interactRange = 4.5f;

            pc.emptyPotRenderer = SpriteGO(root.transform, "EmptyPot", DataAssetBuilder.Tool(3, 0), new Vector2(0, 0.25f), 0);
            pc.emptyPotRenderer.transform.localScale = Vector3.one * 0.38f;
            pc.plantRenderer = SpriteGO(root.transform, "Plant", null, Vector2.zero, 1);
            pc.matureScale = 0.6f;

            var bar = new GameObject("Progress");
            bar.transform.SetParent(root.transform, false);
            bar.transform.localPosition = new Vector3(0, -0.18f, 0);
            var bg = SpriteGO(bar.transform, "Bg", Single(PhWhite), Vector2.zero, 20);
            bg.color = new Color(0.25f, 0.16f, 0.09f, 0.85f);
            bg.transform.localScale = new Vector3(0.9f, 0.13f, 1);
            var anchor = new GameObject("FillAnchor");
            anchor.transform.SetParent(bar.transform, false);
            anchor.transform.localPosition = new Vector3(-0.42f, 0, 0);
            var fill = SpriteGO(anchor.transform, "Fill", Single(PhWhite), new Vector2(0.42f, 0), 21);
            fill.color = new Color(0.45f, 0.78f, 0.3f);
            fill.transform.localScale = new Vector3(0.84f, 0.08f, 1);
            pc.progressRoot = bar; pc.progressFill = anchor.transform;

            pc.warningRenderer = SpriteGO(root.transform, "Warning", Single(PhAlert), new Vector2(0.45f, 1.15f), 22);
            pc.warningRenderer.transform.localScale = Vector3.one * 0.45f;
            pc.warningRenderer.enabled = false;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/PlantSpot.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ greenhouse

        static void BuildGreenhouse(GameObject playerPrefab, GameObject customerPrefab, GameObject spotPrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Camera frame (non-destructive): the provided interior artwork has a mock-up HUD painted into its
            // top strip and left column. The camera only shows px x 215..1603, y 160..941, so that painted HUD
            // stays outside the view without editing the image.
            var tl = Px(215, 160); var br = Px(1603, 941);
            var bounds = Rect.MinMaxRect(tl.x, br.y, br.x, tl.y);
            SetupCameraAndLight(bounds, bounds.height / 2f, 2.8f, bounds.height / 2f);

            var bg = SpriteGO(null, "Background_GreenhouseInterior", Single(ArtInterior), Vector2.zero, 0);
            bg.sortingLayerName = "Background";

            var nav = NavRoot();

            // Walkable floor (traced on the provided interior artwork)
            Walkable(nav.transform, "Floor", new[]
            {
                Px(232, 941), Px(232, 640), Px(265, 590), Px(330, 578), Px(1300, 578), Px(1545, 625),
                Px(1545, 790), Px(1672, 800), Px(1672, 941)
            });

            // Furniture footprints painted in the background -> NavMesh obstacles
            var obstacles = new (string, float, float, float, float)[]
            {
                ("LeftShelf", 15, 640, 270, 795), ("Stool", 215, 575, 320, 660), ("CashierCounter", 318, 590, 545, 700),
                ("TableBottomLeft", 232, 755, 520, 862), ("TableCenter", 748, 700, 1058, 815), ("SmallTable", 1050, 770, 1192, 855),
                ("ArmChair", 1295, 575, 1470, 685), ("SideTable", 1410, 640, 1552, 735), ("Stove", 1540, 580, 1672, 780),
                ("BackBenchLeft", 535, 550, 710, 592), ("BackBenchRight", 965, 550, 1118, 592), ("BackShelfRight", 1112, 550, 1340, 592),
            };
            foreach (var (oname, x0, y0, x1, y1) in obstacles)
                Obstacle(nav.transform, oname, new[] { Px(x0, y1), Px(x0, y0), Px(x1, y0), Px(x1, y1) });

            // Customer target points
            var pts = new GameObject("TargetPoints").transform;
            Point(pts, "Entrance", TargetPointType.Entrance, Px(840, 600));
            Point(pts, "Exit", TargetPointType.Exit, Px(840, 592));
            Point(pts, "Service_Player", TargetPointType.Service, Px(575, 625));
            var queue = new[] { Px(570, 712), Px(635, 792), Px(695, 885) };
            for (int i = 0; i < queue.Length; i++) Point(pts, $"Queue_{i}", TargetPointType.Queue, queue[i], i);
            var browse = new[] { Px(275, 905), Px(455, 905), Px(900, 865), Px(1120, 905), Px(620, 625), Px(1040, 625), Px(1225, 625), Px(1350, 770) };
            for (int i = 0; i < browse.Length; i++) Point(pts, $"Browse_{i}", TargetPointType.Browse, browse[i]);

            // Interactables
            var door = Box(null, "Door_ToGarden", Px(840, 420), new Vector2(2.3f, 2.8f));
            var sd = door.AddComponent<SceneDoor>();
            sd.targetScene = GameManager.GardenScene; sd.targetSpawnId = "from_greenhouse"; sd.label = "Bahçeye Çık";
            sd.priority = 5; sd.standPoint = Child(door.transform, "Stand", Px(840, 610));

            var cashier = Box(null, "Cashier", Px(430, 610), new Vector2(2.3f, 1.8f));
            var cs = cashier.AddComponent<StationInteractable>();
            cs.type = StationType.Cashier; cs.title = "Kasa"; cs.priority = 5;
            cs.standPoint = Child(cashier.transform, "Stand", Px(575, 625));

            // Plant spots on the painted tables / benches
            var spots = new GameObject("PlantSpots").transform;
            int n = 0;
            void Spot(Vector2 p, LightPreference light)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(spotPrefab, scene);
                go.transform.SetParent(spots);
                go.transform.position = p;
                go.transform.localScale = Vector3.one * 0.62f;
                go.name = $"GH_Spot_{n:00}";
                var pc = go.GetComponent<PlantController>();
                pc.spotId = $"gh_{n:00}"; pc.spotLight = light;
                n++;
            }
            foreach (var x in new[] { 575f, 628f, 681f }) Spot(Px(x, 512), LightPreference.Bright);
            foreach (var x in new[] { 1010f, 1075f }) Spot(Px(x, 512), LightPreference.Bright);
            foreach (var x in new[] { 795f, 865f, 935f, 1005f }) Spot(Px(x, 688), LightPreference.Bright);
            foreach (var x in new[] { 290f, 355f, 420f, 485f }) Spot(Px(x, 752), LightPreference.Partial);
            foreach (var x in new[] { 1095f, 1150f }) Spot(Px(x, 765), LightPreference.Shade);

            // Spawn points & actors
            Spawn("from_garden", Px(900, 650));
            Spawn("start", Px(900, 650));
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.position = Px(900, 650);
            player.transform.localScale = Vector3.one * 0.8f;

            var mgr = new GameObject("CustomerManager").AddComponent<CustomerManager>();
            mgr.customerPrefab = customerPrefab.GetComponent<CustomerAI>();
            mgr.spawnPoint = Child(mgr.transform, "SpawnPoint", Px(840, 588));
            mgr.coinIcon = DataAssetBuilder.Tool(4, 4);
            mgr.sadIcon = Single(PhAlert);
            mgr.customerScale = 0.8f;   // same interior scale as the player

            BakeAndSave(nav, "Greenhouse");
            EditorSceneManager.SaveScene(scene, $"{ScenesDir}/Greenhouse.unity");
        }

        // ------------------------------------------------------------------ garden

        static void BuildGarden(GameObject playerPrefab, GameObject spotPrefab, GameDatabase db)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var bounds = new Rect(-34f, -19f, 68f, 44f);
            SetupCameraAndLight(bounds, 8f, 4.5f, 12f);

            // PLACEHOLDER ground (no ground/tile artwork provided yet)
            var grass = SpriteGO(null, "PLACEHOLDER_Ground_Grass", Single(PhGrass), bounds.center, -100);
            grass.sortingLayerName = "Background";
            grass.transform.localScale = new Vector3(bounds.width, bounds.height, 1);
            foreach (var (name, c, s) in new[]
            {
                ("PLACEHOLDER_Path_Main", new Vector2(1f, -6f), new Vector2(4f, 13f)),
                ("PLACEHOLDER_Path_Cross", new Vector2(0f, -11.5f), new Vector2(50f, 3.2f)),
                ("PLACEHOLDER_Path_Upper", new Vector2(0f, 12.5f), new Vector2(60f, 2.6f)),
            })
            {
                var p = SpriteGO(null, name, Single(PhPath), c, -90);
                p.sortingLayerName = "Background";
                p.transform.localScale = new Vector3(s.x, s.y, 1);
            }

            var nav = NavRoot();
            Walkable(nav.transform, "Ground", new[]
            {
                new Vector2(bounds.xMin + 0.5f, bounds.yMin + 0.5f), new Vector2(bounds.xMin + 0.5f, bounds.yMax - 0.5f),
                new Vector2(bounds.xMax - 0.5f, bounds.yMax - 0.5f), new Vector2(bounds.xMax - 0.5f, bounds.yMin + 0.5f)
            });

            // Main greenhouse (Ana Sera) + door to the interior scene
            var main = Building(nav.transform, "MainGreenhouse_AnaSera", ArtMainGreenhouse, new Vector2(0f, 6f));
            var door = Box(main.transform, "Door_ToGreenhouse", new Vector2(0.77f, 4.0f), new Vector2(1.6f, 2.4f));
            var sd = door.AddComponent<SceneDoor>();
            sd.targetScene = GameManager.GreenhouseScene; sd.targetSpawnId = "from_garden"; sd.label = "Seraya Gir";
            sd.priority = 10; sd.standPoint = Child(door.transform, "Stand", new Vector2(1.0f, 0.2f));
            WorldLabel(main.transform, "Seraya Gir", new Vector2(0.77f, 5.7f), 0.9f);

            // Seed shop + order board
            var shop = Building(nav.transform, "SeedShop_OrderBoard", ArtSeedShop, new Vector2(-17f, 4f));
            var shopStation = shop.AddComponent<StationInteractable>();
            shopStation.type = StationType.Shop; shopStation.title = "Tohum Dükkanı"; shopStation.priority = 2;
            shopStation.standPoint = Child(shop.transform, "Stand", new Vector2(-15.5f, -1.8f));
            var board = Box(shop.transform, "OrderBoard", new Vector2(-17f - 4.8f, 4.0f), new Vector2(1.8f, 2.8f));
            var bs = board.AddComponent<StationInteractable>();
            bs.type = StationType.OrderBoard; bs.title = "Sipariş Panosu"; bs.priority = 10;
            bs.standPoint = Child(board.transform, "Stand", new Vector2(-21.5f, 1.0f));
            WorldLabel(shop.transform, "Sipariş Panosu & Tohumlar", new Vector2(-17f, -1.6f), 0.8f);

            // Repot & soil station (Level 3)
            var repot = Building(nav.transform, "RepotSoilStation", ArtRepot, new Vector2(17f, 5f));
            var rs = repot.AddComponent<StationInteractable>();
            rs.type = StationType.RepotStation; rs.title = "Saksı & Toprak İstasyonu"; rs.requiredLevel = 3; rs.priority = 2;
            rs.standPoint = Child(repot.transform, "Stand", new Vector2(17f, -0.8f));
            WorldLabel(repot.transform, "Saksı & Toprak (Lv.3)", new Vector2(17f, -0.6f), 0.8f);

            // Expansion 1 – open growing garden (Level 4)
            Expansion(nav.transform, spotPrefab, scene, db.GetExpansion("open_garden"), ArtOpenGarden, new Vector2(-15f, -5.5f),
                new[] { new Vector2(-20f, -13f), new Vector2(-16f, -13f), new Vector2(-12f, -13f),
                        new Vector2(-20f, -16f), new Vector2(-16f, -16f), new Vector2(-12f, -16f) }, "og", null);

            // Expansion 2 – compost area (Level 5, first garden expansion)
            Expansion(nav.transform, spotPrefab, scene, db.GetExpansion("compost"), ArtCompost, new Vector2(15f, -5.5f),
                new[] { new Vector2(11f, -13f), new Vector2(15f, -13f), new Vector2(19f, -13f), new Vector2(15f, -16f) }, "cp",
                StationType.Compost);

            // Future content (locked, decorative only for the MVP)
            foreach (var (name, path, pos, lvl) in new[]
            {
                ("Future_TropicalGreenhouse", "Assets/Art/Greenhouses/TropicalGreenhouse.png", new Vector2(-18f, 19f), 10),
                ("Future_NewGreenhouseArea", "Assets/Art/Greenhouses/NewGreenhouseArea.png", new Vector2(0f, 20f), 15),
                ("Future_ExoticGreenhouse", "Assets/Art/Greenhouses/ExoticGreenhouse.png", new Vector2(18f, 19f), 20),
            })
            {
                var b = Building(nav.transform, name, path, pos);
                b.GetComponent<SpriteRenderer>().color = new Color(0.7f, 0.7f, 0.75f);
                WorldLabel(b.transform, $"Kilitli • Lv.{lvl}", pos + new Vector2(0, -3.8f), 0.9f);
            }

            Spawn("start", new Vector2(2f, -1.5f));
            Spawn("from_greenhouse", new Vector2(1.2f, 0f));
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.position = new Vector3(2f, -1.5f, 0);

            BakeAndSave(nav, "Garden");
            EditorSceneManager.SaveScene(scene, $"{ScenesDir}/Garden.unity");
        }

        static void Expansion(Transform nav, GameObject spotPrefab, Scene scene, ExpansionData data, string art, Vector2 pos,
                              Vector2[] spotPositions, string prefix, StationType? station)
        {
            var building = Building(nav, "Expansion_" + data.id, art, pos);
            if (station.HasValue)
            {
                var st = building.AddComponent<StationInteractable>();
                st.type = station.Value; st.title = "Kompost Kutusu"; st.priority = 2;
                st.requiredExpansionId = data.id;
                st.standPoint = Child(building.transform, "Stand", pos + new Vector2(0, -4.6f));
            }

            // Yard in front of the building: NotWalkable while locked, removed (and NavMesh rebaked) on unlock.
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in spotPositions) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); }
            var yardRect = Rect.MinMaxRect(minX - 2f, minY - 1.5f, maxX + 2f, maxY + 1.6f);
            var blocker = Obstacle(nav, $"LockedYard_{data.id}", new[]
            {
                new Vector2(yardRect.xMin, yardRect.yMin), new Vector2(yardRect.xMin, yardRect.yMax),
                new Vector2(yardRect.xMax, yardRect.yMax), new Vector2(yardRect.xMax, yardRect.yMin)
            });
            var fence = SpriteGO(blocker.transform, "PLACEHOLDER_LockedFence", Single(PhWhite), yardRect.center, -50);
            fence.sortingLayerName = "Background";
            fence.color = new Color(0.45f, 0.32f, 0.2f, 0.35f);
            fence.transform.localScale = new Vector3(yardRect.width, yardRect.height, 1);

            var sign = Box(null, $"LockSign_{data.id}", new Vector2(pos.x, (pos.y + yardRect.yMin) * 0.5f),
                           new Vector2(yardRect.width, pos.y + 3f - yardRect.yMin));
            var zone = sign.AddComponent<ExpansionZone>();
            zone.data = data; zone.priority = 15;
            zone.standPoint = Child(sign.transform, "Stand", new Vector2(pos.x, yardRect.yMin - 1.2f));
            zone.tintWhenLocked = new[] { building.GetComponent<SpriteRenderer>() };
            zone.label = WorldLabel(sign.transform, "", new Vector2(pos.x, yardRect.center.y), 1f);

            var spots = new List<GameObject>();
            for (int i = 0; i < spotPositions.Length; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(spotPrefab, scene);
                go.transform.position = spotPositions[i];
                go.transform.localScale = Vector3.one * 1.25f;
                go.name = $"{prefix}_Spot_{i:00}";
                var pc = go.GetComponent<PlantController>();
                pc.spotId = $"{prefix}_{i:00}"; pc.spotLight = LightPreference.Bright; pc.requiredExpansionId = data.id;
                go.transform.SetParent(sign.transform, true);
                spots.Add(go);
            }
            zone.disableWhenUnlocked = new[] { blocker };
            zone.enableWhenUnlocked = new GameObject[0];
        }

        // ------------------------------------------------------------------ helpers

        static void SetupCameraAndLight(Rect bounds, float size, float min, float max)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = size;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.75f, 0.45f);
            camGo.transform.position = new Vector3(bounds.center.x, bounds.center.y, -10f);
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.AddComponent<AudioListener>();
            var follow = camGo.AddComponent<CameraFollow>();
            follow.bounds = bounds; follow.minSize = min; follow.maxSize = max;

            var lightGo = new GameObject("Global Light 2D");
            var light = lightGo.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f; light.color = Color.white;
        }

        static GameObject NavRoot()
        {
            var nav = new GameObject("NavMesh");
            nav.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var surface = nav.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.defaultArea = 0;
            surface.layerMask = ~0;
            surface.hideEditorLogs = true;
            nav.AddComponent<CollectSources2d>();
            var mgr = nav.AddComponent<NavMeshManager>();
            mgr.surface = surface;
            return nav;
        }

        static void BakeAndSave(GameObject nav, string sceneName)
        {
            Physics2D.SyncTransforms();
            var surface = nav.GetComponent<NavMeshSurface>();
            surface.BuildNavMesh();
            if (surface.navMeshData == null) { Debug.LogError($"[NavMesh] Bake failed for {sceneName}."); return; }
            string path = $"{ScenesDir}/NavMesh_{sceneName}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
            surface.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            var tri = NavMesh.CalculateTriangulation();
            Debug.Log($"[NavMesh] {sceneName} baked: {tri.indices.Length / 3} triangles -> {path}");
            EditorUtility.SetDirty(surface);
        }

        static GameObject Walkable(Transform parent, string name, Vector2[] poly)
        {
            var go = new GameObject("Walkable_" + name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.identity;
            var col = go.AddComponent<PolygonCollider2D>();
            col.isTrigger = true; col.points = poly;
            var mod = go.AddComponent<NavMeshModifier>();
            mod.overrideArea = true; mod.area = 0;
            return go;
        }

        static GameObject Obstacle(Transform parent, string name, Vector2[] poly)
        {
            var go = new GameObject("Obstacle_" + name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.identity;
            var col = go.AddComponent<PolygonCollider2D>();
            col.isTrigger = true; col.points = poly;
            var mod = go.AddComponent<NavMeshModifier>();
            mod.overrideArea = true; mod.area = NotWalkable;
            return go;
        }

        /// <summary>Provided building sprite; its alpha outline (physics shape) becomes the NavMesh obstacle and tap area.</summary>
        static GameObject Building(Transform nav, string name, string artPath, Vector2 pos)
        {
            var sr = SpriteGO(null, name, Single(artPath), pos, 0);
            var go = sr.gameObject;
            go.transform.SetParent(nav, true);
            go.transform.rotation = Quaternion.identity;
            go.transform.position = pos;
            var col = go.AddComponent<PolygonCollider2D>();   // auto-generated from the sprite's physics shape
            col.isTrigger = true;
            var mod = go.AddComponent<NavMeshModifier>();
            mod.overrideArea = true; mod.area = NotWalkable;
            sr.spriteSortPoint = SpriteSortPoint.Center;   // Y-sorted against characters (custom axis 0,1,0)
            return go;
        }

        static SpriteRenderer SpriteGO(Transform parent, string name, Sprite sprite, Vector2 localPos, int order)
        {
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            return sr;
        }

        static GameObject Box(Transform parent, string name, Vector2 worldPos, Vector2 size)
        {
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true; col.size = size;
            return go;
        }

        static Transform Child(Transform parent, string name, Vector2 worldPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, true);
            t.position = worldPos;
            return t;
        }

        static void Point(Transform parent, string name, TargetPointType type, Vector2 pos, int order = 0)
        {
            var tp = new GameObject(name).AddComponent<TargetPoint>();
            tp.transform.SetParent(parent);
            tp.transform.position = pos;
            tp.type = type; tp.order = order;
        }

        static void Spawn(string id, Vector2 pos)
        {
            var sp = new GameObject("Spawn_" + id).AddComponent<SpawnPoint>();
            sp.id = id; sp.transform.position = pos;
        }

        static UnityEngine.UI.Text WorldLabel(Transform parent, string text, Vector2 worldPos, float scale)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.identity;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingLayerName = "Overlay";
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(600, 160);
            rt.localScale = Vector3.one * 0.01f * scale;
            var t = UIFactory.Label(go.transform, "Text", text, 44, Color.white);
            t.rectTransform.Stretch();
            var outline = t.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(0.3f, 0.18f, 0.08f, 0.9f);
            outline.effectDistance = new Vector2(2, -2);
            return t;
        }
    }
}
