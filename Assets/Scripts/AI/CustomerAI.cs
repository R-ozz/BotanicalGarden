using BotanicalGarden.Core;
using BotanicalGarden.Data;
using BotanicalGarden.Systems;
using BotanicalGarden.World;
using UnityEngine;
using UnityEngine.AI;

namespace BotanicalGarden.AI
{
    /// <summary>
    /// Customer driven by a real NavMeshAgent:
    /// Entering -> Browsing (reserved display point) -> SelectingPlant -> WaitingForPlayer (reserved queue slot)
    /// -> Purchasing -> Leaving. If the agent is not on a NavMesh the customer reports an error and leaves;
    /// there is deliberately no waypoint fallback.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class CustomerAI : Interactable
    {
        public SpriteRenderer bubble;
        public SpriteRenderer bubbleIcon;
        public float inspectSeconds = 2.5f;

        NavMeshAgent _agent;
        CustomerStateMachine _fsm;
        TargetPoint _target;
        ItemData _wanted;
        float _patience;
        int _browseCount;
        bool _served;

        public CustomerState State => _fsm.Current;
        public ItemData Wanted => _wanted;
        public override string DisplayName => "Müşteri";

        void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _agent.updateRotation = false;
            _agent.updateUpAxis = false;
            _fsm = new CustomerStateMachine(name);
            priority = 20;
        }

        void Start()
        {
            if (!_agent.isOnNavMesh)
            {
                Debug.LogError($"[NavMesh] Customer {name} spawned off the NavMesh. Check the bake. (No waypoint fallback.)");
                Destroy(gameObject);
                return;
            }
            SetBubble(null);
            var service = NavMeshManager.Instance.First(TargetPointType.Service);
            if (service) standPoint = service.transform;
            var entrance = NavMeshManager.Instance.First(TargetPointType.Entrance);
            // spread the arrivals a little so several customers never fight for one spot inside the door
            var inside = Vector3.down * 0.6f + Vector3.right * Random.Range(-0.9f, 0.9f);
            GoTo(entrance ? entrance.transform.position + inside : transform.position);
        }

        void Update()
        {
            float dt = GameClock.Instance ? GameClock.Instance.DeltaTime : Time.deltaTime;
            _fsm.Tick(dt);
            _agent.isStopped = dt <= 0f;
            _settled = ComputeSettled(dt);

            switch (_fsm.Current)
            {
                case CustomerState.Entering:
                    if (_settled || _fsm.TimeInState > 8f) StartBrowsing();
                    break;

                case CustomerState.Browsing:
                    if (_settled && _fsm.TimeInState > 0.2f)
                    {
                        _agent.velocity = Vector3.zero;
                        _fsm.Go(CustomerState.SelectingPlant);
                    }
                    break;

                case CustomerState.SelectingPlant:
                    if (_fsm.TimeInState >= inspectSeconds) Decide();
                    break;

                case CustomerState.WaitingForPlayer:
                    _patience -= dt;
                    if (_target != null && _target.order > 0) TryMoveUpQueue();
                    if (_patience <= 0f)
                    {
                        GameEvents.ShowToast("Bir müşteri beklemekten sıkılıp gitti.");
                        CustomerManager.Instance.ReleaseWanted(_wanted);
                        _wanted = null;
                        Leave();
                    }
                    break;

                case CustomerState.Purchasing:
                    if (_fsm.TimeInState >= 0.8f) CompletePurchase();
                    break;

                case CustomerState.Leaving:
                    if (_settled || _fsm.TimeInState > 20f) { CustomerManager.Instance.Unregister(this); Destroy(gameObject); }
                    break;
            }
        }

        void StartBrowsing()
        {
            Release();
            _target = NavMeshManager.Instance.ReserveRandom(TargetPointType.Browse, this);
            if (_target == null) { Leave(); return; }   // every display spot is taken
            _browseCount++;
            _fsm.Go(CustomerState.Browsing);
            GoTo(_target.transform.position);
        }

        void Decide()
        {
            _wanted = CustomerManager.Instance.ReserveRandomProduct();
            if (_wanted == null)
            {
                if (_browseCount < 2) { StartBrowsing(); return; }
                SetBubble(CustomerManager.Instance.sadIcon);
                GameEvents.ShowToast("Müşteri aradığını bulamadı. Rafları doldurmak için hasat yap!");
                Leave();
                return;
            }
            var slot = NavMeshManager.Instance.ReserveQueue(this);
            if (slot == null) { CustomerManager.Instance.ReleaseWanted(_wanted); _wanted = null; Leave(); return; }
            Release();
            _target = slot;
            _patience = GameDatabase.Instance.economy.customerPatience;
            SetBubble(_wanted.icon);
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

        public bool IsWaitingAtCounter => _fsm.Current == CustomerState.WaitingForPlayer && _settled;
        public int QueueOrder => _target != null ? _target.order : 99;

        /// <summary>Player served this customer (tap on customer or cashier).</summary>
        public bool Serve()
        {
            if (_fsm.Current != CustomerState.WaitingForPlayer || _served) return false;
            if (!_settled) { GameEvents.ShowToast("Müşteri kasaya geliyor..."); return false; }
            _served = true;
            _fsm.Go(CustomerState.Purchasing);
            return true;
        }

        void CompletePurchase()
        {
            int paid = CustomerManager.Instance.CompleteSale(_wanted);
            _wanted = null;
            SetBubble(paid > 0 ? CustomerManager.Instance.coinIcon : CustomerManager.Instance.sadIcon);
            if (paid > 0) GameEvents.ShowToast($"Satış! +{paid} coin");
            Leave();
        }

        void Leave()
        {
            Release();
            var exit = NavMeshManager.Instance.First(TargetPointType.Exit);
            _fsm.Go(CustomerState.Leaving);
            GoTo(exit ? exit.transform.position : transform.position);
        }

        void Release()
        {
            if (_target != null) NavMeshManager.Instance.Release(_target, this);
            _target = null;
        }

        void GoTo(Vector3 p)
        {
            if (!_agent.isOnNavMesh) return;
            if (NavMesh.SamplePosition(new Vector3(p.x, p.y, 0f), out var hit, 2f, NavMesh.AllAreas))
            {
                _agent.SetDestination(hit.position);
                _stuck = 0f; _settled = false;
            }
            else Debug.LogWarning($"[NavMesh] {name}: target {p} is not on the NavMesh.");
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
            if (_agent.remainingDistance > near || _agent.velocity.sqrMagnitude > 0.04f) { _stuck = 0f; return false; }
            _stuck += dt;
            return _stuck > 0.8f;
        }

        void SetBubble(Sprite icon)
        {
            if (bubble) bubble.enabled = icon != null;
            if (bubbleIcon) { bubbleIcon.enabled = icon != null; bubbleIcon.sprite = icon; }
        }

        public override void Interact(Player.PlayerInteraction player)
        {
            if (_fsm.Current == CustomerState.WaitingForPlayer)
            {
                if (!Serve()) return;
            }
            else GameEvents.ShowToast(_fsm.Current == CustomerState.SelectingPlant ? "Müşteri bitkileri inceliyor..." : "Müşteri geziniyor.");
        }

        void OnDestroy()
        {
            if (_wanted != null && CustomerManager.Instance) CustomerManager.Instance.ReleaseWanted(_wanted);
            if (NavMeshManager.Instance) Release();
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
