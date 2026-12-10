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
        const string ArtMap = "Assets/Art/Environment/Backgrounds/Map_Level0.png";   // byte-identical copy of the provided Map.png (reference)
        // Working copy of Map.png with its painted HUD filled with nearby forest, because the map now scrolls under the live HUD.
        const string ArtMapNoHud = "Assets/Art/Environment/Backgrounds/WorkingCopy_Map_Level0_NoHUD.png";
        const string MapLayout = "Assets/Art/Environment/Map_Level0_Nav.json";        // paths/obstacles traced on Map.png (pixels)
        const string HudDir = "Assets/Art/UI/HUD/";                                    // working copies cut from Map.png's HUD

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
            Sprite Hud(string n) => Single($"{HudDir}WorkingCopy_HUD_{n}.png");
            ui.hudPlayerPanel = Hud("PlayerPanel"); ui.hudXpFill = Hud("XpFill");
            ui.hudCoinPill = Hud("CoinPill"); ui.hudGemPill = Hud("GemPill"); ui.hudSettings = Hud("Settings");
            ui.hudOrders = Hud("BtnOrders"); ui.hudPlants = Hud("BtnPlants"); ui.hudShop = Hud("BtnShop");
            ui.hudBag = Hud("BtnBag"); ui.hudBuild = Hud("BtnBuild"); ui.hudCatalog = Hud("BtnCatalog");
            Sprite W(string n) => Single($"Assets/Art/UI/Windows/WorkingCopy_UI_{n}.png");
            ui.uiBody = W("WindowBody"); ui.uiShopHeader = W("ShopHeader"); ui.uiInventoryHeader = W("InventoryHeader");
            ui.uiOrdersHeader = W("OrdersHeader"); ui.uiTab = W("Tab"); ui.uiTabActive = W("TabActive"); ui.uiCell = W("Cell");
            ui.uiRow = W("Row"); ui.uiSlot = W("Slot"); ui.uiSlotSelected = W("SlotSelected"); ui.uiBuy = W("BuyButton");
            ui.uiDeliver = W("DeliverButton"); ui.uiCheck = W("CheckButton"); ui.uiTrash = W("TrashButton");
            ui.uiRewardPill = W("RewardPill"); ui.uiCoinSmall = W("CoinSmall");
            ui.uiInvTabs = new[] { W("InvTab0"), W("InvTab1"), W("InvTab2"), W("InvTab3"), W("InvTab4") };
            var tools = new Sprite[35];
            for (int r = 0; r < 5; r++) for (int c = 0; c < 7; c++) tools[r * 7 + c] = DataAssetBuilder.Tool(r, c);
            ui.toolIcons = tools;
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
            // Radius ~ half the body width so walking characters steer around each other instead of overlapping.
            agent.radius = 0.4f; agent.height = 1f; agent.baseOffset = 0f;
            agent.speed = customer ? 2.0f : 4.5f; agent.acceleration = 30f; agent.angularSpeed = 0f;
            agent.stoppingDistance = 0.08f; agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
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
            SetupCameraAndLight(bounds, bounds.height / 2f, 2.8f, bounds.height / 2f, false);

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
            var queue = new[] { Px(575, 765), Px(705, 765), Px(400, 895) };   // ~1.5 bodies apart; no one stands under another's bubble
            for (int i = 0; i < queue.Length; i++) Point(pts, $"Queue_{i}", TargetPointType.Queue, queue[i], i);
            var browse = new[] { Px(275, 905), Px(640, 905), Px(900, 865), Px(1120, 905), Px(620, 625), Px(1040, 625), Px(1225, 625), Px(1350, 770) };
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
            void Spot(Vector2 p, LightPreference light, float scale = 0.62f)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(spotPrefab, scene);
                go.transform.SetParent(spots);
                go.transform.position = p;
                go.transform.localScale = Vector3.one * scale;
                go.name = $"GH_Spot_{n:00}";
                var pc = go.GetComponent<PlantController>();
                pc.spotId = $"gh_{n:00}"; pc.spotLight = light;
                pc.matureScale = 0.95f;   // plant (with its own pot) about the size of the painted pots
                PrefabUtility.RecordPrefabInstancePropertyModifications(pc);
                n++;
            }
            foreach (var x in new[] { 575f, 628f, 681f }) Spot(Px(x, 512), LightPreference.Bright);
            foreach (var x in new[] { 1010f, 1075f }) Spot(Px(x, 512), LightPreference.Bright);
            foreach (var x in new[] { 795f, 865f, 935f, 1005f }) Spot(Px(x, 688), LightPreference.Bright);
            foreach (var x in new[] { 290f, 355f, 420f, 485f }) Spot(Px(x, 752), LightPreference.Partial);
            foreach (var x in new[] { 1095f, 1150f }) Spot(Px(x, 765), LightPreference.Shade);
            // Shelves, side tables and the plant stand of the empty interior: filling them gives the "full greenhouse" look.
            const float shelf = 0.4f;
            foreach (var (y, xs) in new[] { (399f, new[] { 315f, 365f, 412f }), (457f, new[] { 315f, 365f, 412f }), (517f, new[] { 315f, 365f, 412f }) })
                foreach (var x in xs) Spot(Px(x, y - (x - 315f) * 0.2f), LightPreference.Partial, shelf);
            foreach (var y in new[] { 435f, 488f, 538f })
                foreach (var x in new[] { 1160f, 1215f, 1270f }) Spot(Px(x, y), LightPreference.Partial, shelf);
            foreach (var y in new[] { 428f, 478f }) Spot(Px(1462f, y), LightPreference.Shade, shelf);
            Spot(Px(1345, 558), LightPreference.Partial, 0.5f);
            foreach (var x in new[] { 1455f, 1505f }) Spot(Px(x, 640), LightPreference.Shade, 0.5f);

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

        [System.Serializable] class Poly { public float[] p; }
        [System.Serializable] class Layout
        {
            public Poly[] walkable, obstacles;
            public Poly openGardenPlot, openGardenGate, compostPlot, compostGate;
        }

        static Vector2[] ToWorld(Poly poly)
        {
            var pts = new Vector2[poly.p.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = Px(poly.p[2 * i], poly.p[2 * i + 1]);
            return pts;
        }

        /// <summary>
        /// Level-0 garden = the provided Map.png, shown whole (fixed camera, letterboxed 16:9).
        /// Walkable paths, obstacles and locked plots come from Map_Level0_Nav.json, traced on that image.
        /// Its painted HUD is covered by the live HUD (UIManager) placed on the same pixels.
        /// </summary>
        static void BuildGarden(GameObject playerPrefab, GameObject spotPrefab, GameDatabase db)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var bounds = new Rect(-BgW / 200f, -BgH / 200f, BgW / 100f, BgH / 100f);
            // Scrolling map, 3x closer by default (zoom out with wheel / pinch up to the whole map).
            SetupCameraAndLight(bounds, bounds.height / 6f, bounds.height / 6f, bounds.height / 2f, false);

            var map = SpriteGO(null, "Background_Map_Level0", Single(ArtMapNoHud), Vector2.zero, -100);
            map.sortingLayerName = "Background";

            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(MapLayout));
            var nav = NavRoot();
            for (int i = 0; i < layout.walkable.Length; i++) Walkable(nav.transform, $"MapPath_{i}", ToWorld(layout.walkable[i]));
            for (int i = 0; i < layout.obstacles.Length; i++) Obstacle(nav.transform, $"MapObstacle_{i}", ToWorld(layout.obstacles[i]));

            // Main greenhouse door (painted) -> interior scene
            var door = Box(null, "Door_ToGreenhouse", Px(654, 400), new Vector2(0.5f, 0.8f));
            var sd = door.AddComponent<SceneDoor>();
            sd.targetScene = GameManager.GreenhouseScene; sd.targetSpawnId = "from_garden"; sd.label = "Seraya Gir";
            sd.priority = 10; sd.interactRange = 1.2f; sd.standPoint = Child(door.transform, "Stand", Px(660, 468));

            // Painted flower stall next to the door -> seed shop
            var stall = Box(null, "Stall_SeedShop", Px(758, 420), new Vector2(1.0f, 0.85f));
            var st = stall.AddComponent<StationInteractable>();
            st.type = StationType.Shop; st.title = "Çiçek Tezgahı"; st.priority = 8; st.interactRange = 1.2f;
            st.standPoint = Child(stall.transform, "Stand", Px(731, 478));

            // Hammer bubble on the painted construction site -> build / places list
            Info("HammerBubble", Px(1266, 356), new Vector2(0.6f, 0.6f), "İnşaat", "", 0, InfoInteractable.Action.OpenBuildMenu);

            // Level 1 garden beds: the painted seedling raised bed
            var bed = new GameObject("SeedlingBed_Spots").transform;
            // one spot on each of the 8 painted sprouts (stem base); a planted plant covers its sprout
            var bedPx = new[] { (940f, 660f), (960f, 672f), (971f, 647f), (991f, 661f), (1002f, 636f), (1022f, 649f), (1032f, 624f), (1054f, 636f) };
            for (int i = 0; i < bedPx.Length; i++)
                GardenSpot(scene, spotPrefab, bed, $"bed_{i:00}", Px(bedPx[i].Item1, bedPx[i].Item2), null);

            // Places (provided building art): bought in the shop, then shown on their spot of the map.
            const string B = "Assets/Art/Environment/Buildings/", G = "Assets/Art/Greenhouses/";
            Place(db, "seed_shop", B + "SeedShopOrderBoard.png", Px(418, 228), 0.11f, Px(418, 235), new Vector2(1.4f, 1.0f),
                  StationType.OrderBoard, "Sipariş Panosu");
            Place(db, "repot_station", B + "RepotSoilStation.png", Px(100, 470), 0.13f, Px(100, 480), new Vector2(1.9f, 1.1f),
                  StationType.RepotStation, "Saksı & Toprak");
            Place(db, "seed_propagation", B + "SeedPropagationStation.png", Px(1190, 405), 0.16f, Px(1180, 420), new Vector2(2.0f, 1.3f));
            Place(db, "pruning_succulent", B + "PruningSucculentArea.png", Px(950, 345), 0.16f, Px(950, 350), new Vector2(2.4f, 1.5f));
            Place(db, "pot_workshop", B + "DecorativePotWorkshop.png", Px(712, 150), 0.16f, Px(712, 155), new Vector2(2.5f, 1.2f));
            Place(db, "botanic_lab", G + "BotanicLab.png", Px(1565, 420), 0.13f, Px(1562, 425), new Vector2(2.0f, 1.1f));
            Place(db, "tropical_greenhouse", G + "TropicalGreenhouse.png", Px(1130, 200), 0.15f, Px(1130, 205), new Vector2(2.0f, 1.6f));
            Place(db, "new_greenhouse", G + "NewGreenhouseArea.png", Px(1290, 550), 0.17f, Px(1290, 555), new Vector2(2.6f, 1.9f));
            Place(db, "exotic_greenhouse", G + "ExoticGreenhouse.png", Px(1460, 145), 0.17f, Px(1460, 150), new Vector2(2.3f, 1.7f));

            // Level 4: open growing garden = fenced plot bottom-left (gets a walkable gate on unlock)
            Expansion(nav.transform, spotPrefab, scene, db.GetExpansion("open_garden"), layout.openGardenPlot, layout.openGardenGate,
                ArtOpenGarden, Px(257, 835), 0.17f, Px(258, 830),
                new[] { Px(222, 832), Px(262, 820), Px(300, 838), Px(250, 862) }, "og", null);

            // Level 5: compost area = fenced plot bottom-right (first garden expansion)
            Expansion(nav.transform, spotPrefab, scene, db.GetExpansion("compost"), layout.compostPlot, layout.compostGate,
                ArtCompost, Px(1458, 745), 0.18f, Px(1478, 768),
                new[] { Px(1352, 788), Px(1395, 800) }, "cp", StationType.Compost);

            Spawn("start", Px(800, 655));   // path junction below the shop: clear of both painted girls   // beside (not on top of) the girl painted in front of the greenhouse
            Spawn("from_greenhouse", Px(660, 470));
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.position = Px(700, 505);
            player.transform.localScale = Vector3.one * 0.34f;   // painted characters on the map are ~70 px tall
            player.GetComponent<PlayerController>().moveSpeed = 1.4f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(player.GetComponent<PlayerController>());
            PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);

            BakeAndSave(nav, "Garden");
            EditorSceneManager.SaveScene(scene, $"{ScenesDir}/Garden.unity");
        }

        static void Info(string name, Vector2 pos, Vector2 size, string title, string message, int level,
                         InfoInteractable.Action action = InfoInteractable.Action.Toast)
        {
            var go = Box(null, "Info_" + name, pos, size);
            var info = go.AddComponent<InfoInteractable>();
            info.title = title; info.message = message; info.requiredLevel = level; info.action = action; info.priority = 3;
        }

        /// <summary>A buyable place without its own walkable plot: tap zone while locked, provided art (+ station) once owned.</summary>
        static void Place(GameDatabase db, string id, string art, Vector2 artPos, float artScale, Vector2 zonePos, Vector2 zoneSize,
                          StationType? station = null, string stationTitle = null)
        {
            var data = db.GetExpansion(id);
            if (data == null) { Debug.LogError($"[Botanical] Place data missing: {id}"); return; }
            var sign = Box(null, $"LockSign_{id}", zonePos, zoneSize);
            var zone = sign.AddComponent<ExpansionZone>();
            zone.data = data; zone.priority = 6;
            zone.label = WorldLabel(sign.transform, "", zonePos + new Vector2(0, -zoneSize.y * 0.5f), 0.14f);
            zone.tintWhenLocked = new SpriteRenderer[0];

            var content = new GameObject($"Unlocked_{id}");
            var building = SpriteGO(content.transform, "Art_" + id, Single(art), artPos, 0);
            building.transform.localScale = Vector3.one * artScale;
            building.spriteSortPoint = SpriteSortPoint.Pivot;
            building.sortingOrder = -10;
            var tap = Box(content.transform, "Tap_" + id, zonePos, zoneSize);
            if (station.HasValue)
            {
                var stc = tap.AddComponent<StationInteractable>();
                stc.type = station.Value; stc.title = stationTitle ?? data.displayName; stc.priority = 5; stc.interactRange = 1.8f;
                stc.requiredExpansionId = id;
            }
            else
            {
                var info = tap.AddComponent<InfoInteractable>();
                info.title = data.displayName; info.message = data.description; info.priority = 4;
            }
            zone.enableWhenUnlocked = new[] { content };
            zone.disableWhenUnlocked = new GameObject[0];
            content.SetActive(false);
        }

        static GameObject GardenSpot(Scene scene, GameObject spotPrefab, Transform parent, string id, Vector2 pos, string expansionId)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(spotPrefab, scene);
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.3f;   // map scale
            go.name = "Garden_Spot_" + id;
            go.GetComponent<CircleCollider2D>().radius = 0.7f;   // keeps a finger-sized tap area at this scale
            var pc = go.GetComponent<PlantController>();
            pc.spotId = "garden_" + id; pc.spotLight = LightPreference.Bright; pc.interactRange = 1.6f;
            pc.requiredExpansionId = expansionId;
            pc.matureScale = 0.8f;
            // On the map the beds are painted already: an empty spot is a soft soil marker, not a floating pot.
            var marker = pc.emptyPotRenderer;
            marker.sprite = Single(PhCircle);
            marker.color = expansionId == null ? new Color(1f, 1f, 1f, 0f)          // seedling bed: the painted sprout is the marker
                                               : new Color(1f, 0.95f, 0.75f, 0.55f);
            marker.transform.localScale = new Vector3(0.9f, 0.45f, 1f);
            marker.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
            PrefabUtility.RecordPrefabInstancePropertyModifications(marker.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(pc);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.GetComponent<CircleCollider2D>());
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            return go;
        }

        static void Expansion(Transform nav, GameObject spotPrefab, Scene scene, ExpansionData data, Poly plot, Poly gate,
                              string art, Vector2 artPos, float artScale, Vector2 stationPos, Vector2[] spotPositions, string prefix,
                              StationType? station)
        {
            // The fenced plot is walkable but disconnected while locked; the gate path connects it on unlock (runtime rebake).
            Walkable(nav, $"Plot_{data.id}", ToWorld(plot));
            var gateGo = Walkable(nav, $"Gate_{data.id}", ToWorld(gate));

            var plotPts = ToWorld(plot);
            var min = plotPts[0]; var max = plotPts[0];
            foreach (var p in plotPts) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            var rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);

            var sign = Box(null, $"LockSign_{data.id}", rect.center, rect.size);
            var zone = sign.AddComponent<ExpansionZone>();
            zone.data = data; zone.priority = 15;
            zone.label = WorldLabel(sign.transform, "", rect.center + new Vector2(0, -0.3f), 0.16f);
            zone.tintWhenLocked = new SpriteRenderer[0];

            // Revealed when unlocked: the provided building artwork on the plot + its plant spots / station.
            var content = new GameObject($"Unlocked_{data.id}");
            var building = SpriteGO(content.transform, "Art_" + data.id, Single(art), artPos, 0);
            building.transform.localScale = Vector3.one * artScale;
            building.spriteSortPoint = SpriteSortPoint.Pivot;
            building.sortingOrder = -10;
            if (station.HasValue)
            {
                var stGo = Box(content.transform, "Station_" + data.id, stationPos, new Vector2(1.6f, 1.0f));
                var stc = stGo.AddComponent<StationInteractable>();
                stc.type = station.Value; stc.title = "Kompost Kutusu"; stc.priority = 5; stc.interactRange = 1.6f;
                stc.requiredExpansionId = data.id;
            }
            for (int i = 0; i < spotPositions.Length; i++)
                GardenSpot(scene, spotPrefab, content.transform, $"{prefix}_{i:00}", spotPositions[i], data.id);

            zone.enableWhenUnlocked = new[] { gateGo, content };
            zone.disableWhenUnlocked = new GameObject[0];
            gateGo.SetActive(false);   // baked in the locked state
            content.SetActive(false);
        }

        // ------------------------------------------------------------------ helpers

        static void SetupCameraAndLight(Rect bounds, float size, float min, float max, bool fixedFrame)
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
            follow.fixedFrame = fixedFrame;
            follow.letterboxAspect = bounds.width / bounds.height;   // same framing on every screen -> HUD matches the art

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
            float ps = parent ? Mathf.Max(0.0001f, parent.lossyScale.x) : 1f;
            rt.localScale = Vector3.one * 0.01f * scale / ps;   // same size on screen whatever the sign's scale
            var t = UIFactory.Label(go.transform, "Text", text, 44, Color.white);
            t.rectTransform.Stretch();
            var outline = t.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(0.3f, 0.18f, 0.08f, 0.9f);
            outline.effectDistance = new Vector2(2, -2);
            return t;
        }
    }
}
