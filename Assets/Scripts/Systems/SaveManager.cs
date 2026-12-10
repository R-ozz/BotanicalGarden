using System;
using System.IO;
using BotanicalGarden.Core;
using BotanicalGarden.Data;
using UnityEngine;

namespace BotanicalGarden.Systems
{
    /// <summary>JSON save in persistentDataPath with an atomic write (tmp file + replace) and a backup.</summary>
    [DefaultExecutionOrder(-200)]
    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }
        public float autosaveSeconds = 20f;
        public bool Loaded { get; private set; }

        public static string FileName = "botanical_save.json";
        string PathMain => System.IO.Path.Combine(Application.persistentDataPath, FileName);
        string PathBak => PathMain + ".bak";
        float _timer;

        void Awake() { Instance = this; }

        void Update()
        {
            if (!Loaded) return;
            _timer += Time.unscaledDeltaTime;
            if (_timer >= autosaveSeconds) { _timer = 0f; Save(); }
        }

        void OnApplicationPause(bool pause) { if (pause && Loaded) Save(); }
        void OnApplicationQuit() { if (Loaded) Save(); }

        public void LoadOrNewGame()
        {
            SaveData data = TryRead(PathMain) ?? TryRead(PathBak);
            if (data == null) NewGame(); else Apply(data);
            Loaded = true;
            Debug.Log($"[Botanical] Save path: {PathMain}");
        }

        SaveData TryRead(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                return d;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Botanical] Could not read save {path}: {e.Message}");
                return null;
            }
        }

        public void NewGame()
        {
            var db = GameDatabase.Instance;
            var cfg = db.economy;
            EconomyManager.Instance.SetState(cfg.startCoins, cfg.startGems);
            LevelManager.Instance.SetState(1, 0);
            InventoryManager.Instance.Import(null);
            // Starter kit: a few seeds + the scanner tool so the loop starts immediately.
            var daisy = db.GetPlant("daisy"); var rose = db.GetPlant("rose");
            if (daisy) InventoryManager.Instance.Add(daisy.seedItem, 4);
            if (rose) InventoryManager.Instance.Add(rose.seedItem, 2);
            var scanner = db.GetItem("tool_scanner"); if (scanner) InventoryManager.Instance.Add(scanner, 1);
            var can = db.GetItem("tool_watering_can"); if (can) InventoryManager.Instance.Add(can, 1);
            PlantManager.Instance.Import(null);
            ExpansionManager.Instance.Import(null);
            OrderManager.Instance.SetState(null, 0, null, 0);
            if (GameClock.Instance) GameClock.Instance.TotalActiveSeconds = 0f;
            GameEvents.ShowToast("Botanical Garden'a hoş geldin! Tohum ek, sula ve sat.");
        }

        void Apply(SaveData d)
        {
            EconomyManager.Instance.SetState(d.coins, d.gems);
            LevelManager.Instance.SetState(d.level, d.totalXp);
            InventoryManager.Instance.Import(d.inventory);
            PlantManager.Instance.Import(d.plants);
            ExpansionManager.Instance.Import(d.unlockedAreas);
            OrderManager.Instance.SetState(d.activeOrders, d.completedOrders, d.completedOrderIds, d.orderSerial);
            if (GameClock.Instance) GameClock.Instance.TotalActiveSeconds = d.activeSeconds;
            AudioListener.volume = d.musicVolume;
            foreach (var p in d.plants) GameEvents.RaisePlant(p.spotId);
            foreach (var id in d.unlockedAreas) GameEvents.RaiseExpansion(id);
        }

        public SaveData Capture()
        {
            var d = new SaveData
            {
                level = LevelManager.Instance.Level,
                totalXp = LevelManager.Instance.TotalXp,
                coins = EconomyManager.Instance.Coins,
                gems = EconomyManager.Instance.Gems,
                activeSeconds = GameClock.Instance ? GameClock.Instance.TotalActiveSeconds : 0f,
                plants = PlantManager.Instance.Export(),
                unlockedAreas = ExpansionManager.Instance.Export(),
                activeOrders = OrderManager.Instance.Active,
                completedOrders = OrderManager.Instance.CompletedCount,
                completedOrderIds = OrderManager.Instance.CompletedIds,
                orderSerial = OrderManager.Instance.Serial,
                musicVolume = AudioListener.volume
            };
            foreach (var kv in InventoryManager.Instance.Export())
                d.inventory.Add(new SaveData.ItemCount { id = kv.Key, count = kv.Value });
            return d;
        }

        public void Save()
        {
            try
            {
                string json = JsonUtility.ToJson(Capture(), true);
                string tmp = PathMain + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(PathMain)) File.Copy(PathMain, PathBak, true);
                if (File.Exists(PathMain)) File.Delete(PathMain);
                File.Move(tmp, PathMain);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Botanical] Save failed: {e.Message}");
            }
        }

        public void DeleteSaveAndRestart()
        {
            try
            {
                if (File.Exists(PathMain)) File.Delete(PathMain);
                if (File.Exists(PathBak)) File.Delete(PathBak);
            }
            catch (Exception e) { Debug.LogWarning(e.Message); }
            NewGame();
            Save();
            GameManager.Instance.TravelTo(GameManager.GardenScene, "start");
        }
    }
}
