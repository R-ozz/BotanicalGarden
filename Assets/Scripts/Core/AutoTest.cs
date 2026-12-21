using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BotanicalGarden.AI;
using BotanicalGarden.Data;
using BotanicalGarden.Player;
using BotanicalGarden.Systems;
using BotanicalGarden.World;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace BotanicalGarden.Core
{
    /// <summary>
    /// Scripted end-to-end check, only active when the game is started with "-autotest".
    /// Uses a separate save file (autotest_save.json) and writes "[AutoTest]" PASS/FAIL lines plus screenshots
    /// to Application.persistentDataPath, then quits. Normal play is unaffected.
    /// </summary>
    public class AutoTest : MonoBehaviour
    {
        int _pass, _fail;
        string _shots;

        void Check(bool ok, string what)
        {
            if (ok) _pass++; else _fail++;
            Debug.Log($"[AutoTest] {(ok ? "PASS" : "FAIL")} - {what}");
        }

        const float HardLimitSeconds = 300f;
        bool _done;

        void Update()
        {
            // Watchdog: a scripted test must never hang the machine.
            if (!_done && Time.realtimeSinceStartup > HardLimitSeconds)
            {
                _done = true;
                Debug.LogError($"[AutoTest] FAIL - hard time limit {HardLimitSeconds}s reached. {_pass} passed, {_fail} failed so far.");
                Application.Quit(3);
            }
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            GameClock.IgnoreFocus = true;
            _shots = Application.persistentDataPath;
            Debug.Log("[AutoTest] Starting end-to-end test.");
            yield return new WaitForSeconds(1.5f);
            SaveManager.Instance.NewGame();
            yield return null;

            // ---------- Garden
            Check(SceneManager.GetActiveScene().name == GameManager.GardenScene, "Game starts in Garden scene");
            var player = FindAnyObjectByType<PlayerController>();
            Check(player != null && player.Agent.isOnNavMesh, "Player agent is on the Garden NavMesh");
            if (player != null)
            {
                // Facing: walk left, then right; the art row named "Walk_right" is the one that faces left.
                var body = player.GetComponentInChildren<CharacterAnimator>()?.body;
                var home = player.transform.position;
                // along the paved paths from the spawn junction: down-left path, then back up the right-hand path
                foreach (var (dir, shot, row) in new[] { (-1f, "00a_walk_left", "_right_"), (1f, "00b_walk_right", "_left_") })
                {
                    var goal = dir < 0 ? home + new Vector3(-1.5f, -0.69f, 0f) : home + new Vector3(1.5f, 0.43f, 0f);
                    if (!NavMesh.SamplePosition(goal, out var hit, 0.5f, NavMesh.AllAreas)) { Check(false, $"Facing test target {goal} on NavMesh"); continue; }
                    player.MoveTo(hit.position);
                    yield return new WaitForSeconds(0.45f);
                    string sprite = body && body.sprite ? body.sprite.name : "";
                    var v = player.Agent.velocity;
                    bool sideways = Mathf.Abs(v.x) > Mathf.Abs(v.y) && Mathf.Sign(v.x) == dir;
                    Check(sideways && sprite.Contains(row), $"Walking {(dir < 0 ? "left" : "right")} uses the matching art ({sprite}, v={v.x:0.00},{v.y:0.00})");
                    Shot(shot);
                    yield return new WaitForEndOfFrame(); yield return null;
                    yield return new WaitForSeconds(dir < 0 ? 1.6f : 1.2f);   // let her finish the walk
                }
            }
            var door = FindObjectsByType<SceneDoor>(FindObjectsSortMode.None).FirstOrDefault();
            Check(door != null && PathComplete(player.transform.position, door.StandPosition), "NavMesh path Garden spawn -> greenhouse door");
            if (player != null && door != null)
            {
                player.MoveTo(door.StandPosition);
                float t = 0;
                while (t < 15f && !(player.Arrived && Vector2.Distance(player.transform.position, door.StandPosition) < 1.5f)) { t += Time.deltaTime; yield return null; }
                Check(Vector2.Distance(player.transform.position, door.StandPosition) < 1.5f, $"Player walked to the door via NavMesh in {t:0.0}s");
            }
            Shot("01_garden");
            yield return new WaitForEndOfFrame(); yield return null;
            var bed = FindObjectsByType<PlantController>(FindObjectsSortMode.None).Where(p => string.IsNullOrEmpty(p.requiredExpansionId)).OrderBy(p => p.spotId).ToArray();
            Check(bed.Length >= 6, $"Garden seedling bed has plant spots ({bed.Length})");
            var ui = UI.UIManager.Instance;
            Check(ui != null && ui.buildButton && ui.catalogButton && ui.inventoryButton && ui.ordersButton && ui.shopButton && ui.settingsButton,
                  "Map HUD buttons exist (orders, plants, shop, bag, build, catalog, settings)");
            if (ui != null)
            {
                ui.catalogButton.onClick.Invoke();
                yield return new WaitForSeconds(0.4f);
                Check(ui.catalogWindow.activeSelf, "Catalog button opens the plant catalog");
                Shot("01b_catalog");
                yield return new WaitForEndOfFrame(); yield return null;
                ui.CloseAll();
                ui.buildButton.onClick.Invoke();
                yield return new WaitForSeconds(0.4f);
                Check(ui.buildWindow.activeSelf, "Build (hammer) button opens the expansion list");
                Shot("01c_build");
                yield return new WaitForEndOfFrame(); yield return null;
                ui.CloseAll();
            }
            yield return new WaitForSeconds(0.5f);

            // ---------- Greenhouse
            GameManager.Instance.TravelTo(GameManager.GreenhouseScene, "from_garden");
            yield return new WaitForSeconds(1.5f);
            Check(SceneManager.GetActiveScene().name == GameManager.GreenhouseScene, "Travelled to Greenhouse scene");
            player = FindAnyObjectByType<PlayerController>();
            Check(player != null && player.Agent.isOnNavMesh, "Player agent is on the Greenhouse NavMesh");
            var points = FindObjectsByType<TargetPoint>(FindObjectsSortMode.None);
            var entrance = points.First(p => p.type == TargetPointType.Entrance);
            int reachable = points.Count(p => p != entrance && PathComplete(entrance.transform.position, p.transform.position));
            Check(reachable == points.Length - 1, $"All customer target points reachable from entrance ({reachable}/{points.Length - 1})");
            Check(FindObjectsByType<PlantController>(FindObjectsSortMode.None).Length == 0, "New greenhouse starts empty (no pre-placed pots)");
            Shot("02a_greenhouse_empty");
            yield return new WaitForEndOfFrame(); yield return null;

            // ---------- Layered sorting (configuration checks)
            var pg = player.GetComponent<UnityEngine.Rendering.SortingGroup>();
            Check(pg != null && pg.sortingLayerName == SortingLayers.Characters, "Player sorts on the shared Y-sorted 'Characters' layer");
            var counterL = GameObject.Find("Occluder_GH_CounterLeft");
            var counterR = GameObject.Find("Occluder_GH_CounterRight");
            Check(counterL && counterR && counterL.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingLayerName == SortingLayers.Characters,
                  "Fixed cashier counter is a separate Y-sorted cutout (left + right part)");
            var bgArt = GameObject.Find("Background_GreenhouseInterior_Yeni");
            Check(bgArt && bgArt.GetComponent<SpriteRenderer>().sortingLayerName == SortingLayers.Background, "Greenhouse art is on the Background layer");
            Check(UI.UIManager.Instance.canvas.sortingLayerName == SortingLayers.UI, "UI canvas is on the UI sorting layer");

            // ---------- Placement system
            var db = GameDatabase.Instance;
            var ps = PlacementSystem.Instance;
            Check(ps != null, "PlacementSystem present in Greenhouse");
            var potData = db.GetItem("place_pot_terracotta") as PlaceableData;
            var benchData = db.GetItem("place_bench") as PlaceableData;
            Check(potData && benchData && potData.prefab && benchData.prefab, "Placeable data + prefabs exist (pot, bench)");
            Check(InventoryManager.Instance.Count(potData) == 2 && InventoryManager.Instance.Count(benchData) == 1, "New game gives 2 pots + 1 bench in the inventory");
            Check(PlacementSystem.Capacity == db.economy.greenhouseBaseCapacity + db.economy.greenhouseCapacityPerLevel * (LevelManager.Instance.Level - 1),
                  $"Greenhouse capacity follows level ({PlacementSystem.Capacity})");
            Vector3 G(float x, float y) => entrance.transform.position + new Vector3((x - 838f) / 100f, (600f - y) / 100f, 0f);   // image px -> world
            int potsBefore = InventoryManager.Instance.Count(potData);
            Check(ps.BeginPlace(potData) && PlacementSystem.IsPlacing, "Inventory 'Yerleştir' starts placement mode");
            ps.MoveGhostTo(G(838, 650));
            Check(!ps.GhostValid, "Ghost is red in the door corridor");
            ps.MoveGhostTo(G(300, 860));
            Check(!ps.GhostValid, "Ghost is red in the cashier / queue area");
            ps.MoveGhostTo(G(1150, 700));
            Check(ps.GhostValid, "Ghost is green on free floor");
            Shot("02b_placement_ghost");
            yield return new WaitForEndOfFrame(); yield return null;
            ps.Confirm();
            Check(!PlacementSystem.IsPlacing && PlacementSystem.Used == 1 && InventoryManager.Instance.Count(potData) == potsBefore - 1, "Confirm places the pot and uses 1 from the inventory");
            ps.BeginPlace(potData);
            ps.MoveGhostTo(G(1150, 700));
            Check(!ps.GhostValid, "Ghost is red on top of another object (no overlap)");
            ps.Rotate();
            Check(ps.Ghost != null && ps.Ghost.Flipped, "Rotate (flip) works in placement mode");
            ps.MoveGhostTo(G(1320, 800));
            Check(ps.GhostValid, "Second pot fits next to it");
            ps.Confirm();
            ps.BeginPlace(benchData);
            ps.MoveGhostTo(G(1150, 870));
            if (!ps.GhostValid) Debug.Log($"[AutoTest] info - bench invalid: {ps.LastReason} at {ps.Ghost.transform.position}");
            ps.Confirm();
            Check(PlacementSystem.Used == 3, $"Bench placed (3 objects, {PlacementSystem.Used})");
            yield return null;
            float rb = 0f;
            while (NavMeshManager.Instance.IsRebaking && rb < 5f) { rb += Time.unscaledDeltaTime; yield return null; }
            yield return new WaitForSeconds(0.3f);
            Check(ps.PathOk(), "After placing, the door -> cashier path is still open (async NavMesh rebake)");
            var placedBench = ps.Spawned.First(o => o.Data == benchData);
            bool benchBlocks = NavMesh.SamplePosition(placedBench.transform.position, out var bh, 0.05f, NavMesh.AllAreas);
            Check(!benchBlocks, "Placed bench is a NavMesh obstacle");
            // Move + remove
            var firstPot = ps.Spawned.First(o => o.Data == potData);
            var oldCell = firstPot.Cell;
            ps.BeginMove(firstPot);
            ps.MoveGhostTo(G(1450, 860));
            bool moveValid = ps.GhostValid;
            ps.Confirm();
            Check(moveValid && firstPot.Cell != oldCell && PlacementSystem.Records.Any(r => r.uid == firstPot.Uid && r.cellX == firstPot.Cell.x), "Move: pot moved and the save record updated");
            ps.OpenObjectMenu(placedBench);
            ps.Remove();
            Check(PlacementSystem.Used == 2 && InventoryManager.Instance.Count(benchData) == 1, "Remove: bench back in the inventory");
            ps.BeginPlace(benchData);
            ps.MoveGhostTo(G(1150, 870));
            if (!ps.GhostValid) Debug.Log($"[AutoTest] info - bench invalid: {ps.LastReason} at {ps.Ghost.transform.position}");
            ps.Confirm();
            yield return new WaitForSeconds(0.5f);
            Shot("02c_placed_furniture");
            yield return new WaitForEndOfFrame(); yield return null;

            // ---------- Plants in the placed pots / bench: plant, water, grow, harvest
            var daisy = db.GetPlant("daisy");
            var spots = FindObjectsByType<PlantController>(FindObjectsSortMode.None).Where(s => !string.IsNullOrEmpty(s.spotId)).OrderBy(s => s.spotId).ToArray();
            Check(spots.Length == 5, $"Placed pots + bench give plant slots ({spots.Length})");
            int coins0 = EconomyManager.Instance.Coins;
            bool planted = PlantManager.Instance.Plant(spots[0].spotId, daisy);
            Check(planted, "Plant a Daisy seed in a placed pot");
            var st = PlantManager.Instance.Get(spots[0].spotId);
            st.waterSeconds = 0f;
            Check(PlantManager.Instance.Water(spots[0].spotId) && EconomyManager.Instance.Coins == coins0 - db.economy.wateringCost, "Watering works and costs coins");
            float g0 = st.growthSeconds;
            yield return new WaitForSeconds(2f);
            Check(st.growthSeconds > g0, $"Plant grows during active play ({g0:0.0}s -> {st.growthSeconds:0.0}s)");
            UI.UIManager.Instance.OpenPlantActions(spots[0]);
            yield return new WaitForSeconds(0.2f);
            Shot("02_planted");
            yield return new WaitForEndOfFrame(); yield return null;
            UI.UIManager.Instance.CloseContextPanels();
            string scan = PlantManager.Instance.Scan(spots[0].spotId);
            Check(scan.Contains("Papatya") && scan.Contains("Bakım"), "Scanner reports status, problem and care");
            st.growthSeconds = daisy.growingDuration;
            st.hasPests = true;
            yield return new WaitForSeconds(0.6f);
            Check(PlantManager.Instance.Scan(spots[0].spotId).Contains("Zararlı"), "Scanner detects pests");
            st.hasPests = false;
            st.health = 10f;
            Check(PlantManager.Instance.GrowthMultiplier(st, daisy) == 0f, "Wilted plant stops growing (but is not removed)");
            st.health = 100f;
            int before = InventoryManager.Instance.Count(daisy.productItem);
            Check(PlantManager.Instance.Harvest(spots[0].spotId), "Harvest a ready Daisy");
            Check(InventoryManager.Instance.Count(daisy.productItem) > before, "Harvest adds product to inventory");
            Check(PlantManager.Instance.Get(spots[0].spotId).IsEmpty, "Spot is empty again after harvest");
            PlantManager.Instance.Plant(spots[1].spotId, daisy);
            var potWithPlant = spots[1].GetComponentInParent<PlacedObject>();
            ps.OpenObjectMenu(potWithPlant);
            ps.Remove();
            Check(ps.Spawned.Contains(potWithPlant), "An object with a plant in it cannot be removed");
            ps.CancelPlacement();

            // Stock for customers
            InventoryManager.Instance.Add(daisy.productItem, 4);
            InventoryManager.Instance.Add(db.GetPlant("rose").productItem, 2);

            // ---------- Customers (NavMesh + pool) -> cashier queue -> dialogue sale
            var cm = CustomerManager.Instance;
            Check(cm != null, "CustomerManager present in Greenhouse");
            var cfg = db.economy;
            float approachSaved = cfg.approachPlayerChanceGreenhouse;
            cfg.approachPlayerChanceGreenhouse = 0f;   // this part tests the cashier path only
            cm.enabled = false;   // test spawns its own customers (no timer spawns in between)
            var customers = new List<CustomerAI>();
            for (int i = 0; i < 3; i++) { customers.Add(cm.Spawn()); yield return new WaitForSeconds(0.4f); }
            yield return null;
            Check(customers.All(c => c != null && c.GetComponent<NavMeshAgent>().isOnNavMesh), "3 customers spawned on the NavMesh");
            Check(customers.All(c => c.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingLayerName == SortingLayers.Characters),
                  "Customers sort on the 'Characters' layer (same as player and furniture)");
            var bubbleGroup = customers[0].bubble ? customers[0].bubble.GetComponentInParent<UnityEngine.Rendering.SortingGroup>() : null;
            Check(bubbleGroup != null && bubbleGroup.sortAtRoot && bubbleGroup.sortingLayerName == SortingLayers.Effects, "Speech bubble sorts on the Effects layer (sortAtRoot)");
            Time.timeScale = 3f;
            float wait = 0f;
            var maxOffMesh = 0f;
            var seenStates = new HashSet<CustomerState>();
            bool shot3 = false;
            while (wait < 90f && customers.Any(c => c != null && c.isActiveAndEnabled && !c.IsWaitingAtCounter))
            {
                foreach (var c in customers.Where(c => c != null && c.isActiveAndEnabled))
                {
                    seenStates.Add(c.State);
                    if (NavMesh.SamplePosition(c.transform.position, out var hit, 2f, NavMesh.AllAreas))
                        maxOffMesh = Mathf.Max(maxOffMesh, Vector2.Distance(hit.position, c.transform.position));
                    else maxOffMesh = 99f;
                }
                wait += Time.unscaledDeltaTime;
                if (!shot3 && wait > 0.7f) { shot3 = true; Shot("03_customers_browsing"); }
                yield return null;
            }
            Time.timeScale = 1f;
            var alive = customers.Where(c => c != null && c.isActiveAndEnabled).ToList();
            Check(alive.Count > 0 && alive.All(c => c.IsWaitingAtCounter), $"Customers browsed and queued at the cashier ({alive.Count} waiting, {wait:0}s)");
            Check(seenStates.Contains(CustomerState.Browsing) && seenStates.Contains(CustomerState.SelectingPlant), "State machine went through Browsing and SelectingPlant");
            Check(maxOffMesh < 0.2f, $"Customers stayed on the NavMesh (max offset {maxOffMesh:0.00})");
            var positions = alive.Select(c => (Vector2)c.transform.position).ToList();
            bool overlap = false;
            for (int i = 0; i < positions.Count; i++) for (int j = i + 1; j < positions.Count; j++) if (Vector2.Distance(positions[i], positions[j]) < 0.3f) overlap = true;
            Check(!overlap, "Queued customers do not overlap (reserved queue slots)");
            Shot("04_queue");
            yield return new WaitForEndOfFrame(); yield return null;

            var dlg = UI.DialogueUI.Instance;
            int coinsBeforeSales = EconomyManager.Instance.Coins;
            int sales = 0;
            bool sawStopped = false, cashierContext = true;
            Time.timeScale = 3f;
            for (int n = 0; n < alive.Count; n++)
            {
                float q = 0f;
                while (q < 12f && cm.FrontOfQueue() == null) { q += Time.unscaledDeltaTime; yield return null; }
                var front = cm.FrontOfQueue();
                if (front == null) break;
                q = 0f;
                while (q < 12f && front.QueueOrder > 0) { q += Time.unscaledDeltaTime; yield return null; }   // moves up the line
                cm.ServeNext();
                yield return null;
                if (dlg == null || !UI.DialogueUI.IsOpen) continue;
                cashierContext &= dlg.Data.context == DialogueContext.Cashier;
                sawStopped |= front.GetComponent<NavMeshAgent>().isStopped && front.State == CustomerState.Talking;
                if (n == 0) { Time.timeScale = 1f; Shot("04b_cashier_dialogue"); yield return new WaitForEndOfFrame(); yield return null; Time.timeScale = 3f; }
                int sell = System.Array.FindIndex(dlg.Data.options, o => o.action == DialogueAction.SellRequested);
                dlg.PressOption(sell >= 0 ? sell : 0);
                if (dlg.HasOffer) dlg.PressSellOffer();
                if (dlg.ReplyText.Contains("coin")) sales++;
                dlg.Close();
                yield return new WaitForSeconds(0.5f);
            }
            Time.timeScale = 1f;
            yield return new WaitForSeconds(1.5f);
            Check(sales > 0 && EconomyManager.Instance.Coins > coinsBeforeSales, $"Cashier dialogue sales paid coins ({sales} sales, +{EconomyManager.Instance.Coins - coinsBeforeSales})");
            Check(cashierContext, "Cashier conversations use cashier dialogue lines");
            Check(sawStopped, "NavMesh movement pauses while talking (agent.isStopped)");
            Check(LevelManager.Instance.TotalXp > 0, $"XP earned ({LevelManager.Instance.TotalXp})");

            // ---------- A customer comes up to the player (anywhere) -> same dialogue + sale system
            cfg.approachPlayerChanceGreenhouse = 1f;
            Time.timeScale = 3f;
            int poolBefore = FindObjectsByType<CustomerAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            var walker = cm.Spawn();
            int poolAfter = FindObjectsByType<CustomerAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            Check(poolAfter == poolBefore, $"Object pool reuses a customer that left (instances {poolBefore} -> {poolAfter})");
            float w2 = 0f;
            bool approached = false;
            // Only one customer approaches the player at a time: accept whichever customer comes up.
            CustomerAI Talker() => cm.Active.FirstOrDefault(c => c != null && c.isActiveAndEnabled && c.IsWaitingForTalk);
            while (w2 < 40f && Talker() == null)
            {
                approached |= cm.Active.Any(c => c != null && c.State == CustomerState.ApproachingPlayer);
                float before2 = w2;
                w2 += Time.unscaledDeltaTime;
                if ((int)(before2 / 2f) != (int)(w2 / 2f))
                    Debug.Log($"[AutoTest] info - walker {walker.State}, distance to player {Vector2.Distance(walker.transform.position, player.transform.position):0.00}");
                yield return null;
            }
            Time.timeScale = 1f;
            cfg.approachPlayerChanceGreenhouse = approachSaved;
            if (Talker() != null) walker = Talker();
            Check(approached && walker.IsWaitingForTalk, $"Customer walked up to the player and waits to talk ({w2:0}s, approached={approached})");
            Shot("04c_customer_near_player");
            yield return new WaitForEndOfFrame(); yield return null;
            int coinsNear = EconomyManager.Instance.Coins;
            walker.Interact(player.GetComponent<PlayerInteraction>());   // = player taps the customer
            yield return null;
            Check(UI.DialogueUI.IsOpen && dlg.Data.context != DialogueContext.Cashier, "Tapping the customer opens a near-player dialogue");
            if (UI.DialogueUI.IsOpen)
            {
                Shot("04d_near_player_dialogue");
                yield return new WaitForEndOfFrame(); yield return null;
                int pick = System.Array.FindIndex(dlg.Data.options, o => o.action == DialogueAction.SellPlant || o.action == DialogueAction.OfferAlternative);
                dlg.PressOption(pick >= 0 ? pick : 0);
                if (dlg.HasOffer) dlg.PressSellOffer();
                dlg.Close();
            }
            yield return new WaitForSeconds(0.3f);
            Check(EconomyManager.Instance.Coins > coinsNear, $"Near-player dialogue sold a plant (+{EconomyManager.Instance.Coins - coinsNear})");
            Check(walker.State == CustomerState.Leaving && !walker.GetComponent<NavMeshAgent>().isStopped, "After the talk the customer resumes NavMesh movement (leaves)");
            cm.enabled = true;

            // ---------- Orders
            OrderManager.Instance.Fill();
            var order = OrderManager.Instance.Active.FirstOrDefault();
            Check(order != null, "Order board has orders");
            if (order != null)
            {
                InventoryManager.Instance.Add(db.GetItem(order.itemId), order.amount);
                int c0 = EconomyManager.Instance.Coins;
                Check(OrderManager.Instance.Deliver(order) && EconomyManager.Instance.Coins == c0 + order.rewardCoins, "Deliver order pays coins + XP");
            }

            // ---------- Shop
            int coinsShop = EconomyManager.Instance.Coins;
            Check(ShopManager.Instance.Buy(daisy.seedItem) && EconomyManager.Instance.Coins == coinsShop - daisy.seedItem.buyPrice, "Shop: buy a seed");

            // ---------- Expansion (needs level 4 + coins + materials)
            GameManager.Instance.TravelTo(GameManager.GardenScene, "from_greenhouse");
            yield return new WaitForSeconds(1.5f);
            while (LevelManager.Instance.Level < 4) LevelManager.Instance.AddXp(50);
            EconomyManager.Instance.AddCoins(1000);
            var exp = db.GetExpansion("open_garden");
            foreach (var m in exp.requiredMaterials) InventoryManager.Instance.Add(m.item, m.amount);
            var gardenSpot = FindObjectsByType<PlantController>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(p => p.requiredExpansionId == "open_garden");
            player = FindAnyObjectByType<PlayerController>();
            bool reachBefore = gardenSpot != null && PathEndsNear(player.transform.position, gardenSpot.transform.position, 0.8f);
            Check(ExpansionManager.Instance.TryUnlock(exp), "Unlock 'Açık Yetiştirme Bahçesi'");
            yield return new WaitForSeconds(0.5f);
            bool reachAfter = gardenSpot != null && PathEndsNear(player.transform.position, gardenSpot.transform.position, 0.8f);
            Check(!reachBefore && reachAfter, $"Unlocked yard became walkable after runtime NavMesh rebake (before {reachBefore}, after {reachAfter})");
            Check(gardenSpot != null && gardenSpot.IsAvailable && PlantManager.Instance.Plant(gardenSpot.spotId, daisy), "New garden spot is usable");
            var cam = FindAnyObjectByType<CameraFollow>();
            if (cam && gardenSpot) { cam.target = gardenSpot.transform; cam.Snap(); }
            yield return new WaitForSeconds(0.6f);
            Shot("05_expansion");
            yield return new WaitForEndOfFrame(); yield return null;
            if (cam) cam.target = player.transform;

            // ---------- Places bought in the shop (Arayuz.png windows)
            var shopPlace = db.GetExpansion("seed_shop");
            Check(shopPlace != null && ExpansionManager.Instance.TryUnlock(shopPlace), "Buy a place from the shop (Tohum Dükkanı)");
            yield return new WaitForSeconds(0.3f);
            var placeTap = GameObject.Find("Tap_seed_shop");
            Check(placeTap != null && placeTap.activeInHierarchy, "Bought place appears on the map");
            if (cam && placeTap) { cam.target = placeTap.transform; cam.Snap(); }
            yield return new WaitForSeconds(0.4f);
            Shot("06_place_on_map");
            yield return new WaitForEndOfFrame(); yield return null;
            if (cam) cam.target = player.transform;
            var uim = UI.UIManager.Instance;
            uim.OpenPlaces();
            yield return new WaitForSeconds(0.4f);
            Check(uim.shopWindow.activeSelf, "Shop opens on the Places tab");
            Image head = null;
            foreach (var img in uim.shopWindow.GetComponentsInChildren<Image>(true)) if (img.name == "Header") { head = img; break; }
            Check(head != null && head.sprite != null, "Shop window uses the painted Arayuz header");
            Shot("07_shop_places");
            yield return new WaitForEndOfFrame(); yield return null;
            uim.OpenShop(null);
            yield return new WaitForSeconds(0.3f);
            Shot("08_shop_all");
            yield return new WaitForEndOfFrame(); yield return null;
            uim.OpenInventory();
            yield return new WaitForSeconds(0.3f);
            Shot("09_inventory");
            yield return new WaitForEndOfFrame(); yield return null;
            OrderManager.Instance.Fill();
            uim.OpenOrders();
            yield return new WaitForSeconds(0.3f);
            Shot("10_orders");
            yield return new WaitForEndOfFrame(); yield return null;
            uim.CloseAll();
            Check(db.plants.Length == 48, $"All 48 plants of Plants.png are in the game ({db.plants.Length})");

            // ---------- Save / Load
            int lvl = LevelManager.Instance.Level, coins = EconomyManager.Instance.Coins, inv = InventoryManager.Instance.UsedCapacity;
            int placedCount = PlacementSystem.Records.Count;
            SaveManager.Instance.Save();
            string path = Path.Combine(Application.persistentDataPath, SaveManager.FileName);
            Check(File.Exists(path), "Save file written");
            EconomyManager.Instance.SetState(0, 0);
            LevelManager.Instance.SetState(1, 0);
            InventoryManager.Instance.Import(null);
            ExpansionManager.Instance.Import(null);
            SaveManager.Instance.LoadOrNewGame();
            Check(LevelManager.Instance.Level == lvl && EconomyManager.Instance.Coins == coins && InventoryManager.Instance.UsedCapacity == inv,
                  $"Load restores level/coins/inventory (L{LevelManager.Instance.Level} {EconomyManager.Instance.Coins}c {InventoryManager.Instance.UsedCapacity} items)");
            Check(ExpansionManager.Instance.IsUnlocked("open_garden"), "Load restores unlocked area");
            Check(placedCount > 0 && PlacementSystem.Records.Count == placedCount, $"Load restores placed greenhouse furniture ({PlacementSystem.Records.Count}/{placedCount})");
            Check(!PlantManager.Instance.Get(gardenSpot.spotId).IsEmpty, "Load restores planted plant");

            _done = true;
            Debug.Log($"[AutoTest] DONE: {_pass} passed, {_fail} failed. Screenshots in {_shots}");
            yield return new WaitForSeconds(1f);
            Application.Quit(_fail == 0 ? 0 : 2);
        }

        static bool PathComplete(Vector3 a, Vector3 b)
        {
            var path = new NavMeshPath();
            return NavMesh.SamplePosition(a, out var ha, 1.5f, NavMesh.AllAreas) &&
                   NavMesh.SamplePosition(b, out var hb, 1.5f, NavMesh.AllAreas) &&
                   NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) &&
                   path.status == NavMeshPathStatus.PathComplete;
        }

        static bool PathEndsNear(Vector3 from, Vector3 target, float tolerance)
        {
            if (!NavMesh.SamplePosition(from, out var ha, 1.5f, NavMesh.AllAreas)) return false;
            if (!NavMesh.SamplePosition(target, out var hb, tolerance, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            return NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        void Shot(string name)
        {
            string file = Path.Combine(_shots, $"autotest_{name}.png");
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log($"[AutoTest] Screenshot {file}");
        }
    }
}
