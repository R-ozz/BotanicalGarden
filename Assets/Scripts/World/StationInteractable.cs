using BotanicalGarden.Core;
using BotanicalGarden.Data;
using BotanicalGarden.Systems;
using BotanicalGarden.UI;
using UnityEngine;

namespace BotanicalGarden.World
{
    public enum StationType { OrderBoard, Shop, RepotStation, Compost, Cashier }

    /// <summary>Order board, seed shop counter, repot station, compost bin, cashier.</summary>
    public class StationInteractable : Interactable
    {
        public StationType type;
        public string title = "İstasyon";
        [Tooltip("Station only works from this level.")]
        public int requiredLevel = 1;
        [Tooltip("If set, the station only works after this expansion is unlocked.")]
        public string requiredExpansionId;

        public override string DisplayName => title;

        public override void Interact(Player.PlayerInteraction player)
        {
            if (LevelManager.Instance.Level < requiredLevel)
            {
                GameEvents.ShowToast($"{title}: seviye {requiredLevel} gerekli.");
                return;
            }
            if (!string.IsNullOrEmpty(requiredExpansionId) && !ExpansionManager.Instance.IsUnlocked(requiredExpansionId))
            {
                GameEvents.ShowToast($"{title} kilitli. Önce alanı aç.");
                return;
            }
            var ui = UIManager.Instance;
            switch (type)
            {
                case StationType.OrderBoard: ui.OpenOrders(); break;
                case StationType.Shop: ui.OpenShop(null); break;
                case StationType.RepotStation: ui.OpenShop(ItemCategory.Supply); GameEvents.ShowToast("Toprak ve saksı al, sonra bitkiye dokunup 'Saksı Değiştir' seç."); break;
                case StationType.Compost: Compost(); break;
                case StationType.Cashier: AI.CustomerManager.Instance?.ServeNext(); break;
            }
        }

        void Compost()
        {
            var db = GameDatabase.Instance;
            var cfg = db.economy;
            var fertilizer = db.GetItem("fertilizer");
            // Use the cheapest product the player has.
            ItemData cheapest = null;
            foreach (var kv in InventoryManager.Instance.All())
                if (kv.Key.category == ItemCategory.Product && kv.Value >= cfg.compostInputProducts &&
                    (cheapest == null || kv.Key.sellPrice < cheapest.sellPrice)) cheapest = kv.Key;
            if (cheapest == null)
            {
                GameEvents.ShowToast($"Kompost için aynı üründen {cfg.compostInputProducts} adet gerekli.");
                return;
            }
            if (!InventoryManager.Instance.CanAdd(fertilizer, 1)) { GameEvents.ShowToast("Depo dolu!"); return; }
            InventoryManager.Instance.Remove(cheapest, cfg.compostInputProducts);
            InventoryManager.Instance.Add(fertilizer, 1);
            LevelManager.Instance.AddXp(cfg.compostXp);
            GameEvents.ShowToast($"{cfg.compostInputProducts} {cheapest.displayName} → 1 Gübre");
        }
    }
}
