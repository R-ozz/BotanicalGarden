using System.Collections.Generic;
using BotanicalGarden.Core;
using BotanicalGarden.Data;
using BotanicalGarden.Player;
using BotanicalGarden.Systems;
using BotanicalGarden.World;
using UnityEngine;
using UnityEngine.Pool;

namespace BotanicalGarden.AI
{
    /// <summary>
    /// Spawns customers (greenhouse and garden), reserves stock so two customers never want the last flower,
    /// picks dialogue lines and does the actual sale for both interaction types (cashier / near the player).
    ///
    /// Object Pooling (hocanın OOP Project / BulletPoolManager'ı ile aynı yapı): müşteriler ve coin efektleri
    /// sürekli oluşturulup yok ediliyordu. Artık UnityEngine.Pool.ObjectPool ile tekrar kullanılıyorlar:
    /// Instantiate sadece havuz boşken, Destroy sadece havuz doluyken çalışır.
    /// </summary>
    public class CustomerManager : MonoBehaviour
    {
        int _spriteCursor = -1;
        public static CustomerManager Instance { get; private set; }

        public CustomerAI customerPrefab;
        public Transform spawnPoint;
        public Sprite coinIcon;
        public Sprite sadIcon;
        public Sprite talkIcon;
        public CoinPopup coinPopupPrefab;
        public float firstCustomerDelay = 6f;
        public float customerScale = 1f;
        [Tooltip("Bahçede karakterler küçük çizildiği için hız da küçük.")]
        public float customerSpeed = 2f;
        [Tooltip("0 = EconomyConfig.maxCustomers.")]
        public int maxCustomersOverride;

        [Header("Object Pool")]
        [SerializeField] int defaultCapacity = 4;
        [SerializeField] int maxPoolSize = 8;

        readonly List<CustomerAI> _active = new List<CustomerAI>();
        readonly Dictionary<string, int> _reserved = new Dictionary<string, int>();
        readonly List<ItemData> _options = new List<ItemData>();
        readonly List<CustomerDialogueData> _dialogueScratch = new List<CustomerDialogueData>();
        IObjectPool<CustomerAI> _customerPool;
        IObjectPool<CoinPopup> _popupPool;
        CustomerAI _approacher;
        float _timer;
        int _serial;

        void Awake()
        {
            Instance = this;
            _customerPool = new ObjectPool<CustomerAI>(
                createFunc: CreateCustomer,
                actionOnGet: OnTakeCustomer,
                actionOnRelease: c => c.gameObject.SetActive(false),
                actionOnDestroy: c => Destroy(c.gameObject),
                collectionCheck: true,
                defaultCapacity: defaultCapacity,
                maxSize: maxPoolSize);
            _popupPool = new ObjectPool<CoinPopup>(
                createFunc: () => { var p = Instantiate(coinPopupPrefab, transform); p.SetPool(_popupPool); return p; },
                actionOnGet: p => p.gameObject.SetActive(true),
                actionOnRelease: p => p.gameObject.SetActive(false),
                actionOnDestroy: p => Destroy(p.gameObject),
                collectionCheck: true, defaultCapacity: 4, maxSize: 12);
        }

        void Start() { _timer = firstCustomerDelay; }

        void Update()
        {
            float dt = GameClock.Instance ? GameClock.Instance.DeltaTime : Time.deltaTime;
            _timer -= dt;
            if (_timer > 0f) return;
            var cfg = GameDatabase.Instance.economy;
            _timer = Random.Range(cfg.customerSpawnInterval.x, cfg.customerSpawnInterval.y);
            if (_active.Count >= (maxCustomersOverride > 0 ? maxCustomersOverride : cfg.maxCustomers)) return;
            Spawn();
        }

        // ---------------------------------------------------------------- pool callbacks

        CustomerAI CreateCustomer()
        {
            // Kapının önünde oluştur: NavMeshAgent etkinleşince NavMesh'e oturabilsin.
            var c = Instantiate(customerPrefab, spawnPoint.position, Quaternion.identity, transform);
            c.SetPool(_customerPool);
            return c;
        }

        void OnTakeCustomer(CustomerAI c)
        {
            c.transform.SetPositionAndRotation(spawnPoint.position, Quaternion.identity);
            c.transform.localScale = Vector3.one * customerScale;
            c.gameObject.SetActive(true);
        }

        public CustomerAI Spawn()
        {
            if (customerPrefab == null || spawnPoint == null) return null;
            var c = _customerPool.Get();
            c.name = $"Customer_{++_serial}";
            c.GetComponent<UnityEngine.AI.NavMeshAgent>().speed = customerSpeed;
            var sets = GameDatabase.Instance.customerSprites;
            if (sets != null && sets.Length > 0)
                c.GetComponent<CharacterAnimator>()?.SetSprites(sets[(_spriteCursor < 0 ? (_spriteCursor = Random.Range(0, sets.Length)) : ++_spriteCursor) % sets.Length]);   // cycle: no look-alike neighbours
            _active.Add(c);
            c.OnSpawned(spawnPoint.position);
            return c;
        }

