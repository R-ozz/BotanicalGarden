using System;
using System.Collections.Generic;
using BotanicalGarden.Core;
using BotanicalGarden.Data;
using UnityEngine;

namespace BotanicalGarden.Systems
{
    [Serializable]
    public class Order
    {
        public string id;
        public string itemId;
        public int amount;
        public int rewardCoins;
        public int rewardXp;
    }

    /// <summary>Order board: e.g. "2 Daisy teslim et". Delivering removes products and pays coins + XP.</summary>
    [DefaultExecutionOrder(-200)]
    public class OrderManager : MonoBehaviour
    {
        public static OrderManager Instance { get; private set; }

        public List<Order> Active { get; private set; } = new List<Order>();
        public int CompletedCount { get; private set; }
        public List<string> CompletedIds { get; private set; } = new List<string>();

        float _refreshTimer;
        int _serial;

        EconomyConfig Cfg => GameDatabase.Instance.economy;

        void Awake() { Instance = this; }

        void Update()
        {
            float dt = GameClock.Instance != null ? GameClock.Instance.DeltaTime : Time.deltaTime;
            if (Active.Count >= Cfg.activeOrderSlots) { _refreshTimer = 0; return; }
            _refreshTimer += dt;
            if (_refreshTimer >= Cfg.orderRefreshSeconds)
            {
                _refreshTimer = 0f;
                Fill();
            }
        }

        public void Fill()
        {
            int guard = 0;
            while (Active.Count < Cfg.activeOrderSlots && guard++ < 10)
            {
                var o = Generate();
                if (o == null) break;
                Active.Add(o);
            }
            GameEvents.RaiseOrders();
        }

        Order Generate()
        {
            var candidates = new List<OrderTemplate>();
            foreach (var t in GameDatabase.Instance.orderTemplates)
                if (t.plant != null && t.fromLevel <= LevelManager.Instance.Level && t.plant.unlockLevel <= LevelManager.Instance.Level)
                    candidates.Add(t);
            if (candidates.Count == 0) return null;
            // no two open orders for the same flower while other flowers are available
            var fresh = candidates.FindAll(t => !Active.Exists(o => o.itemId == t.plant.productItem.id));
            if (fresh.Count > 0) candidates = fresh;
            var pick = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            int amount = UnityEngine.Random.Range(pick.minAmount, pick.maxAmount + 1);
            var product = pick.plant.productItem;
            return new Order
            {
                id = $"ORD{++_serial:000}_{DateTime.UtcNow.Ticks % 100000}",
                itemId = product.id,
                amount = amount,
                rewardCoins = Mathf.RoundToInt(product.sellPrice * amount * Cfg.orderRewardMultiplier),
                rewardXp = Mathf.RoundToInt(Cfg.orderXpPerItem * amount + pick.plant.xpOnHarvest)
            };
        }

        public bool CanDeliver(Order o)
        {
            var item = GameDatabase.Instance.GetItem(o.itemId);
            return item != null && InventoryManager.Instance.Has(item, o.amount);
        }

        public bool Deliver(Order o)
        {
            if (o == null || !Active.Contains(o)) return false;
            var item = GameDatabase.Instance.GetItem(o.itemId);
            if (!CanDeliver(o))
            {
                GameEvents.ShowToast($"Yeterli {item?.displayName} yok ({InventoryManager.Instance.Count(item)}/{o.amount}).");
                return false;
            }
            InventoryManager.Instance.Remove(item, o.amount);
            EconomyManager.Instance.AddCoins(o.rewardCoins);
            LevelManager.Instance.AddXp(o.rewardXp);
            Active.Remove(o);
            CompletedCount++;
            CompletedIds.Add(o.id);
            if (CompletedIds.Count > 50) CompletedIds.RemoveAt(0);
            GameEvents.ShowToast($"Sipariş tamamlandı! +{o.rewardCoins} coin, +{o.rewardXp} XP");
            GameEvents.RaiseOrders();
            return true;
        }

        public void Discard(Order o)
        {
            if (Active.Remove(o)) GameEvents.RaiseOrders();
        }

        public void SetState(List<Order> active, int completed, List<string> completedIds, int serial)
        {
            Active = active ?? new List<Order>();
            CompletedCount = completed;
            CompletedIds = completedIds ?? new List<string>();
            _serial = serial;
            if (Active.Count == 0) Fill(); else GameEvents.RaiseOrders();
        }

        public int Serial => _serial;
    }
}
