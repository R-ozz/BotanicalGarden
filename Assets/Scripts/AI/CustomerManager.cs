using System.Collections.Generic;
using BotanicalGarden.Core;
using BotanicalGarden.Data;
using BotanicalGarden.Player;
using BotanicalGarden.Systems;
using UnityEngine;

namespace BotanicalGarden.AI
{
    /// <summary>Spawns customers in the greenhouse, reserves stock so two customers never want the last flower.</summary>
    public class CustomerManager : MonoBehaviour
    {
        int _spriteCursor = -1;
        public static CustomerManager Instance { get; private set; }

        public CustomerAI customerPrefab;
        public Transform spawnPoint;
        public Sprite coinIcon;
        public Sprite sadIcon;
        public float firstCustomerDelay = 6f;
        public float customerScale = 1f;

        readonly List<CustomerAI> _active = new List<CustomerAI>();
        readonly Dictionary<string, int> _reserved = new Dictionary<string, int>();
        float _timer;
        int _serial;

        void Awake() { Instance = this; }
        void Start() { _timer = firstCustomerDelay; }

        void Update()
        {
            float dt = GameClock.Instance ? GameClock.Instance.DeltaTime : Time.deltaTime;
            _timer -= dt;
            if (_timer > 0f) return;
            var cfg = GameDatabase.Instance.economy;
            _timer = Random.Range(cfg.customerSpawnInterval.x, cfg.customerSpawnInterval.y);
            if (_active.Count >= cfg.maxCustomers) return;
            Spawn();
        }

        public CustomerAI Spawn()
        {
            if (customerPrefab == null || spawnPoint == null) return null;
            var c = Instantiate(customerPrefab, spawnPoint.position, Quaternion.identity);
            c.name = $"Customer_{++_serial}";
            c.transform.localScale = Vector3.one * customerScale;
            var sets = GameDatabase.Instance.customerSprites;
            if (sets != null && sets.Length > 0)
                c.GetComponent<CharacterAnimator>()?.SetSprites(sets[(_spriteCursor < 0 ? (_spriteCursor = Random.Range(0, sets.Length)) : ++_spriteCursor) % sets.Length]);   // cycle: no look-alike neighbours
            _active.Add(c);
            return c;
        }

        public void Unregister(CustomerAI c) => _active.Remove(c);

        int Reserved(ItemData i) => _reserved.TryGetValue(i.id, out var r) ? r : 0;

        public ItemData ReserveRandomProduct()
        {
            var options = new List<ItemData>();
            foreach (var p in InventoryManager.Instance.ProductsInStock())
                if (InventoryManager.Instance.Count(p) - Reserved(p) > 0) options.Add(p);
            if (options.Count == 0) return null;
            var pick = options[Random.Range(0, options.Count)];
            _reserved[pick.id] = Reserved(pick) + 1;
            return pick;
        }

        public void ReleaseWanted(ItemData item)
        {
            if (item == null) return;
            int r = Reserved(item) - 1;
            if (r <= 0) _reserved.Remove(item.id); else _reserved[item.id] = r;
        }

        public int CompleteSale(ItemData item)
        {
            if (item == null) return 0;
            ReleaseWanted(item);
            return ShopManager.Instance.SellToCustomer(item);
        }

        /// <summary>Cashier interaction: serve the customer at the front of the queue.</summary>
        public void ServeNext()
        {
            CustomerAI best = null;
            foreach (var c in _active)
                if (c && c.IsWaitingAtCounter && (best == null || c.QueueOrder < best.QueueOrder)) best = c;
            if (best == null) { GameEvents.ShowToast("Kasada bekleyen müşteri yok."); return; }
            best.Serve();
        }

        public int WaitingCount
        {
            get { int n = 0; foreach (var c in _active) if (c && c.State == CustomerState.WaitingForPlayer) n++; return n; }
        }
    }
}