        public void Unregister(CustomerAI c) => _active.Remove(c);
        public int ActiveCount => _active.Count;
        public IReadOnlyList<CustomerAI> Active => _active;

        // ---------------------------------------------------------------- stock reservations

        int Reserved(ItemData i) => i != null && _reserved.TryGetValue(i.id, out var r) ? r : 0;

        /// <summary>Stokta olup başka müşterinin ayırmadığı adet. ownReservation: konuşan müşterinin kendi ayırdığı ürün.</summary>
        public int Available(ItemData item, ItemData ownReservation = null)
        {
            if (item == null) return 0;
            int own = ownReservation != null && ownReservation.id == item.id ? 1 : 0;
            return InventoryManager.Instance.Count(item) - Reserved(item) + own;
        }

        public ItemData ReserveRandomProduct()
        {
            _options.Clear();
            foreach (var p in InventoryManager.Instance.ProductsInStock())
                if (InventoryManager.Instance.Count(p) - Reserved(p) > 0) _options.Add(p);
            if (_options.Count == 0) return null;
            var pick = _options[Random.Range(0, _options.Count)];
            _reserved[pick.id] = Reserved(pick) + 1;
            return pick;
        }

        /// <summary>İstenen ürün yoksa stoktaki başka bir ürünü önerir (önce aynı fiyata en yakın).</summary>
        public ItemData FindAlternative(ItemData missing, ItemData ownReservation)
        {
            ItemData best = null;
            int target = missing ? missing.sellPrice : 0;
            foreach (var p in InventoryManager.Instance.ProductsInStock())
            {
                if (missing != null && p.id == missing.id) continue;
                if (Available(p, ownReservation) <= 0) continue;
                if (best == null || Mathf.Abs(p.sellPrice - target) < Mathf.Abs(best.sellPrice - target)) best = p;
            }
            return best;
        }

        public void ReleaseWanted(ItemData item)
        {
            if (item == null) return;
            int r = Reserved(item) - 1;
            if (r <= 0) _reserved.Remove(item.id); else _reserved[item.id] = r;
        }

        // ---------------------------------------------------------------- sales (shared by cashier + near player)

        /// <summary>Kasadaki eski doğrudan satış: müşterinin ayırdığı ürünü satar.</summary>
        public int CompleteSale(ItemData item, Vector3 at)
        {
            if (item == null) return 0;
            ReleaseWanted(item);
            return SellDirect(item, at);
        }

        /// <summary>Tek satış noktası: ShopManager coin + bahşiş + XP verir; coin efekti havuzdan gelir.</summary>
        public int SellDirect(ItemData item, Vector3 at)
        {
            int paid = ShopManager.Instance.SellToCustomer(item);
            if (paid > 0)
            {
                ShowCoinPopup(at, paid);
                GameEvents.RaiseOrders();   // sipariş penceresindeki "elimde var" sayıları güncellensin
            }
            return paid;
        }

        public void ShowCoinPopup(Vector3 at, int amount)
        {
            if (coinPopupPrefab == null) return;
            var p = _popupPool.Get();
            p.Show(at + Vector3.up * 1.6f * customerScale, amount, coinIcon, customerScale);
        }

        /// <summary>Cashier interaction: talk to the customer at the front of the queue.</summary>
        public void ServeNext()
        {
            var best = FrontOfQueue();
            if (best == null) { GameEvents.ShowToast("Kasada bekleyen müşteri yok."); return; }
            best.StartTalk();
        }

        public CustomerAI FrontOfQueue()
        {
            CustomerAI best = null;
            foreach (var c in _active)
                if (c && c.IsWaitingAtCounter && (best == null || c.QueueOrder < best.QueueOrder)) best = c;
            return best;
        }

        public int WaitingCount
        {
            get { int n = 0; foreach (var c in _active) if (c && c.State == CustomerState.WaitingForPlayer && c.AtCashier) n++; return n; }
        }

        // ---------------------------------------------------------------- approaching the player (one at a time)

        public bool CanApproachPlayer(CustomerAI c) =>
            PlayerInteraction.Instance != null && (_approacher == null || _approacher == c || !_approacher.isActiveAndEnabled);

        public void SetApproacher(CustomerAI c) => _approacher = c;
        public void ClearApproacher(CustomerAI c) { if (_approacher == c) _approacher = null; }

        // ---------------------------------------------------------------- dialogue data

        /// <summary>Bağlama uygun rastgele bir soru (ScriptableObject) seçer.</summary>
        public CustomerDialogueData PickDialogue(DialogueContext context)
        {
            _dialogueScratch.Clear();
            var all = GameDatabase.Instance.dialogues;
            if (all == null) return null;
            foreach (var d in all)
                if (d != null && (d.context == context || d.context == DialogueContext.Any)) _dialogueScratch.Add(d);
            return _dialogueScratch.Count == 0 ? null : _dialogueScratch[Random.Range(0, _dialogueScratch.Count)];
        }
    }
}
