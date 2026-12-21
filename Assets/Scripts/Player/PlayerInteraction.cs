using BotanicalGarden.World;
using UnityEngine;

namespace BotanicalGarden.Player
{
    /// <summary>Turns taps into "walk to + interact" or plain movement.</summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerInteraction : MonoBehaviour
    {
        public static PlayerInteraction Instance { get; private set; }

        PlayerController _controller;
        Interactable _pending;
        float _pendingTimeout;
        Camera _cam;

        public PlayerController Controller => _controller;

        void Awake()
        {
            Instance = this;
            _controller = GetComponent<PlayerController>();
        }

        void OnEnable() { if (InputReader.Instance) InputReader.Instance.Tapped += OnTap; }
        void Start()
        {
            _cam = Camera.main;
            if (InputReader.Instance) { InputReader.Instance.Tapped -= OnTap; InputReader.Instance.Tapped += OnTap; }
        }
        void OnDisable() { if (InputReader.Instance) InputReader.Instance.Tapped -= OnTap; }

        void OnTap(Vector2 screenPos)
        {
            if (UI.UIManager.Instance != null && UI.UIManager.Instance.IsModalOpen) return;
            if (World.PlacementSystem.IsPlacing) return;   // yerleştirme modunda dokunuşları PlacementSystem kullanır
            if (_cam == null) _cam = Camera.main;
            Vector3 world = _cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -_cam.transform.position.z));
            world.z = 0f;

            var target = PickInteractable(world);
            if (target != null && target.ActsImmediately)
            {
                _pending = null;
                Interact(target);
                return;
            }
            if (target != null)
            {
                _pending = target;
                _pendingTimeout = 12f;
                if (!_controller.MoveTo(target.StandPosition)) { _pending = null; Interact(target); }
                return;
            }
            _pending = null;
            UI.UIManager.Instance?.CloseContextPanels();
            _controller.MoveTo(world);
        }

        // NonAlloc fizik sorgusu (hocanın OptimizedPhysicsAndUI / RaycastNonAlloc örneği): sonuç dizisi bir kere
        // ayrılır ve her dokunuşta tekrar kullanılır. OverlapPointAll her çağrıda yeni dizi oluşturup GC'ye çöp bırakıyordu.
        static readonly Collider2D[] _pickHits = new Collider2D[16];
        static ContactFilter2D _pickFilter = new ContactFilter2D { useTriggers = true };   // katman filtresi yok, trigger dahil

        static Interactable PickInteractable(Vector2 world)
        {
            Interactable best = null;
            int count = Physics2D.OverlapPoint(world, _pickFilter, _pickHits);
            for (int i = 0; i < count; i++)
            {
                var it = _pickHits[i].GetComponent<Interactable>();
                if (it == null || !it.isActiveAndEnabled) continue;
                if (best == null || it.priority > best.priority) best = it;
            }
            return best;
        }

        void Update()
        {
            if (_pending == null) return;
            _pendingTimeout -= Time.deltaTime;
            if (_pendingTimeout <= 0f) { _pending = null; return; }
            if (!_controller.Arrived) return;

            var target = _pending;
            _pending = null;
            float dist = Vector2.Distance(transform.position, target.StandPosition);
            if (dist <= target.interactRange) Interact(target);
            else Core.GameEvents.ShowToast("Oraya ulaşılamıyor.");
        }

        void Interact(Interactable target)
        {
            if (target == null) return;
            target.Interact(this);
        }

        public void CancelPending() => _pending = null;
    }
}
