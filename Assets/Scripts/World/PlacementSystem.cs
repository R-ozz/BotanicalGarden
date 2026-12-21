using System.Collections;
using System.Collections.Generic;
using BotanicalGarden.AI;
using BotanicalGarden.Core;
using BotanicalGarden.Data;
using BotanicalGarden.Player;
using BotanicalGarden.Systems;
using BotanicalGarden.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BotanicalGarden.World
{
    /// <summary>
    /// Sera yerleştirme sistemi (MVP):
    ///   Envanter "Yerleştir" -> yerleştirme modu -> obje parmağı / fareyi takip eder (ızgaraya oturur)
    ///   -> yeşil = konabilir, kırmızı = konamaz -> Onayla. Sonradan dokun: Taşı / Döndür / Kaldır.
    ///
    /// Hocanın PixelTime/TileBuildingManager örneğinden alınan fikirler:
    ///   - Grid.WorldToCell ile ızgaraya oturtma, hayalet (ghost) önizlemenin yeşil/kırmızı boyanması,
    ///   - InputAction'ların kodda tanımlanması (R / Enter / Esc / Delete),
    ///   - Kayıt: yerleşim listesi JSON kaydına yazılır (orada PlayerPrefs, burada SaveManager).
    /// Hocanın AdvancedInputController örneğinden: "hold(duration=...)" etkileşimi ile basılı tutarak taşıma.
    /// Physics: OverlapBox + ContactFilter2D + önceden ayrılmış dizi (NonAlloc, GC çöpü yok).
    /// </summary>
    public class PlacementSystem : MonoBehaviour
    {
        public static PlacementSystem Instance { get; private set; }
        public static bool IsPlacing => Instance != null && Instance._ghost != null;

        /// <summary>Bütün sahnelerdeki yerleşimler. Statik: bahçe sahnesinde de kaydedilebilsin.</summary>
        public static readonly List<SaveData.PlacedItem> Records = new List<SaveData.PlacedItem>();

        [Header("Scene references")]
        public Grid grid;
        [Tooltip("Obje konabilecek zemin (kasa bölgesi ve kapı koridoru bunun dışında).")]
        public PolygonCollider2D editableArea;
        [Tooltip("Yerleşimden sonra bu iki nokta arasında yol kalmalı (kapı -> kasa).")]
        public Transform pathCheckFrom, pathCheckTo;
        public SpriteRenderer gridOverlay;
        [Tooltip("Çakışma kontrolü: yerleşmiş objeler, yasak bölgeler, karakterler.")]
        public LayerMask blockingLayers;

        static readonly Color Ok = new Color(0.55f, 1f, 0.55f, 0.75f);
        static readonly Color Bad = new Color(1f, 0.45f, 0.45f, 0.75f);

        PlacedObject _ghost;         // yerleştirilen veya taşınan obje
        bool _isNew;                 // yeni mi (envanterden) yoksa taşıma mı?
        Vector2Int _oldCell;
        bool _oldFlip;
        bool _valid;
        PlacedObject _menuTarget;    // dokunulan obje (Taşı / Döndür / Kaldır menüsü)

        readonly Collider2D[] _hits = new Collider2D[8];
        ContactFilter2D _filter;
        NavMeshPath _path;
        InputAction _rotate, _confirm, _cancel, _delete, _hold;
        Camera _cam;

        // UI (kendi nested canvas'ı)
        Canvas _barCanvas;
        Text _status;
        Button _confirmButton, _rotateButton, _removeButton, _cancelButton, _moveButton;

        void Awake()
        {
            Instance = this;
            _filter = new ContactFilter2D { useTriggers = true };
            _filter.SetLayerMask(blockingLayers);
            _path = new NavMeshPath();

            // Kodla tanımlanan klavye kısayolları (hocanın TileBuildingManager örneği gibi).
            _rotate = new InputAction("Rotate", binding: "<Keyboard>/r");
            _confirm = new InputAction("Confirm", binding: "<Keyboard>/enter");
            _confirm.AddBinding("<Keyboard>/numpadEnter");
            _cancel = new InputAction("Cancel", binding: "<Keyboard>/escape");
            _delete = new InputAction("Delete", binding: "<Keyboard>/delete");
            // Basılı tutunca taşıma: Hold etkileşimi 0.6 sn sonra "performed" olur.
            _hold = new InputAction("HoldToMove", binding: "<Pointer>/press", interactions: "hold(duration=0.6)");
        }

        void OnEnable()
        {
            _rotate.performed += OnRotateKey; _confirm.performed += OnConfirmKey;
            _cancel.performed += OnCancelKey; _delete.performed += OnDeleteKey; _hold.performed += OnHold;
            _rotate.Enable(); _confirm.Enable(); _cancel.Enable(); _delete.Enable(); _hold.Enable();
        }

        void OnDisable()
        {
            _rotate.performed -= OnRotateKey; _confirm.performed -= OnConfirmKey;
            _cancel.performed -= OnCancelKey; _delete.performed -= OnDeleteKey; _hold.performed -= OnHold;
            _rotate.Disable(); _confirm.Disable(); _cancel.Disable(); _delete.Disable(); _hold.Disable();
            if (InputReader.Instance) InputReader.Instance.Tapped -= OnTap;
        }

        void OnDestroy()
        {
            _rotate.Dispose(); _confirm.Dispose(); _cancel.Dispose(); _delete.Dispose(); _hold.Dispose();
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            _cam = Camera.main;
            if (InputReader.Instance) InputReader.Instance.Tapped += OnTap;
            if (gridOverlay) gridOverlay.enabled = false;
            BuildBar();
            Restore();
        }

        // ================================================================ capacity

        public static int CapacityFor(int level)
        {
            var cfg = GameDatabase.Instance.economy;
            return cfg.greenhouseBaseCapacity + cfg.greenhouseCapacityPerLevel * Mathf.Max(0, level - 1);
        }

        public static int CountIn(string scene)
        {
            int n = 0;
            foreach (var r in Records) if (r.scene == scene) n++;
            return n;
        }

        public static int Capacity => CapacityFor(LevelManager.Instance ? LevelManager.Instance.Level : 1);
        public static int Used => CountIn(GameManager.GreenhouseScene);

        /// <summary>Yerleştirilmiş dekor sayısı (bahşiş bonusu için).</summary>
        public static int PlacedDecorations()
        {
            int n = 0;
            foreach (var r in Records)
                if (GameDatabase.Instance.GetItem(r.itemId) is PlaceableData p && p.isDecoration) n++;
            return n;
        }

        /// <summary>Yerleşmiş kitaplık / depo rafı: envanter kapasitesine ek.</summary>
        public static int StorageBonus()
        {
            int n = 0;
            foreach (var r in Records)
                if (GameDatabase.Instance.GetItem(r.itemId) is PlaceableData p) n += p.storageBonus;
            return n;
        }

        // ================================================================ save

        public static void Import(List<SaveData.PlacedItem> list)
        {
            Records.Clear();
            if (list != null) Records.AddRange(list);
            if (Instance != null) Instance.Restore();
        }

        public static List<SaveData.PlacedItem> Export() => new List<SaveData.PlacedItem>(Records);

        readonly List<PlacedObject> _spawned = new List<PlacedObject>();

        /// <summary>Kayıttaki objeleri bu sahnede oluşturur (sahne her açıldığında).</summary>
        void Restore()
        {
            CancelPlacement();
            foreach (var o in _spawned) if (o) Destroy(o.gameObject);
            _spawned.Clear();
            string scene = SceneManager.GetActiveScene().name;
            foreach (var r in Records)
            {
                if (r.scene != scene) continue;
                var data = GameDatabase.Instance.GetItem(r.itemId) as PlaceableData;
                if (data == null || data.prefab == null) { Debug.LogWarning($"[Placement] Unknown placeable '{r.itemId}'."); continue; }
                var obj = Spawn(data, r.uid, r.flipped);
                obj.Cell = new Vector2Int(r.cellX, r.cellY);
                obj.transform.position = CellToWorld(obj.Cell);
                obj.SetGhost(false, Color.white);
            }
            if (_spawned.Count > 0 && NavMeshManager.Instance) NavMeshManager.Instance.RebuildAsync();
        }

        PlacedObject Spawn(PlaceableData data, string uid, bool flipped)
        {
            var go = Instantiate(data.prefab, transform);
            var obj = go.GetComponent<PlacedObject>();
            obj.Init(uid, data, flipped);
            _spawned.Add(obj);
            return obj;
        }

        // ================================================================ public API (UI buttons call these)

        /// <summary>Envanterdeki "Yerleştir" butonu.</summary>
        public bool BeginPlace(PlaceableData data)
        {
            if (data == null || data.prefab == null) return false;
            if (!InventoryManager.Instance.Has(data)) { GameEvents.ShowToast("Envanterde yok. Önce mağazadan al."); return false; }
            if (Used >= Capacity)
            {
                GameEvents.ShowToast($"Sera dolu ({Used}/{Capacity}). Seviye atlayınca yer açılır.");
                return false;
            }
            CancelPlacement();
            UIManager.Instance?.CloseAll();
            UIManager.Instance?.CloseContextPanels();
            var obj = Spawn(data, System.Guid.NewGuid().ToString("N").Substring(0, 8), false);
            _isNew = true;
            StartGhost(obj, WorldToCell(ScreenCenterWorld()));
            return true;
        }

        public void BeginMove(PlacedObject obj)
        {
            if (obj == null) return;
            CancelPlacement();
            CloseMenu();
            UIManager.Instance?.CloseContextPanels();
            _isNew = false;
            _oldCell = obj.Cell;
            _oldFlip = obj.Flipped;
            StartGhost(obj, obj.Cell);
        }

        void StartGhost(PlacedObject obj, Vector2Int cell)
        {
            _ghost = obj;
            PlayerInteraction.Instance?.CancelPending();
            MoveGhost(cell);
            if (gridOverlay) gridOverlay.enabled = true;
            ShowBar(placing: true);
        }

        public void Rotate()
        {
            var target = _ghost ? _ghost : _menuTarget;
            if (target == null) return;
            target.SetFlipped(!target.Flipped);
            if (_ghost) Validate();
            else { SaveRecord(target); GameEvents.RaisePlacement(); }
        }

        public void Confirm()
        {
            if (_ghost == null) return;
            Validate();
            if (!_valid) { GameEvents.ShowToast("Buraya konamaz (kırmızı)."); return; }
            var obj = _ghost;
            bool wasNew = _isNew;
            if (wasNew) InventoryManager.Instance.Remove(obj.Data, 1);
            EndGhost();
            obj.SetGhost(false, Color.white);
            SaveRecord(obj);
            GameEvents.RaisePlacement();
            GameEvents.ShowToast(wasNew ? $"{obj.DisplayName} yerleştirildi." : $"{obj.DisplayName} taşındı.");
            // Obje NavMesh'te yeni bir engel: arka planda yeniden hesapla, sonra kapı -> kasa yolunu kontrol et.
            StartCoroutine(CheckPathAfterRebake(obj, wasNew, _oldCell, _oldFlip));
        }

        public void CancelPlacement()
        {
            if (_ghost == null) return;
            var obj = _ghost;
            EndGhost();
            if (_isNew) { _spawned.Remove(obj); Destroy(obj.gameObject); }
            else
            {
                obj.Cell = _oldCell;
                obj.transform.position = CellToWorld(_oldCell);
                obj.SetFlipped(_oldFlip);
                obj.SetGhost(false, Color.white);
            }
        }

        /// <summary>Kaldır: obje envantere geri döner. İçinde bitki varsa önce hasat edilmeli.</summary>
        public void Remove()
        {
            var obj = _ghost ? _ghost : _menuTarget;
            if (obj == null) return;
            if (_ghost && _isNew) { CancelPlacement(); return; }
            if (obj.HasPlants) { GameEvents.ShowToast("Önce içindeki bitkiyi hasat et veya taşı."); return; }
            if (_ghost) EndGhost();
            CloseMenu();
            RemoveObject(obj, refund: true);
            GameEvents.ShowToast($"{obj.DisplayName} envantere geri alındı.");
        }

        void RemoveObject(PlacedObject obj, bool refund)
        {
            obj.ReleaseSlots();
            Records.RemoveAll(r => r.uid == obj.Uid);
            _spawned.Remove(obj);
            if (refund) InventoryManager.Instance.Add(obj.Data, 1);   // yerleştirilebilirler depo kapasitesi kullanmaz
            Destroy(obj.gameObject);
            if (NavMeshManager.Instance) NavMeshManager.Instance.RebuildAsync();
            GameEvents.RaisePlacement();
            SaveManager.Instance?.Save();
        }

        void EndGhost()
        {
            _ghost = null;
            if (gridOverlay) gridOverlay.enabled = false;
            HideBar();
        }

        void SaveRecord(PlacedObject obj)
        {
            var r = Records.Find(x => x.uid == obj.Uid);
            if (r == null)
            {
                r = new SaveData.PlacedItem { uid = obj.Uid, itemId = obj.Data.id, scene = SceneManager.GetActiveScene().name };
                Records.Add(r);
            }
            r.cellX = obj.Cell.x; r.cellY = obj.Cell.y; r.flipped = obj.Flipped;
            SaveManager.Instance?.Save();
        }

        IEnumerator CheckPathAfterRebake(PlacedObject obj, bool wasNew, Vector2Int oldCell, bool oldFlip)
        {
            var nav = NavMeshManager.Instance;
            if (nav == null || pathCheckFrom == null || pathCheckTo == null) yield break;
            nav.RebuildAsync();
            yield return null;
            while (nav.IsRebaking) yield return null;
            if (obj == null) yield break;
            if (PathOk()) yield break;

            // Yol kapandı: yerleşimi geri al (müşteriler kasaya ulaşabilmeli).
            GameEvents.ShowToast("Bu yerleşim kapıdan kasaya giden yolu kapatıyor, geri alındı.");
            if (wasNew) RemoveObject(obj, refund: true);
            else
            {
                obj.Cell = oldCell;
                obj.transform.position = CellToWorld(oldCell);
                obj.SetFlipped(oldFlip);
                SaveRecord(obj);
                nav.RebuildAsync();
            }
        }

        public bool PathOk()
        {
            if (pathCheckFrom == null || pathCheckTo == null) return true;
            if (!NavMesh.SamplePosition(pathCheckFrom.position, out var a, 1f, NavMesh.AllAreas)) return false;
            if (!NavMesh.SamplePosition(pathCheckTo.position, out var b, 1f, NavMesh.AllAreas)) return false;
            return NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, _path) && _path.status == NavMeshPathStatus.PathComplete;
        }

        // ================================================================ grid + validity

        public Vector2Int WorldToCell(Vector3 world)
        {
            var c = grid.WorldToCell(world);
            return new Vector2Int(c.x, c.y);
        }

        public Vector3 CellToWorld(Vector2Int cell)
        {
            // Hücrenin ortası = objenin ayak (pivot) noktası (parmağın altındaki hücreye oturur).
            var p = grid.CellToWorld(new Vector3Int(cell.x, cell.y, 0));
            return new Vector3(p.x + grid.cellSize.x * 0.5f, p.y + grid.cellSize.y * 0.5f, 0f);
        }

        void MoveGhost(Vector2Int cell)
        {
            if (_ghost == null) return;
            _ghost.Cell = cell;
            _ghost.transform.position = CellToWorld(cell);
            Validate();
        }

        /// <summary>Konabilir mi? 1) ayak izi tamamen düzenlenebilir zeminde 2) başka obje / yasak bölge / karakterle çakışmıyor.</summary>
        public bool CanPlaceAt(PlacedObject obj, out string reason)
        {
            reason = null;
            var fp = obj.Footprint;
            Vector2 center = fp.transform.TransformPoint(fp.offset);
            Vector2 size = Vector2.Scale(fp.size, fp.transform.lossyScale);
            Vector2 half = size * 0.5f;

            if (editableArea != null)
            {
                if (!editableArea.OverlapPoint(center) ||
                    !editableArea.OverlapPoint(center + new Vector2(-half.x, -half.y)) ||
                    !editableArea.OverlapPoint(center + new Vector2(half.x, -half.y)) ||
                    !editableArea.OverlapPoint(center + new Vector2(-half.x, half.y)) ||
                    !editableArea.OverlapPoint(center + new Vector2(half.x, half.y)))
                { reason = "Bu alan yerleşime kapalı."; return false; }
            }

            int count = Physics2D.OverlapBox(center, size * 0.98f, 0f, _filter, _hits);
            for (int i = 0; i < count; i++)
            {
                var h = _hits[i];
                if (h == null || h.transform.IsChildOf(obj.transform)) continue;   // kendisi
                reason = h.GetComponentInParent<PlacedObject>() ? "Başka bir objeyle çakışıyor." :
                         h.gameObject.layer == LayerMask.NameToLayer("Characters") ? "Birisi orada duruyor." : "Burası geçit / kasa alanı.";
                return false;
            }
            return true;
        }

        void Validate()
        {
            _valid = CanPlaceAt(_ghost, out var reason);
            LastReason = reason;
            _ghost.SetGhost(true, _valid ? Ok : Bad);
            if (_status)
            {
                _status.text = _valid ? $"{_ghost.DisplayName}: konabilir  •  Sera {Used + (_isNew ? 1 : 0)}/{Capacity}" : reason;
                _status.color = _valid ? new Color(0.2f, 0.5f, 0.15f) : new Color(0.7f, 0.15f, 0.1f);
            }
            if (_confirmButton) _confirmButton.interactable = _valid;
        }

        Vector3 ScreenCenterWorld()
        {
            if (_cam == null) _cam = Camera.main;
            var p = _cam.ViewportToWorldPoint(new Vector3(0.5f, 0.45f, -_cam.transform.position.z));
            p.z = 0f;
            return p;
        }

        Vector3 ScreenToWorld(Vector2 screen)
        {
            if (_cam == null) _cam = Camera.main;
            var p = _cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -_cam.transform.position.z));
            p.z = 0f;
            return p;
        }

        void Update()
        {
            if (_ghost == null) return;
            var input = InputReader.Instance;
            if (input == null) return;
            // Dokunmatik: parmak basılıyken obje parmağı takip eder. PC: fare hareket edince takip eder.
            bool mouseMoved = Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 0.01f;
            if (!input.PointerHeld && !mouseMoved) return;
            if (InputReader.IsOverUi(input.PointerPosition)) return;
            var cell = WorldToCell(ScreenToWorld(input.PointerPosition));
            if (cell != _ghost.Cell) MoveGhost(cell);   // sadece hücre değişince kontrol et (her kare değil)
        }

        void OnTap(Vector2 screen)
        {
            if (_ghost != null) MoveGhost(WorldToCell(ScreenToWorld(screen)));
        }

        // ================================================================ keyboard / hold

        bool Blocked => DialogueUI.IsOpen || (UIManager.Instance && UIManager.Instance.IsModalOpen);

        void OnRotateKey(InputAction.CallbackContext _) { if (_ghost) Rotate(); }
        void OnConfirmKey(InputAction.CallbackContext _) { if (_ghost) Confirm(); }
        void OnCancelKey(InputAction.CallbackContext _) { if (_ghost) CancelPlacement(); else CloseMenu(); }
        void OnDeleteKey(InputAction.CallbackContext _) { if (_ghost || _menuTarget) Remove(); }

        void OnHold(InputAction.CallbackContext _)
        {
            if (_ghost != null || Blocked || InputReader.Instance == null) return;
            var pos = InputReader.Instance.PointerPosition;
            if (InputReader.IsOverUi(pos)) return;
            var obj = FindPlacedAt(ScreenToWorld(pos));
            if (obj != null) BeginMove(obj);
        }

        static readonly Collider2D[] _pickHits = new Collider2D[8];

        static PlacedObject FindPlacedAt(Vector2 world)
        {
            int n = Physics2D.OverlapPoint(world, new ContactFilter2D { useTriggers = true }, _pickHits);
            for (int i = 0; i < n; i++)
            {
                var o = _pickHits[i].GetComponentInParent<PlacedObject>();
                if (o != null) return o;
            }
            return null;
        }

        // ================================================================ object menu + bar UI

        public void OpenObjectMenu(PlacedObject obj)
        {
            if (_ghost != null) return;
            _menuTarget = obj;
            UIManager.Instance?.CloseContextPanels();
            ShowBar(placing: false);
            _status.text = obj.HasPlants ? $"{obj.DisplayName} (içinde bitki var)" : obj.DisplayName;
            _status.color = UIFactory.TextDark;
        }

        void CloseMenu()
        {
            _menuTarget = null;
            if (_ghost == null) HideBar();
        }

        void BuildBar()
        {
            var ui = UIManager.Instance;
            if (ui == null || ui.canvas == null) return;
            var root = UIFactory.Rect(ui.canvas.transform, "PlacementBar");
            root.Fixed(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 24), new Vector2(1180, 200));
            _barCanvas = root.gameObject.AddComponent<Canvas>();   // nested canvas: sadece bu bar yeniden çizilir
            _barCanvas.overrideSorting = true;
            _barCanvas.sortingLayerName = SortingLayers.UI;
            _barCanvas.sortingOrder = 120;
            root.gameObject.AddComponent<GraphicRaycaster>();

            var bg = UIFactory.Panel(root, "Bg", UIFactory.Cream);
            bg.rectTransform.Stretch();
            var o = bg.gameObject.AddComponent<Outline>();
            o.effectColor = UIFactory.WoodDark; o.effectDistance = new Vector2(5, -5);

            _status = UIFactory.Label(root, "Status", "", 30, UIFactory.TextDark);
            _status.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -64), new Vector2(-20, -8));

            _confirmButton = BarButton(root, "Onayla", UIFactory.Green, 0, Confirm);
            _moveButton = BarButton(root, "Taşı", UIFactory.Green, 0, () => BeginMove(_menuTarget));
            _rotateButton = BarButton(root, "Döndür", UIFactory.Blue, 1, Rotate);
            _removeButton = BarButton(root, "Kaldır", UIFactory.Orange, 2, Remove);
            _cancelButton = BarButton(root, "İptal", UIFactory.Red, 3, () => { if (_ghost) CancelPlacement(); else CloseMenu(); });
            _barCanvas.enabled = false;
        }

        static Button BarButton(RectTransform root, string label, Color c, int index, UnityEngine.Events.UnityAction a)
        {
            var b = UIFactory.Button(root, label, label, c, 30, a);
            ((RectTransform)b.transform).Fixed(new Vector2(0.125f + 0.25f * index, 0f), new Vector2(0.5f, 0f), new Vector2(0, 18), new Vector2(250, 96));
            return b;
        }

        void ShowBar(bool placing)
        {
            if (_barCanvas == null) BuildBar();
            if (_barCanvas == null) return;
            _confirmButton.gameObject.SetActive(placing);
            _moveButton.gameObject.SetActive(!placing);
            _removeButton.gameObject.SetActive(!placing || !_isNew);
            _cancelButton.SetLabel(placing ? "İptal" : "Kapat");
            _barCanvas.enabled = true;
        }

        void HideBar()
        {
            if (_barCanvas) _barCanvas.enabled = false;
        }

        // ---- AutoTest yardımcıları
        public PlacedObject Ghost => _ghost;
        public bool GhostValid => _valid;
        public string LastReason { get; private set; }
        public void MoveGhostTo(Vector3 world) => MoveGhost(WorldToCell(world));
        public IReadOnlyList<PlacedObject> Spawned => _spawned;
    }
}
