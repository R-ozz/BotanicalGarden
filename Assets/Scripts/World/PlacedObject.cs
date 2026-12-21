using BotanicalGarden.AI;
using BotanicalGarden.Data;
using UnityEngine;

namespace BotanicalGarden.World
{
    /// <summary>
    /// Seraya yerleştirilmiş bir mobilya / saksı / dekor. Prefab kökünde durur.
    /// Kök = ayak hizası (pivot): Sorting Group bu Y'ye göre karakterlerle aynı katmanda sıralanır.
    /// Kökteki collider dokunma alanıdır; "Footprint" çocuğundaki BoxCollider2D zemindeki ayak izidir (çakışma kontrolü + NavMesh engeli).
    /// </summary>
    public class PlacedObject : Interactable
    {
        [Header("Prefab references")]
        public SpriteRenderer art;
        [Tooltip("Zemindeki ayak izi (Placeable katmanı + NavMesh engeli). Kökteki collider ise dokunma alanıdır.")]
        public BoxCollider2D footprint;
        [Tooltip("Bitki konabilen yerler (saksı: 1, raf: 2-3). Boş bırakılırsa sadece dekor.")]
        public PlantController[] slots = new PlantController[0];
        [Tooltip("Müşterinin bu objeye bakmak için duracağı nokta (önünde).")]
        public TargetPoint browsePoint;

        public string Uid { get; private set; }
        public PlaceableData Data { get; private set; }
        public Vector2Int Cell { get; set; }
        public bool Flipped { get; private set; }
        public BoxCollider2D Footprint => footprint;
        Collider2D _hit;

        public override string DisplayName => Data ? Data.displayName : "Obje";
        public override bool ActsImmediately => true;   // oyuncu yürümeden menü açılır

        void Awake()
        {
            _hit = GetComponent<Collider2D>();
            priority = 0;   // üstündeki bitki yeri (priority 1) dokunuşu önce alır
        }

        /// <summary>Instantiate'ten hemen sonra çağrılır (Start'tan önce), saksı kimliklerini verir.</summary>
        public void Init(string uid, PlaceableData data, bool flipped)
        {
            Uid = uid;
            Data = data;
            name = $"Placed_{data.id}_{uid}";
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                slots[i].spotId = $"{uid}_s{i}";
                slots[i].Bind();
            }
            SetFlipped(flipped);
        }

        /// <summary>2D çizimde 90° döndürme anlamsız olduğu için "Döndür" objeyi yatayda aynalar.</summary>
        public void SetFlipped(bool flipped)
        {
            Flipped = flipped;
            if (art) art.flipX = flipped;
            foreach (var s in slots)
            {
                if (s == null) continue;
                var p = s.transform.localPosition;
                p.x = flipped ? -BaseX(s) : BaseX(s);   // slot da aynalanır
                s.transform.localPosition = p;
            }
        }

        // Slotların prefab'daki ilk x konumu (aynalama için).
        float[] _baseX;
        float BaseX(PlantController s)
        {
            if (_baseX == null)
            {
                _baseX = new float[slots.Length];
                for (int i = 0; i < slots.Length; i++) _baseX[i] = slots[i] ? slots[i].transform.localPosition.x : 0f;
            }
            int index = System.Array.IndexOf(slots, s);
            return index >= 0 ? _baseX[index] : 0f;
        }

        public bool HasPlants
        {
            get
            {
                foreach (var s in slots) if (s != null && s.Data != null) return true;
                return false;
            }
        }

        /// <summary>Yerleştirme / taşıma sırasında: collider'lar kapalı (hayalet kendine çarpmasın), müşteri noktası kapalı.</summary>
        public void SetGhost(bool ghost, Color tint)
        {
            if (footprint) footprint.enabled = !ghost;
            if (_hit) _hit.enabled = !ghost;
            foreach (var s in slots) if (s) s.GetComponent<Collider2D>().enabled = !ghost;
            foreach (var r in GetComponentsInChildren<SpriteRenderer>()) r.color = ghost ? tint : Color.white;
            if (!ghost) foreach (var s in slots) if (s) s.Refresh();   // solgun bitki rengini geri yükle
            if (browsePoint && NavMeshManager.Instance)
            {
                if (ghost) NavMeshManager.Instance.Unregister(browsePoint);
                else if (slots.Length > 0) NavMeshManager.Instance.Register(browsePoint);
            }
        }

        public void ReleaseSlots()
        {
            if (browsePoint && NavMeshManager.Instance) NavMeshManager.Instance.Unregister(browsePoint);
            foreach (var s in slots) if (s) Systems.PlantManager.Instance?.Remove(s.spotId);
        }

        public override void Interact(Player.PlayerInteraction player)
        {
            PlacementSystem.Instance?.OpenObjectMenu(this);
        }
    }
}
