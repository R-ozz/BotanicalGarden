using System.Collections.Generic;
using BotanicalGarden.Core;
using BotanicalGarden.Data;
using UnityEngine;

namespace BotanicalGarden.Systems
{
    [DefaultExecutionOrder(-200)]
    public class ShopManager : MonoBehaviour
    {
        public static ShopManager Instance { get; private set; }
        void Awake() { Instance = this; }

        public IEnumerable<ItemData> Catalog(ItemCategory? filter = null)
        {
            foreach (var item in GameDatabase.Instance.items)
            {
                if (item == null || item.buyPrice <= 0) continue;
                if (filter.HasValue && item.category != filter.Value) continue;
                yield return item;
            }
        }

        public bool IsUnlocked(ItemData item) => LevelManager.Instance.Level >= item.unlockLevel;

        public bool Buy(ItemData item, int amount = 1)
        {
            if (item == null || amount <= 0) return false;
            if (!IsUnlocked(item)) { GameEvents.ShowToast($"Seviye {item.unlockLevel} gerekli."); return false; }
            if (item.isTool && InventoryManager.Instance.Has(item)) { GameEvents.ShowToast("Bu araç zaten sende."); return false; }
            if (!InventoryManager.Instance.CanAdd(item, amount)) { GameEvents.ShowToast("Depo dolu!"); return false; }
            if (!EconomyManager.Instance.TrySpend(item.buyPrice * amount)) return false;
            InventoryManager.Instance.Add(item, amount);
            GameEvents.ShowToast($"{item.displayName} satın alındı.");
            return true;
        }

        /// <summary>Sell directly from inventory (fallback outlet, 70% of customer price).</summary>
        public bool QuickSell(ItemData item)
        {
            if (item == null || item.sellPrice <= 0 || item.isTool) return false;
            if (!InventoryManager.Instance.Remove(item, 1)) return false;
            int price = Mathf.Max(1, Mathf.RoundToInt(item.sellPrice * 0.7f));
            EconomyManager.Instance.AddCoins(price);
            GameEvents.RaiseItemSold(item, price);
            return true;
        }

        /// <summary>Each owned decoration makes the shop cosier: +3% customer tip (max +15%).</summary>
        public float DecorationBonus()
        {
            int n = 0;
            // Artık envanterdeki değil, seraya YERLEŞTİRİLMİŞ dekorlar bahşişi artırır.
            n = World.PlacementSystem.PlacedDecorations();
            return Mathf.Min(0.15f, n * 0.03f);
        }

        /// <summary>Customer purchase: full price + tip, XP.</summary>
        public int SellToCustomer(ItemData item)
        {
            if (!InventoryManager.Instance.Remove(item, 1)) return 0;
            var cfg = GameDatabase.Instance.economy;
            float tip = Random.Range(0f, cfg.customerTipMax) + DecorationBonus() + ExpansionManager.Instance.Bonus(e => e.tipBonus);
            int price = item.sellPrice + Mathf.RoundToInt(item.sellPrice * tip);
            EconomyManager.Instance.AddCoins(price);
            LevelManager.Instance.AddXp(cfg.xpPerCustomerSale);
            GameEvents.RaiseItemSold(item, price);
            return price;
        }
    }
}
