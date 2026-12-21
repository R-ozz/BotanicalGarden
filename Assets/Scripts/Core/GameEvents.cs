using System;
using BotanicalGarden.Data;

namespace BotanicalGarden.Core
{
    /// <summary>Lightweight static event hub so systems stay decoupled (no god-object GameManager).</summary>
    public static class GameEvents
    {
        public static event Action<int> CoinsChanged;
        public static event Action<int> GemsChanged;
        public static event Action<int, int, int> XpChanged;      // level, xpIntoLevel, xpNeeded
        public static event Action<int> LevelUp;
        public static event Action InventoryChanged;
        public static event Action OrdersChanged;
        public static event Action<string> ExpansionUnlocked;
        public static event Action<string> PlantChanged;            // spotId
        public static event Action<string> Toast;
        public static event Action<ItemData, int> ItemSold;         // item, coins
        public static event Action PlacementChanged;                // seraya obje kondu / taşındı / kaldırıldı

        public static void RaiseCoins(int v) => CoinsChanged?.Invoke(v);
        public static void RaiseGems(int v) => GemsChanged?.Invoke(v);
        public static void RaiseXp(int lvl, int cur, int need) => XpChanged?.Invoke(lvl, cur, need);
        public static void RaiseLevelUp(int lvl) => LevelUp?.Invoke(lvl);
        public static void RaiseInventory() => InventoryChanged?.Invoke();
        public static void RaiseOrders() => OrdersChanged?.Invoke();
        public static void RaiseExpansion(string id) => ExpansionUnlocked?.Invoke(id);
        public static void RaisePlant(string spotId) => PlantChanged?.Invoke(spotId);
        public static void ShowToast(string msg) => Toast?.Invoke(msg);
        public static void RaiseItemSold(ItemData item, int coins) => ItemSold?.Invoke(item, coins);
        public static void RaisePlacement() => PlacementChanged?.Invoke();
    }
}
