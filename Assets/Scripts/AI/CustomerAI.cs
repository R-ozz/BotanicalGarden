using BotanicalGarden.Core;
using BotanicalGarden.Data;
using BotanicalGarden.Systems;
using BotanicalGarden.UI;
using BotanicalGarden.World;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Pool;

namespace BotanicalGarden.AI
{
    /// <summary>
    /// Customer driven by a real NavMeshAgent (no waypoint fallback):
    /// Entering -> Browsing (reserved display point) -> SelectingPlant -> WaitingForPlayer (cashier queue slot)
    /// -> Talking (dialogue at the cashier) -> Purchasing -> Leaving.
    /// Yeni: SelectingPlant'tan sonra bazen ApproachingPlayer -> WaitingForPlayer (oyuncunun yanında) -> Talking.
    /// Konuşma bitince müşteri kaldığı AI davranışına (gezinme / kasa / çıkış) döner.
    /// Müşteriler Object Pool'dan gelir (hocanın PooledBullet'ı gibi): Destroy yerine havuza geri dönerler.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class CustomerAI : Interactable
    {
        public SpriteRenderer bubble;
        public SpriteRenderer bubbleIcon;
        public float inspectSeconds = 2.5f;

        enum Bubble { None, Wanted, Talk, Result }

        NavMeshAgent _agent;
        CustomerStateMachine _fsm;
        TargetPoint _target;
        ItemData _wanted;
        float _patience;
        int _browseCount;
        bool _served;
        bool _atCashier;        // true: kasa kuyruğunda bekliyor, false: oyuncunun yanında
        bool _askedPlayer;      // bu ziyarette oyuncuya zaten geldi mi
        bool _saleDone;
        float _repathTimer, _indicatorTimer;
        Bubble _bubble;
        Transform _tr;          // önbelleğe alınmış transform (hocanın ProfillerBencMarkTest'i: _cachedTransform)
        IObjectPool<CustomerAI> _pool;
        bool _released;

        public CustomerState State => _fsm.Current;
        public ItemData Wanted => _wanted;
        public bool AtCashier => _atCashier;
        public override string DisplayName => "Müşteri";
        /// <summary>Konuşma mesafesi; bahçede karakterler küçük olduğu için ölçekle çarpılır.</summary>
        float TalkDistance => 1.9f * _tr.localScale.x;

        void Awake()
        {
            _tr = transform;
            _agent = GetComponent<NavMeshAgent>();
            _agent.updateRotation = false;
            _agent.updateUpAxis = false;
            _fsm = new CustomerStateMachine(name);
            priority = 20;
        }

        // ---------------------------------------------------------------- havuz (Object Pooling)

        public void SetPool(IObjectPool<CustomerAI> pool) => _pool = pool;

        /// <summary>Havuzdan alınınca CustomerManager çağırır: bütün alanları sıfırla ve yeni ziyarete başla.</summary>
        public void OnSpawned(Vector3 position)
        {
            _released = false; _served = false; _saleDone = false; _askedPlayer = false; _atCashier = false;
            _wanted = null; _target = null; _browseCount = 0; _patience = 0f;
            _fsm.Reset(name);
            if (!_agent.enabled) _agent.enabled = true;
            if (!_agent.Warp(position) || !_agent.isOnNavMesh)
            {
                Debug.LogError($"[NavMesh] Customer {name} spawned off the NavMesh. Check the bake. (No waypoint fallback.)");
                ReturnToPool();
                return;
            }
            _agent.isStopped = false;
            SetBubble(Bubble.None, null);
            var service = NavMeshManager.Instance.First(TargetPointType.Service);
            if (service) standPoint = service.transform;
            // walk straight from the door to a display spot: nobody waits (and clumps) just inside the door
            StartBrowsing();
        }

        /// <summary>Ziyaret bitti: rezervasyonları bırak ve havuza dön (Destroy yok).</summary>
        void ReturnToPool()
        {
            if (_released) return;
            _released = true;
            Cleanup();
            if (CustomerManager.Instance) CustomerManager.Instance.Unregister(this);
            if (_pool != null) _pool.Release(this);
            else Destroy(gameObject);
        }

        void Cleanup()
        {
            if (_wanted != null && CustomerManager.Instance) CustomerManager.Instance.ReleaseWanted(_wanted);
            _wanted = null;
            if (NavMeshManager.Instance) Release();
            if (CustomerManager.Instance) CustomerManager.Instance.ClearApproacher(this);
            if (DialogueUI.Instance && DialogueUI.Instance.Customer == this) DialogueUI.Instance.Close();
        }

        // ---------------------------------------------------------------- update

        void Update()
        {
            float dt = GameClock.Instance ? GameClock.Instance.DeltaTime : Time.deltaTime;
            _fsm.Tick(dt);
            bool talking = _fsm.Current == CustomerState.Talking;
            // Konuşma sırasında NavMesh hareketi durur (isStopped), konuşma bitince kaldığı yerden devam eder.
            _agent.isStopped = dt <= 0f || talking;
            if (talking) _agent.velocity = Vector3.zero;
            _settled = ComputeSettled(dt);

            switch (_fsm.Current)
            {
                case CustomerState.Entering:
                    if (_settled || _fsm.TimeInState > 8f) StartBrowsing();
                    break;

                case CustomerState.Browsing:
                    // Ulaşılamayan bir noktada sonsuza kadar yürümesin: 12 sn sonra orada bakınmış say.
                    if ((_settled && _fsm.TimeInState > 0.2f) || _fsm.TimeInState > 12f)
                    {
                        _agent.velocity = Vector3.zero;
                        _fsm.Go(CustomerState.SelectingPlant);
                    }
                    break;

                case CustomerState.SelectingPlant:
                    if (_fsm.TimeInState >= inspectSeconds) Decide();
                    break;

                case CustomerState.ApproachingPlayer:
                    UpdateApproach(dt);
                    break;

                case CustomerState.WaitingForPlayer:
                    _patience -= dt;   // konuşurken (Talking) azalmaz
                    if (_atCashier)
                    {
                        if (_target != null && _target.order > 0) TryMoveUpQueue();
                        if (_patience <= 0f)
                        {
                            GameEvents.ShowToast("Bir müşteri beklemekten sıkılıp gitti.");
                            Leave();
                        }
                    }
                    else if (_patience <= 0f || PlayerDistance() > TalkDistance * 4f) GiveUpOnPlayer();
                    break;

                case CustomerState.Purchasing:
                    if (_fsm.TimeInState >= 0.8f)
                    {
                        if (_saleDone) Leave();   // satış diyalogda yapıldı, sadece "ödeme" anı
                        else CompletePurchase();  // doğrudan kasa (Serve) yolu
                    }
                    break;

                case CustomerState.Leaving:
                    if (_settled || _fsm.TimeInState > 20f) ReturnToPool();
                    break;
            }

            // Etkileşim göstergesi: her karede değil, saniyede 4 kez kontrol (gereksiz hesap yok).
            _indicatorTimer -= Time.deltaTime;
            if (_indicatorTimer <= 0f) { _indicatorTimer = 0.25f; UpdateTalkIndicator(); }
        }

        // ---------------------------------------------------------------- browsing / deciding

        void StartBrowsing()
        {
            Release();
            // önce oyuncunun yerleştirdiği mobilyaların önüne bak (bitkileri incelemek için)
            _target = NavMeshManager.Instance.ReserveRandom(TargetPointType.Browse, this, preferPlaced: true);
            if (_target == null) { Leave(); return; }   // every display spot is taken
            _browseCount++;
            _fsm.Go(CustomerState.Browsing);
            GoTo(_target.transform.position);
        }

        void Decide()
        {
            var cfg = GameDatabase.Instance.economy;
            bool hasCashier = NavMeshManager.Instance.Has(TargetPointType.Queue);
            float approach = hasCashier ? cfg.approachPlayerChanceGreenhouse : cfg.approachPlayerChanceGarden;
            if (!_askedPlayer && CustomerManager.Instance.CanApproachPlayer(this) && Random.value < approach)
            {
                StartApproach();
                return;
            }

            if (!hasCashier)
            {
                // Bahçede kasa yok: biraz daha gez, sonra çık.
                if (_browseCount < 3) StartBrowsing(); else Leave();
                return;
            }

            _wanted = CustomerManager.Instance.ReserveRandomProduct();
            if (_wanted == null)
            {
                if (_browseCount < 2) { StartBrowsing(); return; }
                SetBubble(Bubble.Result, CustomerManager.Instance.sadIcon);
                GameEvents.ShowToast("Müşteri aradığını bulamadı. Rafları doldurmak için hasat yap!");
                Leave();
                return;
            }
            GoToQueue();
        }

        void GoToQueue()
        {
            var slot = NavMeshManager.Instance.ReserveQueue(this);
            if (slot == null) { Leave(); return; }
            Release();
            _target = slot;
            _atCashier = true;
            _patience = GameDatabase.Instance.economy.customerPatience;
            SetBubble(Bubble.Wanted, _wanted ? _wanted.icon : null);
            _fsm.Go(CustomerState.WaitingForPlayer);
            GoTo(_target.transform.position);
        }

        void TryMoveUpQueue()
        {
            var better = NavMeshManager.Instance.ReserveQueue(this, _target.order);
            if (better == null) return;
            NavMeshManager.Instance.Release(_target, this);
            _target = better;
            GoTo(_target.transform.position);
        }

        // ---------------------------------------------------------------- approaching the player

        void StartApproach()
        {
            CustomerManager.Instance.SetApproacher(this);
            Release();
            _repathTimer = 0f;
            _fsm.Go(CustomerState.ApproachingPlayer);
        }

        void UpdateApproach(float dt)
        {
            var player = Player.PlayerInteraction.Instance;
            if (player == null || _fsm.TimeInState > 15f) { GiveUpOnPlayer(); return; }
            Vector3 p = player.transform.position;
            if (PlayerDistance() <= TalkDistance)
            {
                _agent.ResetPath();
                _agent.velocity = Vector3.zero;
                _atCashier = false;
                _patience = GameDatabase.Instance.economy.nearPlayerPatience;
                SetBubble(Bubble.Talk, CustomerManager.Instance.talkIcon);
                _fsm.Go(CustomerState.WaitingForPlayer);
                GameEvents.ShowToast("Bir müşteri seninle konuşmak istiyor! Ona dokun.");
                return;
            }
            // Hedefi her karede değil 0.4 sn'de bir güncelle (yol hesabı pahalı).
            _repathTimer -= dt;
            if (_repathTimer > 0f) return;
            _repathTimer = 0.4f;
            Vector3 dir = _tr.position - p;
            dir.z = 0f;
            Vector3 goal = p + (dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.right) * TalkDistance * 0.6f;
            GoTo(goal, quiet: true);
        }

        void GiveUpOnPlayer()
        {
            CustomerManager.Instance.ClearApproacher(this);
            _askedPlayer = true;
            SetBubble(Bubble.None, null);
            if (_browseCount < 3) StartBrowsing(); else Leave();
        }

        float PlayerDistance()
        {
            var player = Player.PlayerInteraction.Instance;
            return player ? Vector2.Distance(player.transform.position, _tr.position) : float.MaxValue;
        }

        /// <summary>Oyuncu yakındaysa gezinen müşterinin üstünde "konuşabilirsin" balonu çıkar.</summary>
        void UpdateTalkIndicator()
        {
            var s = _fsm.Current;
            bool canChat = (s == CustomerState.Browsing || s == CustomerState.SelectingPlant) && PlayerDistance() <= TalkDistance * 1.3f;
            if (canChat && _bubble == Bubble.None) SetBubble(Bubble.Talk, CustomerManager.Instance.talkIcon);
            else if (!canChat && _bubble == Bubble.Talk && s != CustomerState.WaitingForPlayer) SetBubble(Bubble.None, null);
        }

        // ---------------------------------------------------------------- conversation (shared by cashier + near player)

        public bool IsWaitingAtCounter => _fsm.Current == CustomerState.WaitingForPlayer && _atCashier && _settled;
        public bool IsWaitingForTalk => _fsm.Current == CustomerState.WaitingForPlayer && !_atCashier;
        public int QueueOrder => _target != null && _atCashier ? _target.order : 99;

        /// <summary>Konuşmayı başlat. Bağlam (kasa / oyuncunun yanı) müşterinin nerede beklediğinden gelir.</summary>
        public bool StartTalk()
        {
            if (_fsm.Current == CustomerState.Talking || _fsm.Current == CustomerState.Purchasing || _fsm.Current == CustomerState.Leaving) return false;
            if (_atCashier && _fsm.Current == CustomerState.WaitingForPlayer && !_settled) { GameEvents.ShowToast("Müşteri kasaya geliyor..."); return false; }
            if (_atCashier && QueueOrder > 0) { GameEvents.ShowToast("Önce sıradaki müşteriye hizmet ver."); return false; }
            if (!_atCashier) Release();   // gezinme noktasını başkasına bırak
            CustomerManager.Instance.ClearApproacher(this);
            var context = _atCashier ? DialogueContext.Cashier : DialogueContext.NearPlayer;
            var data = CustomerManager.Instance.PickDialogue(context);
            if (data == null || DialogueUI.Instance == null) return false;
            _agent.velocity = Vector3.zero;
            _fsm.Go(CustomerState.Talking);
            GetComponent<Player.CharacterAnimator>()?.FaceDown();
            DialogueUI.Instance.Open(this, data);
            return true;
        }

        /// <summary>{urun} ve {fiyat} yer tutucularını doldurur.</summary>
        public string Format(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string product = _wanted ? _wanted.displayName : "bir bitki";
            string price = _wanted ? _wanted.sellPrice.ToString() : "?";
            return text.Replace("{urun}", product).Replace("{fiyat}", price);
        }

        /// <summary>Seçeneğin sonucu: müşterinin cevabı, varsa alternatif teklif, konuşma bitti mi.</summary>
        public struct Answer
        {
            public string reply;
            public ItemData offer;   // null değilse UI "Sat / Vazgeç" sorar
            public bool done;
            public bool bought;
        }

        /// <summary>Oyuncu bir seçenek seçti: ekonomi ve satış sistemine (ShopManager) bağlanır.</summary>
        public Answer Choose(DialogueOption option)
        {
            var cm = CustomerManager.Instance;
            switch (option.action)
            {
                case DialogueAction.SellRequested:
                    if (_wanted != null && InventoryManager.Instance.Has(_wanted)) return Sell(_wanted, Format(option.reply));
                    return OfferAlternative(_wanted);

                case DialogueAction.SellPlant:
                    var item = option.plant ? option.plant.productItem : null;
                    if (item != null && cm.Available(item, _wanted) > 0) return Sell(item, Format(option.reply));
                    return OfferAlternative(item);

                case DialogueAction.OfferAlternative:
                    return OfferAlternative(_wanted);

                case DialogueAction.Info:
                    LevelManager.Instance.AddXp(GameDatabase.Instance.economy.xpPerHelpfulAnswer);
                    return new Answer { reply = Format(option.reply) + " (+XP)", done = true };

                default:   // Decline
                    return new Answer { reply = Format(option.reply), done = true };
            }
        }

        Answer OfferAlternative(ItemData missing)
        {
            var alt = CustomerManager.Instance.FindAlternative(missing, _wanted);
            string name = missing ? missing.displayName : "O ürün";
            if (alt == null)
                return new Answer { reply = missing ? $"{name} yokmuş, hiç ürün de kalmamış. Sonra tekrar gelirim." : "Hiç ürün kalmamış galiba. Sonra tekrar gelirim.", done = true };
            if (missing == null)   // "stokta ne var göstereyim" seçeneği: eksik ürün yok, sadece öneri
                return new Answer { reply = $"Bak, {alt.displayName} var ({alt.sellPrice} coin). Alır mısın?", offer = alt };
            return new Answer { reply = $"{name} şu an stokta yok. Bunun yerine {alt.displayName} ({alt.sellPrice} coin) ister misin?", offer = alt };
        }

        /// <summary>Alternatif teklifine "Sat" denince.</summary>
        public Answer AcceptOffer(ItemData offer) =>
            InventoryManager.Instance.Has(offer) ? Sell(offer, "Olur, onu alayım!") : new Answer { reply = "Galiba o da bitmiş.", done = true };

        Answer Sell(ItemData item, string reply)
        {
            // Satış tek yerden: ShopManager (coin + bahşiş + XP). Müşterinin rezervasyonu burada bırakılır.
            if (_wanted != null) { CustomerManager.Instance.ReleaseWanted(_wanted); _wanted = null; }
            int paid = CustomerManager.Instance.SellDirect(item, _tr.position);
            if (paid <= 0) return new Answer { reply = "Galiba o ürün bitmiş.", done = true };
            if (string.IsNullOrEmpty(reply)) reply = "Teşekkürler!";
            return new Answer { reply = $"{reply} (+{paid} coin)", done = true, bought = true };
        }

        /// <summary>DialogueUI kapanınca: müşteri uygun AI durumuna döner.</summary>
        public void EndTalk(bool bought)
        {
            if (_fsm.Current != CustomerState.Talking) return;
            if (bought)
            {
                SetBubble(Bubble.Result, CustomerManager.Instance.coinIcon);
                _saleDone = true;
                if (_atCashier) _fsm.Go(CustomerState.Purchasing);   // kısa ödeme anı, sonra çıkış
                else Leave();
                return;
            }
            SetBubble(Bubble.None, null);
            if (_atCashier) { Leave(); return; }      // kasada anlaşamadık: müşteri gider
            _askedPlayer = true;                       // oyuncunun yanında: gezinmeye geri dön
            if (_browseCount < 3) StartBrowsing(); else Leave();
        }

        /// <summary>Doğrudan kasa (diyalogsuz) – eski yol, test ve hızlı satış için duruyor.</summary>
        public bool Serve()
        {
            if (_fsm.Current != CustomerState.WaitingForPlayer || !_atCashier || _served) return false;
            if (!_settled) { GameEvents.ShowToast("Müşteri kasaya geliyor..."); return false; }
            _served = true;
            _fsm.Go(CustomerState.Purchasing);
            return true;
        }

        void CompletePurchase()
        {
            int paid = CustomerManager.Instance.CompleteSale(_wanted, _tr.position);
            _wanted = null;
            SetBubble(Bubble.Result, paid > 0 ? CustomerManager.Instance.coinIcon : CustomerManager.Instance.sadIcon);
            if (paid > 0) GameEvents.ShowToast($"Satış! +{paid} coin");
            Leave();
        }

        void Leave()
        {
            Release();
            if (_wanted != null) { CustomerManager.Instance.ReleaseWanted(_wanted); _wanted = null; }
            CustomerManager.Instance.ClearApproacher(this);
            var exit = NavMeshManager.Instance.First(TargetPointType.Exit);
            _fsm.Go(CustomerState.Leaving);
            GoTo(exit ? exit.transform.position : _tr.position);
        }

        void Release()
        {
            if (_target != null) NavMeshManager.Instance.Release(_target, this);
            _target = null;
        }

        // ---------------------------------------------------------------- movement helpers

        void GoTo(Vector3 p, bool quiet = false)
        {
            if (!_agent.isOnNavMesh) return;
            if (NavMesh.SamplePosition(new Vector3(p.x, p.y, 0f), out var hit, 2f, NavMesh.AllAreas))
            {
                _agent.SetDestination(hit.position);
                _stuck = 0f; _settled = false;
            }
            else if (!quiet) Debug.LogWarning($"[NavMesh] {name}: target {p} is not on the NavMesh.");
        }

        bool Arrived() =>
            !_agent.pathPending && _agent.remainingDistance <= _agent.stoppingDistance + 0.1f;

        bool _settled;
        float _stuck;

        /// <summary>Arrived, or blocked close to the target by other agents (avoidance) for a moment:
        /// then the spot counts as reached instead of pushing forever.</summary>
        bool ComputeSettled(float dt)
        {
            if (!_agent.isOnNavMesh || _agent.pathPending) return false;
            if (Arrived()) return true;
            float near = _fsm.Current == CustomerState.Entering ? 1.6f : _fsm.Current == CustomerState.WaitingForPlayer ? 0.7f : 1.1f;
            near *= Mathf.Max(0.35f, _tr.localScale.x);   // bahçede küçük ölçek
            if (_agent.remainingDistance > near || _agent.velocity.sqrMagnitude > 0.04f) { _stuck = 0f; return false; }
            _stuck += dt;
            return _stuck > 0.8f;
        }

        void SetBubble(Bubble mode, Sprite icon)
        {
            _bubble = icon != null ? mode : Bubble.None;
            if (bubble) bubble.enabled = icon != null;
            if (bubbleIcon) { bubbleIcon.enabled = icon != null; bubbleIcon.sprite = icon; }
        }

        public override void Interact(Player.PlayerInteraction player)
        {
            switch (_fsm.Current)
            {
                case CustomerState.WaitingForPlayer:
                case CustomerState.Browsing:
                case CustomerState.SelectingPlant:
                case CustomerState.Entering:
                    StartTalk();   // oyuncu da konuşmayı başlatabilir
                    break;
                case CustomerState.ApproachingPlayer:
                    StartTalk();
                    break;
                default:
                    GameEvents.ShowToast(_fsm.Current == CustomerState.Leaving ? "Müşteri çıkıyor." : "Müşteri ödeme yapıyor.");
                    break;
            }
        }

        void OnDisable()
        {
            // Sahne kapanırken de rezervasyonlar temizlensin (havuza dönüşte Cleanup zaten çalıştı).
            if (!_released) Cleanup();
        }

        void OnDrawGizmosSelected()
        {
            if (_agent == null || !_agent.hasPath) return;
            Gizmos.color = Color.yellow;
            var c = _agent.path.corners;
            for (int i = 1; i < c.Length; i++) Gizmos.DrawLine(c[i - 1], c[i]);
        }
    }
}
