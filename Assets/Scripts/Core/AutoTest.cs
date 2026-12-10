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

            // ---------- Plants: plant, water, grow, harvest
            var db = GameDatabase.Instance;
            var daisy = db.GetPlant("daisy");
            var spots = FindObjectsByType<PlantController>(FindObjectsSortMode.None).OrderBy(s => s.spotId).ToArray();
            Check(spots.Length >= 10, $"Greenhouse has plant spots ({spots.Length})");
            int coins0 = EconomyManager.Instance.Coins;
            bool planted = PlantManager.Instance.Plant(spots[0].spotId, daisy);
            Check(planted, "Plant a Daisy seed");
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

            // Stock for customers
            InventoryManager.Instance.Add(daisy.productItem, 4);
            InventoryManager.Instance.Add(db.GetPlant("rose").productItem, 2);

            // ---------- Customers (NavMesh)
            var cm = CustomerManager.Instance;
            Check(cm != null, "CustomerManager present in Greenhouse");
            var customers = new List<CustomerAI>();
            for (int i = 0; i < 3; i++) { customers.Add(cm.Spawn()); yield return new WaitForSeconds(0.4f); }
            yield return null;
            Check(customers.All(c => c != null && c.GetComponent<NavMeshAgent>().isOnNavMesh), "3 customers spawned on the NavMesh");
            Time.timeScale = 3f;
            float wait = 0f;
            var maxOffMesh = 0f;
            var seenStates = new HashSet<CustomerState>();
            bool shot3 = false;
            while (wait < 90f && customers.Any(c => c != null && !c.IsWaitingAtCounter))
            {
                foreach (var c in customers.Where(c => c != null))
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
            var alive = customers.Where(c => c != null).ToList();
            Check(alive.Count > 0 && alive.All(c => c.IsWaitingAtCounter), $"Customers browsed and queued at the cashier ({alive.Count} waiting, {wait:0}s)");
            Check(seenStates.Contains(CustomerState.Browsing) && seenStates.Contains(CustomerState.SelectingPlant), "State machine went through Browsing and SelectingPlant");
            Check(maxOffMesh < 0.2f, $"Customers stayed on the NavMesh (max offset {maxOffMesh:0.00})");
            var positions = alive.Select(c => (Vector2)c.transform.position).ToList();
            bool overlap = false;
            for (int i = 0; i < positions.Count; i++) for (int j = i + 1; j < positions.Count; j++) if (Vector2.Distance(positions[i], positions[j]) < 0.3f) overlap = true;
            Check(!overlap, "Queued customers do not overlap (reserved queue slots)");
            Shot("04_queue");
            yield return new WaitForEndOfFrame(); yield return null;

            int coinsBeforeSales = EconomyManager.Instance.Coins;
            foreach (var _ in alive) { cm.ServeNext(); yield return new WaitForSeconds(0.2f); }
            yield return new WaitForSeconds(1.5f);
            Check(EconomyManager.Instance.Coins > coinsBeforeSales, $"Customer sales paid coins (+{EconomyManager.Instance.Coins - coinsBeforeSales})");
            Check(LevelManager.Instance.TotalXp > 0, $"XP earned ({LevelManager.Instance.TotalXp})");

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
