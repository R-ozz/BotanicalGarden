using System.Collections.Generic;
using BotanicalGarden.Core;
using BotanicalGarden.Data;
using UnityEngine;

namespace BotanicalGarden.Systems
{
    [DefaultExecutionOrder(-200)]
    public class InventoryManager : MonoBehaviour
    {
        public static InventoryManager Instance { get; private set; }

        readonly Dictionary<string, int> _counts = new Dictionary<string, int>();

        /// <summary>Temel kapasite + yerleştirilmiş depo raflarının bonusu.</summary>
        public int Capacity => GameDatabase.Instance.economy.inventoryCapacity + World.PlacementSystem.StorageBonus();

        /// <summary>Aletler ve yerleştirilebilir mobilyalar depoda yer kaplamaz (mobilya serada durur).</summary>
        static bool UsesSpace(ItemData item) => item != null && !item.isTool && !(item is PlaceableData);

        void Awake() { Instance = this; }

        /// <summary>Tools don't use storage capacity.</summary>
        public int UsedCapacity
        {
            get
            {
                int used = 0;
                foreach (var kv in _counts)
                {
                    var item = GameDatabase.Instance.GetItem(kv.Key);
                    if (UsesSpace(item)) used += kv.Value;
                }
                return used;
            }
        }

        public int FreeSpace => Mathf.Max(0, Capacity - UsedCapacity);

        public int Count(ItemData item) => item != null && _counts.TryGetValue(item.id, out var c) ? c : 0;
        public bool Has(ItemData item, int amount = 1) => Count(item) >= amount;

        public bool CanAdd(ItemData item, int amount) => item != null && (!UsesSpace(item) || FreeSpace >= amount);

        public bool Add(ItemData item, int amount)
        {
            if (item == null || amount <= 0) return false;
            if (!CanAdd(item, amount))
            {
                GameEvents.ShowToast("Depo dolu! Envanterde yer aç.");
                return false;
            }
            _counts[item.id] = Count(item) + amount;
            GameEvents.RaiseInventory();
            return true;
        }

        public bool Remove(ItemData item, int amount)
        {
            if (item == null || amount <= 0 || Count(item) < amount) return false;
            int left = Count(item) - amount;
            if (left == 0) _counts.Remove(item.id); else _counts[item.id] = left;
            GameEvents.RaiseInventory();
            return true;
        }

        public IEnumerable<KeyValuePair<ItemData, int>> All()
        {
            foreach (var kv in _counts)
            {
                var item = GameDatabase.Instance.GetItem(kv.Key);
                if (item != null) yield return new KeyValuePair<ItemData, int>(item, kv.Value);
            }
        }

        /// <summary>Products currently in stock (what customers can buy).</summary>
        public List<ItemData> ProductsInStock()
        {
            var list = new List<ItemData>();
            foreach (var kv in All())
                if (kv.Key.category == ItemCategory.Product && kv.Value > 0) list.Add(kv.Key);
            return list;
        }

        public Dictionary<string, int> Export() => new Dictionary<string, int>(_counts);

        public void Import(List<SaveData.ItemCount> items)
        {
            _counts.Clear();
            if (items != null)
                foreach (var ic in items)
                    if (ic.count > 0 && GameDatabase.Instance.GetItem(ic.id) != null)
                        _counts[ic.id] = (_counts.TryGetValue(ic.id, out var have) ? have : 0) + ic.count;   // aynı id iki kez gelirse topla (kayıt taşıma)
            GameEvents.RaiseInventory();
        }
    }
}
