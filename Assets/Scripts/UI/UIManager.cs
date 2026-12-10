using System.Collections.Generic;
using BotanicalGarden.Core;
using BotanicalGarden.Data;
using BotanicalGarden.Systems;
using BotanicalGarden.World;
using UnityEngine;
using UnityEngine.UI;

namespace BotanicalGarden.UI
{
    /// <summary>
    /// HUD + panels (Shop, Inventory, Orders, Settings, Plant care, Scan, Expansion).
    /// The hierarchy is created once by BuildUI() (called by the editor setup and saved in the GameSystems prefab);
    /// button listeners are wired at runtime in Awake.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("Assets")]
        public Sprite roundedSprite;
        public Sprite coinIcon, gemIcon, xpIcon, playerPortrait;
        public Sprite shopIcon, inventoryIcon, ordersIcon, settingsIcon;
        public Sprite waterIcon, harvestIcon, scanIcon, sprayIcon, repotIcon, fertilizeIcon, plantIcon;
        [Tooltip("Working copies cut from the provided Map.png HUD (Assets/Art/UI/HUD).")]
        public Sprite hudPlayerPanel, hudXpFill, hudCoinPill, hudGemPill, hudSettings,
                      hudOrders, hudPlants, hudShop, hudBag, hudBuild, hudCatalog;

        [Header("Built hierarchy (auto)")]
        public Canvas canvas;
        public Text levelText, xpText, coinsText, gemsText, toastText;
        public Image xpFill;
        public CanvasGroup toastGroup;
        public Button shopButton, inventoryButton, ordersButton, settingsButton;
        public Button plantsButton, buildButton, catalogButton, coinPlusButton, gemPlusButton;
        public GameObject shopWindow, inventoryWindow, ordersWindow, settingsWindow, scanWindow, expansionWindow;
        public GameObject buildWindow, catalogWindow;
        public RectTransform shopContent, shopTabs, inventoryContent, inventoryTabs, ordersContent, buildContent, catalogContent;
        public Text inventoryCapacityText, scanText, expansionTitle, expansionText, settingsInfo;
        public Button expansionUnlockButton, saveButton, resetButton, soundButton, quitButton;
        public Button[] closeButtons;
        public GameObject plantPanel;
        public Text plantTitle, plantStatus;
        public RectTransform plantButtonsRow, seedRow;
        public Image plantIconImage;

        public bool IsModalOpen =>
            Active(shopWindow) || Active(inventoryWindow) || Active(ordersWindow) || Active(settingsWindow) ||
            Active(scanWindow) || Active(expansionWindow) || Active(buildWindow) || Active(catalogWindow);

        static bool Active(GameObject g) => g != null && g.activeSelf;

        ItemCategory? _shopFilter;
        ItemCategory? _invFilter;
        PlantController _plant;
        ExpansionData _expansion;
        float _toastTimer;
        int _resetClicks;
        readonly Queue<string> _toasts = new Queue<string>();

        // ---------------------------------------------------------------- lifecycle

        void Awake()
        {
            Instance = this;
            UIFactory.RoundedSprite = roundedSprite;
            if (canvas == null) BuildUI();
            Wire();
            CloseAll();
            if (plantPanel) plantPanel.SetActive(false);
            if (toastGroup) toastGroup.alpha = 0f;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => { AttachToCamera(); ClearToasts(); };
            AttachToCamera();
        }

        /// <summary>
        /// The HUD lives on a Screen Space - Camera canvas so it fills exactly the (letterboxed) game view:
        /// the live buttons then sit on the same spots as the HUD painted on Map.png.
        /// </summary>
        void AttachToCamera()
        {
            if (!canvas) return;
            var cam = Camera.main;
            canvas.renderMode = cam ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            canvas.sortingLayerName = "Overlay";
            canvas.sortingOrder = 100;
        }

        void OnEnable()
        {
            GameEvents.CoinsChanged += OnCoins;
            GameEvents.GemsChanged += OnGems;
            GameEvents.XpChanged += OnXp;
            GameEvents.Toast += EnqueueToast;
            GameEvents.InventoryChanged += RefreshOpen;
            GameEvents.OrdersChanged += RefreshOpen;
            GameEvents.LevelUp += OnLevelUp;
            GameEvents.PlantChanged += OnPlantChanged;
        }

        void OnDisable()
        {
            GameEvents.CoinsChanged -= OnCoins;
            GameEvents.GemsChanged -= OnGems;
            GameEvents.XpChanged -= OnXp;
            GameEvents.Toast -= EnqueueToast;
            GameEvents.InventoryChanged -= RefreshOpen;
            GameEvents.OrdersChanged -= RefreshOpen;
            GameEvents.LevelUp -= OnLevelUp;
            GameEvents.PlantChanged -= OnPlantChanged;
        }

        void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                toastGroup.alpha = Mathf.Clamp01(_toastTimer / 0.4f);
            }
            else if (_toasts.Count > 0)
            {
                toastText.text = _toasts.Dequeue();
                _toastTimer = 2.6f;
                toastGroup.alpha = 1f;
            }
        }

        void Wire()
        {
            shopButton.onClick.AddListener(() => OpenShop(null));
            inventoryButton.onClick.AddListener(OpenInventory);
            ordersButton.onClick.AddListener(OpenOrders);
            settingsButton.onClick.AddListener(OpenSettings);
            if (plantsButton) plantsButton.onClick.AddListener(() => OpenShop(ItemCategory.Seed));
            if (buildButton) buildButton.onClick.AddListener(OpenBuild);
            if (catalogButton) catalogButton.onClick.AddListener(OpenCatalog);
            if (coinPlusButton) coinPlusButton.onClick.AddListener(() => OpenShop(null));
            if (gemPlusButton) gemPlusButton.onClick.AddListener(() => GameEvents.ShowToast("Elmas mağazası MVP'de yok. Elmaslar seviye atlayınca gelir."));
            foreach (var b in closeButtons) if (b) b.onClick.AddListener(CloseAll);
            expansionUnlockButton.onClick.AddListener(() =>
            {
                if (_expansion != null && ExpansionManager.Instance.TryUnlock(_expansion)) CloseAll();
                else if (_expansion != null) OpenExpansion(_expansion);
            });
            saveButton.onClick.AddListener(() => { SaveManager.Instance.Save(); GameEvents.ShowToast("Oyun kaydedildi."); });
            resetButton.onClick.AddListener(() =>
            {
                _resetClicks++;
                if (_resetClicks < 2) { resetButton.SetLabel("Emin misin? Tekrar bas"); return; }
                _resetClicks = 0; resetButton.SetLabel("İlerlemeyi Sıfırla");
                CloseAll();
                SaveManager.Instance.DeleteSaveAndRestart();
            });
            soundButton.onClick.AddListener(() =>
            {
                AudioListener.volume = AudioListener.volume > 0.5f ? 0f : 1f;
                soundButton.SetLabel(AudioListener.volume > 0.5f ? "Ses: Açık" : "Ses: Kapalı");
            });
            quitButton.onClick.AddListener(() => { SaveManager.Instance.Save(); Application.Quit(); });
            BuildTabs(shopTabs, new (string, ItemCategory?)[]
            {
                ("Tümü", null), ("Tohum", ItemCategory.Seed), ("Malzeme", ItemCategory.Supply), ("Saksı", ItemCategory.Pot),
                ("Araç", ItemCategory.Tool), ("Dekor", ItemCategory.Decoration)
            }, c => { _shopFilter = c; RefreshShop(); });
            BuildTabs(inventoryTabs, new (string, ItemCategory?)[]
            {
                ("Tümü", null), ("Ürün", ItemCategory.Product), ("Tohum", ItemCategory.Seed), ("Malzeme", ItemCategory.Supply),
                ("Araç", ItemCategory.Tool)
            }, c => { _invFilter = c; RefreshInventory(); });
        }

        void BuildTabs(RectTransform row, (string, ItemCategory?)[] tabs, System.Action<ItemCategory?> onPick)
        {
            UIFactory.Clear(row);
            foreach (var (label, cat) in tabs)
            {
                var c = cat;
                var b = UIFactory.Button(row, "Tab_" + label, label, UIFactory.Orange, 26, () => onPick(c));
                b.gameObject.AddComponent<LayoutElement>().preferredWidth = 150;
            }
        }

        // ---------------------------------------------------------------- HUD

        void OnCoins(int v) { if (coinsText) coinsText.text = v.ToString("N0"); }
        void OnGems(int v) { if (gemsText) gemsText.text = v.ToString("N0"); }
        void OnXp(int lvl, int cur, int need)
        {
            if (levelText) levelText.text = $"Lv. {lvl}";
            if (xpFill) xpFill.fillAmount = need > 0 ? Mathf.Clamp01((float)cur / need) : 1f;
            if (xpText) xpText.text = need > 0 ? $"{cur}/{need} XP" : "MVP MAX";
        }
        void OnLevelUp(int lvl) => RefreshOpen();

        void EnqueueToast(string msg)
        {
            if (_toasts.Count > 4) _toasts.Dequeue();
            _toasts.Enqueue(msg);
        }

        // ---------------------------------------------------------------- windows

        public void CloseAll()
        {
            foreach (var w in new[] { shopWindow, inventoryWindow, ordersWindow, settingsWindow, scanWindow, expansionWindow, buildWindow, catalogWindow })
                if (w) w.SetActive(false);
        }

        public void CloseContextPanels()
        {
            if (plantPanel) plantPanel.SetActive(false);
            _plant = null;
        }

        public void ClearToasts()
        {
            _toasts.Clear();
            _toastTimer = 0f;
            if (toastGroup) toastGroup.alpha = 0f;
        }

        void Open(GameObject w)
        {
            ClearToasts();   // a window title must never sit under an old toast
            CloseAll();
            CloseContextPanels();
            w.SetActive(true);
        }

        void RefreshOpen()
        {
            if (Active(shopWindow)) RefreshShop();
            if (Active(inventoryWindow)) RefreshInventory();
            if (Active(ordersWindow)) RefreshOrders();
            if (Active(expansionWindow) && _expansion != null) OpenExpansion(_expansion);
            if (Active(buildWindow)) RefreshBuild();
            if (plantPanel && plantPanel.activeSelf) RefreshPlant();
        }

        public void OpenShop(ItemCategory? filter)
        {
            _shopFilter = filter;
            Open(shopWindow);
            RefreshShop();
        }

        void RefreshShop()
        {
            UIFactory.Clear(shopContent);
            foreach (var item in ShopManager.Instance.Catalog(_shopFilter))
            {
                var it = item;
                bool unlocked = ShopManager.Instance.IsUnlocked(it);
                bool owned = it.isTool && InventoryManager.Instance.Has(it);
                var cell = ItemCell(shopContent, it, unlocked ? it.displayName : $"Lv. {it.unlockLevel}");
                var price = UIFactory.Label(cell.transform, "Price", $"{it.buyPrice}", 26, UIFactory.TextDark);
                price.rectTransform.Fixed(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 62), new Vector2(170, 32));
                var b = UIFactory.Button(cell.transform, "Buy", owned ? "Sende" : "Satın Al", UIFactory.Green, 24, () => ShopManager.Instance.Buy(it));
                ((RectTransform)b.transform).Fixed(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 8), new Vector2(170, 52));
                b.interactable = unlocked && !owned;
                if (!unlocked) cell.color = UIFactory.Gray;
            }
        }

        public void OpenInventory()
        {
            _invFilter = null;
            Open(inventoryWindow);
            RefreshInventory();
        }

        void RefreshInventory()
        {
            UIFactory.Clear(inventoryContent);
            inventoryCapacityText.text = $"Depo: {InventoryManager.Instance.UsedCapacity}/{InventoryManager.Instance.Capacity}";
            foreach (var kv in InventoryManager.Instance.All())
            {
                var it = kv.Key;
                if (_invFilter.HasValue && it.category != _invFilter.Value) continue;
                var cell = ItemCell(inventoryContent, it, it.displayName);
                var count = UIFactory.Label(cell.transform, "Count", it.isTool ? "Araç" : $"x{kv.Value}", 28, UIFactory.TextDark);
                count.rectTransform.Fixed(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 62), new Vector2(170, 32));
                if (it.category == ItemCategory.Product)
                {
                    int quick = Mathf.Max(1, Mathf.RoundToInt(it.sellPrice * 0.7f));
                    var b = UIFactory.Button(cell.transform, "Sell", $"Sat {quick}", UIFactory.Blue, 24, () => ShopManager.Instance.QuickSell(it));
                    ((RectTransform)b.transform).Fixed(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 8), new Vector2(170, 52));
                }
            }
        }

        public void OpenOrders()
        {
            Open(ordersWindow);
            RefreshOrders();
        }

        void RefreshOrders()
        {
            UIFactory.Clear(ordersContent);
            var orders = OrderManager.Instance.Active;
            if (orders.Count == 0)
            {
                var t = UIFactory.Label(ordersContent, "Empty", "Yeni siparişler birazdan gelecek...", 30, UIFactory.TextDark);
                t.gameObject.AddComponent<LayoutElement>().preferredHeight = 120;
                t.rectTransform.sizeDelta = new Vector2(0, 120);
            }
            foreach (var o in orders.ToArray())
            {
                var order = o;
                var item = GameDatabase.Instance.GetItem(o.itemId);
                var row = UIFactory.Panel(ordersContent, "Order", UIFactory.CreamDark);
                row.rectTransform.sizeDelta = new Vector2(0, 120);
                var icon = UIFactory.Icon(row.transform, "Icon", item ? item.icon : null);
                icon.rectTransform.Fixed(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(100, 100));
                int have = InventoryManager.Instance.Count(item);
                var txt = UIFactory.Label(row.transform, "Text",
                    $"{o.amount}x {(item ? item.displayName : o.itemId)} teslim et   <color=#7a5a3a>({have}/{o.amount})</color>\n<size=24>Ödül: {o.rewardCoins} coin • {o.rewardXp} XP</size>",
                    30, UIFactory.TextDark, TextAnchor.MiddleLeft);
                txt.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(130, 6), new Vector2(-330, -6));
                var deliver = UIFactory.Button(row.transform, "Deliver", "Teslim Et", UIFactory.Green, 26, () => OrderManager.Instance.Deliver(order));
                ((RectTransform)deliver.transform).Fixed(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-96, 0), new Vector2(200, 70));
                deliver.interactable = OrderManager.Instance.CanDeliver(o);
                var discard = UIFactory.Button(row.transform, "Discard", "Sil", UIFactory.Red, 24, () => OrderManager.Instance.Discard(order));
                ((RectTransform)discard.transform).Fixed(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-12, 0), new Vector2(72, 70));
            }
            var info = UIFactory.Label(ordersContent, "Info", $"Tamamlanan sipariş: {OrderManager.Instance.CompletedCount}", 24, UIFactory.TextDark);
            info.rectTransform.sizeDelta = new Vector2(0, 50);
        }

        public void OpenSettings()
        {
            Open(settingsWindow);
            soundButton.SetLabel(AudioListener.volume > 0.5f ? "Ses: Açık" : "Ses: Kapalı");
            _resetClicks = 0; resetButton.SetLabel("İlerlemeyi Sıfırla");
            settingsInfo.text = "Kontroller: Tıkla/dokun = yürü & etkileşim, WASD/Oklar = yürü, Tekerlek/2 parmak = zoom (serada).\n" +
                                $"Aktif oyun süresi: {Mathf.FloorToInt((GameClock.Instance ? GameClock.Instance.TotalActiveSeconds : 0) / 60f)} dk";
        }

        public void OpenExpansion(ExpansionData e)
        {
            _expansion = e;
            if (!Active(expansionWindow)) Open(expansionWindow);
            expansionTitle.text = e.displayName;
            ExpansionManager.Instance.CanUnlock(e, out var reason);
            expansionText.text = $"{e.description}\n\n<b>Gereksinimler:</b>\n{ExpansionManager.Instance.Requirements(e)}" +
                                 (string.IsNullOrEmpty(reason) ? "" : $"\n\n<color=#b04030>{reason}</color>");
            expansionUnlockButton.interactable = ExpansionManager.Instance.CanUnlock(e, out _);
        }

        public void OpenBuild()
        {
            Open(buildWindow);
            RefreshBuild();
        }

        void RefreshBuild()
        {
            UIFactory.Clear(buildContent);
            var db = GameDatabase.Instance;
            foreach (var e in db.expansions)
            {
                if (e == null) continue;
                var exp = e;
                bool open = ExpansionManager.Instance.IsUnlocked(e.id);
                var row = UIFactory.Panel(buildContent, "Exp_" + e.id, UIFactory.CreamDark);
                row.rectTransform.sizeDelta = new Vector2(0, 130);
                var txt = UIFactory.Label(row.transform, "Text",
                    $"{e.displayName}\n<size=24>{(open ? "<color=#3c8a2a>Açıldı</color>" : $"Seviye {e.requiredLevel} • {e.coinCost} coin")}</size>",
                    30, UIFactory.TextDark, TextAnchor.MiddleLeft);
                txt.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(24, 6), new Vector2(-250, -6));
                var b = UIFactory.Button(row.transform, "Open", open ? "Açık" : "İncele", open ? UIFactory.Gray : UIFactory.Green, 26,
                    () => OpenExpansion(exp));
                ((RectTransform)b.transform).Fixed(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 0), new Vector2(210, 74));
                b.interactable = !open;
            }
            foreach (var (name, lvl) in new[] { ("Tropikal Sera", 10), ("Yeni Sera Alanı", 15), ("Egzotik Sera", 20) })
            {
                var row = UIFactory.Panel(buildContent, "Future_" + name, UIFactory.Gray);
                row.rectTransform.sizeDelta = new Vector2(0, 100);
                var txt = UIFactory.Label(row.transform, "Text", $"{name}  <size=24>• Seviye {lvl} (MVP sonrası)</size>", 28, UIFactory.TextDark, TextAnchor.MiddleLeft);
                txt.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(24, 6), new Vector2(-24, -6));
            }
        }

        public void OpenCatalog()
        {
            Open(catalogWindow);
            UIFactory.Clear(catalogContent);
            int lvl = LevelManager.Instance.Level;
            foreach (var p in GameDatabase.Instance.plants)
            {
                if (p == null) continue;
                bool known = p.unlockLevel <= lvl;
                var row = UIFactory.Panel(catalogContent, "Plant_" + p.id, known ? UIFactory.CreamDark : UIFactory.Gray);
                row.rectTransform.sizeDelta = new Vector2(0, 130);
                var icon = UIFactory.Icon(row.transform, "Icon", p.matureSprite);
                icon.rectTransform.Fixed(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(110, 110));
                if (!known) icon.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);
                string light = p.lightPreference == LightPreference.Bright ? "Bol ışık" : p.lightPreference == LightPreference.Partial ? "Yarı gölge" : "Gölge";
                var txt = UIFactory.Label(row.transform, "Text", known
                        ? $"{p.displayName}\n<size=22>Büyüme {Mathf.RoundToInt(p.growingDuration)} sn • Su her {Mathf.RoundToInt(p.waterRequirementSeconds)} sn • {light}\nTohum {p.seedCost} • Satış {p.sellingPrice} coin • {p.xpOnHarvest} XP</size>"
                        : $"???\n<size=22>Seviye {p.unlockLevel}'de açılır</size>",
                    30, UIFactory.TextDark, TextAnchor.MiddleLeft);
                txt.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(140, 4), new Vector2(-16, -4));
            }
        }

        public void ShowScan(string text)
        {
            Open(scanWindow);
            scanText.text = text;
        }

        Image ItemCell(Transform parent, ItemData item, string title)
        {
            var cell = UIFactory.Panel(parent, "Cell_" + item.id, UIFactory.CreamDark);
            var icon = UIFactory.Icon(cell.transform, "Icon", item.icon);
            icon.rectTransform.Fixed(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -8), new Vector2(120, 110));
            var name = UIFactory.Label(cell.transform, "Name", title, 24, UIFactory.TextDark);
            name.rectTransform.Fixed(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -118), new Vector2(180, 56));
            return cell;
        }

        // ---------------------------------------------------------------- plant care

        public void OpenPlantActions(PlantController plant)
        {
            CloseAll();
            _plant = plant;
            plantPanel.SetActive(true);
            RefreshPlant();
        }

        void OnPlantChanged(string spotId)
        {
            if (_plant != null && _plant.spotId == spotId && plantPanel.activeSelf) RefreshPlantStatus();
        }

        void RefreshPlantStatus()
        {
            if (_plant == null) return;
            var s = _plant.State; var d = _plant.Data;
            if (s == null) return;
            if (d == null)
            {
                plantTitle.text = "Boş saksı";
                plantStatus.text = "Bir tohum seç ve ek.";
                plantIconImage.sprite = plantIcon;
                return;
            }
            var stage = PlantManager.StageOf(s, d);
            plantTitle.text = d.displayName;
            plantIconImage.sprite = d.matureSprite;
            string water = s.waterSeconds <= 0 ? "<color=#c0392b>KURU</color>" : $"%{Mathf.RoundToInt(100 * s.waterSeconds / d.waterRequirementSeconds)}";
            string extra = (s.hasPests ? " • <color=#c0392b>Zararlı!</color>" : "") +
                           (LevelManager.Instance.Level >= GameDatabase.Instance.economy.soilSystemLevel ? $" • Toprak %{Mathf.RoundToInt(s.soil * 100)}" : "");
            float remain = Mathf.Max(0f, d.growingDuration - s.growthSeconds);
            plantStatus.text = $"{PlantManager.StageName(stage)} %{Mathf.RoundToInt(PlantManager.Progress(s, d) * 100)}" +
                               (stage == GrowthStage.Ready ? "" : $" (~{Mathf.CeilToInt(remain)} sn)") +
                               $"\nSağlık {Mathf.RoundToInt(s.health)} • Su {water}{extra}";
        }

        void RefreshPlant()
        {
            if (_plant == null) return;
            RefreshPlantStatus();
            UIFactory.Clear(plantButtonsRow);
            UIFactory.Clear(seedRow);
            seedRow.gameObject.SetActive(false);
            var s = _plant.State; var d = _plant.Data;
            var pm = PlantManager.Instance;
            var db = GameDatabase.Instance;
            string id = _plant.spotId;

            if (d == null)
            {
                seedRow.gameObject.SetActive(true);
                bool any = false;
                foreach (var p in db.plants)
                {
                    if (p == null) continue;
                    int n = InventoryManager.Instance.Count(p.seedItem);
                    if (n <= 0) continue;
                    any = true;
                    var plant = p;
                    var b = UIFactory.Button(seedRow, "Seed_" + p.id, $"{p.displayName} x{n}", UIFactory.Green, 22, () =>
                    {
                        if (pm.Plant(id, plant)) { GameEvents.ShowToast($"{plant.displayName} ekildi. Sulamayı unutma!"); RefreshPlant(); }
                    });
                    b.gameObject.AddComponent<LayoutElement>().preferredWidth = 190;
                    if (p.unlockLevel > LevelManager.Instance.Level) b.interactable = false;
                }
                if (!any)
                {
                    var b = UIFactory.Button(seedRow, "GoShop", "Tohum yok – Mağazaya git", UIFactory.Orange, 24, () => OpenShop(ItemCategory.Seed));
                    b.gameObject.AddComponent<LayoutElement>().preferredWidth = 380;
                }
                AddAction("Tara", UIFactory.Blue, () => ShowScan(pm.Scan(id)));
                if (s != null && LevelManager.Instance.Level >= db.economy.soilSystemLevel && s.soil < 0.99f)
                    AddAction("Saksı Değiştir", UIFactory.Wood, () => { pm.Repot(id, db.GetItem("soil_bag"), FirstPot()); RefreshPlant(); });
                return;
            }

            var stage = PlantManager.StageOf(s, d);
            if (stage == GrowthStage.Ready) AddAction("Hasat", UIFactory.Green, () => { pm.Harvest(id); RefreshPlant(); });
            AddAction($"Sula ({db.economy.wateringCost})", UIFactory.Blue, () => { pm.Water(id); RefreshPlant(); });
            AddAction("Tara", UIFactory.Blue, () => ShowScan(pm.Scan(id)));
            if (s.hasPests) AddAction("İlaçla", UIFactory.Red, () => { pm.TreatPests(id, db.GetItem("tool_spray")); RefreshPlant(); });
            if (LevelManager.Instance.Level >= db.economy.soilSystemLevel && s.soil < 0.99f)
                AddAction("Saksı Değiştir", UIFactory.Wood, () => { pm.Repot(id, db.GetItem("soil_bag"), FirstPot()); RefreshPlant(); });
            if (stage != GrowthStage.Ready && InventoryManager.Instance.Has(db.GetItem("fertilizer")))
                AddAction("Gübrele", UIFactory.Orange, () => { pm.Fertilize(id, db.GetItem("fertilizer")); RefreshPlant(); });
        }

        static ItemData FirstPot()
        {
            foreach (var kv in InventoryManager.Instance.All()) if (kv.Key.category == ItemCategory.Pot) return kv.Key;
            return GameDatabase.Instance.GetItem("pot_terracotta");
        }

        void AddAction(string label, Color c, UnityEngine.Events.UnityAction a)
        {
            var b = UIFactory.Button(plantButtonsRow, "Act_" + label, label, c, 26, a);
            b.gameObject.AddComponent<LayoutElement>().preferredWidth = 190;
        }

        // ---------------------------------------------------------------- building (editor + fallback)

        [ContextMenu("Rebuild UI")]
        public void BuildUI()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            }
            UIFactory.RoundedSprite = roundedSprite;

            var canvasRt = UIFactory.Rect(transform, "Canvas");
            canvas = canvasRt.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;   // switched to Screen Space - Camera at runtime
            canvas.sortingOrder = 100;
            var scaler = canvasRt.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRt.gameObject.AddComponent<GraphicRaycaster>();
            var safe = UIFactory.Rect(canvasRt, "SafeArea").Stretch();
            safe.gameObject.AddComponent<SafeArea>();

            // The map HUD is aligned to the painted HUD on Map.png, so it uses the full camera view (no safe-area inset).
            var hud = UIFactory.Rect(canvasRt, "Hud").Stretch();
            hud.SetAsFirstSibling();
            BuildHud(hud);
            plantPanel = BuildPlantPanel(safe);

            var list = new List<Button>();
            shopWindow = BuildShop(safe, list);
            inventoryWindow = BuildInventory(safe, list);
            ordersWindow = BuildOrders(safe, list);
            settingsWindow = BuildSettings(safe, list);
            scanWindow = BuildScan(safe, list);
            expansionWindow = BuildExpansion(safe, list);
            buildWindow = BuildListWindow(safe, list, "BuildWindow", "İnşa & Genişleme", out buildContent);
            catalogWindow = BuildListWindow(safe, list, "CatalogWindow", "Bitki Kataloğu", out catalogContent);
            closeButtons = list.ToArray();

            var toast = UIFactory.Panel(safe, "Toast", new Color(0.25f, 0.16f, 0.09f, 0.85f), false);
            toast.rectTransform.Fixed(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(1000, 76));
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            toastText = UIFactory.Label(toast.transform, "Text", "", 30, Color.white);
            toastText.rectTransform.Stretch(8);
        }

        // Map.png is 1672x941 and fills the 1920x1080 reference canvas: map pixel -> canvas unit.
        const float MapToCanvas = 1920f / 1672f;

        static RectTransform AtMap(RectTransform rt, float x, float y, float w, float h) =>
            rt.Fixed(new Vector2(0, 1), new Vector2(0, 1), new Vector2(x * MapToCanvas, -y * MapToCanvas), new Vector2(w * MapToCanvas, h * MapToCanvas));

        Image HudImage(RectTransform root, string name, Sprite sprite, float x, float y, float w, float h, bool raycast = false)
        {
            var img = UIFactory.Icon(root, name, sprite);
            img.preserveAspect = false;
            img.raycastTarget = raycast;
            AtMap(img.rectTransform, x, y, w, h);
            return img;
        }

        Button HudButton(RectTransform root, string name, Sprite sprite, float x, float y, float w, float h)
        {
            var img = HudImage(root, name, sprite, x, y, w, h, true);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = new Color(1f, 0.97f, 0.9f); colors.pressedColor = new Color(0.82f, 0.78f, 0.72f);
            b.colors = colors;
            return b;
        }

        Button HotSpot(RectTransform root, string name, float x, float y, float w, float h)
        {
            var img = UIFactory.Panel(root, name, new Color(1, 1, 1, 0), true);
            img.sprite = null;
            AtMap(img.rectTransform, x, y, w, h);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            return b;
        }

        Text HudText(RectTransform root, string name, string text, int size, Color color, TextAnchor align, float x, float y, float w, float h, bool outline)
        {
            var t = UIFactory.Label(root, name, text, size, color, align);
            t.raycastTarget = false;
            AtMap(t.rectTransform, x, y, w, h);
            if (outline)
            {
                var o = t.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.33f, 0.2f, 0.1f, 0.9f);
                o.effectDistance = new Vector2(1.5f, -1.5f);
            }
            return t;
        }

        void BuildHud(RectTransform root)
        {
            // Every rectangle below is the position of that element on Map.png (pixels), so the live HUD covers the painted one.
            HudImage(root, "PlayerPanel", hudPlayerPanel, 19, 13, 272, 91);
            levelText = HudText(root, "Level", "Lv. 1", 27, UIFactory.TextDark, TextAnchor.MiddleLeft, 114, 24, 150, 36, false);
            var track = UIFactory.Panel(root, "XpTrack", new Color(0.36f, 0.24f, 0.15f), false);
            AtMap(track.rectTransform, 113, 60, 172, 20);
            xpFill = HudImage(root, "XpFill", hudXpFill, 112, 59, 174, 22);
            xpFill.type = Image.Type.Filled; xpFill.fillMethod = Image.FillMethod.Horizontal; xpFill.fillAmount = 0f;
            xpText = HudText(root, "XpText", "0/30 XP", 15, Color.white, TextAnchor.MiddleCenter, 112, 59, 174, 22, true);

            HudImage(root, "CoinPill", hudCoinPill, 1205, 17, 192, 48);
            coinsText = HudText(root, "Coins", "0", 27, Color.white, TextAnchor.MiddleRight, 1250, 22, 100, 40, true);
            coinPlusButton = HotSpot(root, "CoinPlus", 1352, 19, 44, 44);
            HudImage(root, "GemPill", hudGemPill, 1412, 19, 175, 45);
            gemsText = HudText(root, "Gems", "0", 27, Color.white, TextAnchor.MiddleRight, 1462, 21, 84, 40, true);
            gemPlusButton = HotSpot(root, "GemPlus", 1544, 19, 44, 44);
            settingsButton = HudButton(root, "Settings", hudSettings, 1601, 16, 55, 55);

            ordersButton = HudButton(root, "OrdersBtn", hudOrders, 22, 126, 80, 78);
            plantsButton = HudButton(root, "PlantsBtn", hudPlants, 22, 211, 74, 72);
            shopButton = HudButton(root, "ShopBtn", hudShop, 22, 290, 74, 72);
            inventoryButton = HudButton(root, "BagBtn", hudBag, 1361, 824, 89, 91);
            buildButton = HudButton(root, "BuildBtn", hudBuild, 1463, 826, 87, 88);
            catalogButton = HudButton(root, "CatalogBtn", hudCatalog, 1562, 827, 87, 87);
        }

        GameObject BuildListWindow(RectTransform root, List<Button> closes, string name, string title, out RectTransform content)
        {
            var body = UIFactory.Window(root, name, title, new Vector2(1200, 800), out _, out var close);
            closes.Add(close);
            content = UIFactory.Scroll(body, "List");
            content.parent.parent.GetComponent<RectTransform>().Stretch();
            return FindWindow(body);
        }

        GameObject BuildShop(RectTransform root, List<Button> closes)
        {
            var body = UIFactory.Window(root, "ShopWindow", "Mağaza", new Vector2(1400, 860), out _, out var close);
            closes.Add(close);
            shopTabs = Row(body, "Tabs", 0.88f, 1f);
            shopContent = UIFactory.Scroll(body, "Grid", new Vector2(200, 260));
            shopContent.parent.parent.GetComponent<RectTransform>().Anchor(Vector2.zero, new Vector2(1, 0.86f), Vector2.zero, Vector2.zero);
            return FindWindow(body);
        }

        GameObject BuildInventory(RectTransform root, List<Button> closes)
        {
            var body = UIFactory.Window(root, "InventoryWindow", "Envanter", new Vector2(1400, 860), out _, out var close);
            closes.Add(close);
            inventoryTabs = Row(body, "Tabs", 0.88f, 1f);
            inventoryCapacityText = UIFactory.Label(body, "Capacity", "Depo", 26, UIFactory.TextDark, TextAnchor.MiddleRight);
            inventoryCapacityText.rectTransform.Anchor(new Vector2(0.7f, 0.88f), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            ((RectTransform)inventoryTabs).anchorMax = new Vector2(0.7f, 1f);
            inventoryContent = UIFactory.Scroll(body, "Grid", new Vector2(200, 260));
            inventoryContent.parent.parent.GetComponent<RectTransform>().Anchor(Vector2.zero, new Vector2(1, 0.86f), Vector2.zero, Vector2.zero);
            return FindWindow(body);
        }

        GameObject BuildOrders(RectTransform root, List<Button> closes)
        {
            var body = UIFactory.Window(root, "OrdersWindow", "Siparişler", new Vector2(1200, 800), out _, out var close);
            closes.Add(close);
            ordersContent = UIFactory.Scroll(body, "List");
            ordersContent.parent.parent.GetComponent<RectTransform>().Stretch();
            return FindWindow(body);
        }

        GameObject BuildSettings(RectTransform root, List<Button> closes)
        {
            var body = UIFactory.Window(root, "SettingsWindow", "Ayarlar", new Vector2(900, 700), out _, out var close);
            closes.Add(close);
            var col = UIFactory.Rect(body, "Column").Stretch();
            var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 16; v.childControlHeight = false; v.childControlWidth = true; v.childForceExpandHeight = false;
            v.padding = new RectOffset(60, 60, 20, 20);
            soundButton = UIFactory.Button(col, "Sound", "Ses: Açık", UIFactory.Blue, 30);
            saveButton = UIFactory.Button(col, "Save", "Kaydet", UIFactory.Green, 30);
            resetButton = UIFactory.Button(col, "Reset", "İlerlemeyi Sıfırla", UIFactory.Red, 30);
            quitButton = UIFactory.Button(col, "Quit", "Oyundan Çık", UIFactory.WoodDark, 30);
            foreach (var b in new[] { soundButton, saveButton, resetButton, quitButton }) ((RectTransform)b.transform).sizeDelta = new Vector2(0, 80);
            settingsInfo = UIFactory.Label(col, "Info", "", 24, UIFactory.TextDark);
            settingsInfo.rectTransform.sizeDelta = new Vector2(0, 140);
            return FindWindow(body);
        }

        GameObject BuildScan(RectTransform root, List<Button> closes)
        {
            var body = UIFactory.Window(root, "ScanWindow", "Bitki Tarama", new Vector2(900, 560), out _, out var close);
            closes.Add(close);
            scanText = UIFactory.Label(body, "Text", "", 30, UIFactory.TextDark, TextAnchor.UpperLeft, FontStyle.Normal);
            scanText.rectTransform.Stretch(20);
            return FindWindow(body);
        }

        GameObject BuildExpansion(RectTransform root, List<Button> closes)
        {
            var body = UIFactory.Window(root, "ExpansionWindow", "Genişleme", new Vector2(900, 620), out var title, out var close);
            closes.Add(close);
            expansionTitle = title;
            expansionText = UIFactory.Label(body, "Text", "", 28, UIFactory.TextDark, TextAnchor.UpperLeft, FontStyle.Normal);
            expansionText.rectTransform.Anchor(new Vector2(0, 0.2f), Vector2.one, new Vector2(20, 0), new Vector2(-20, -20));
            expansionUnlockButton = UIFactory.Button(body, "Unlock", "Alanı Aç", UIFactory.Green, 32);
            ((RectTransform)expansionUnlockButton.transform).Fixed(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(320, 84));
            return FindWindow(body);
        }

        GameObject BuildPlantPanel(RectTransform root)
        {
            var panel = UIFactory.Panel(root, "PlantPanel", UIFactory.Wood);
            panel.rectTransform.Fixed(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-60, 20), new Vector2(1160, 300));
            var inner = UIFactory.Panel(panel.transform, "Inner", UIFactory.Cream);
            inner.rectTransform.Stretch(8);
            plantIconImage = UIFactory.Icon(inner.transform, "Icon", plantIcon);
            plantIconImage.rectTransform.Fixed(new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -10), new Vector2(120, 120));
            plantTitle = UIFactory.Label(inner.transform, "Title", "Bitki", 36, UIFactory.TextDark, TextAnchor.MiddleLeft);
            plantTitle.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(145, -56), new Vector2(-90, -6));
            plantStatus = UIFactory.Label(inner.transform, "Status", "", 26, UIFactory.TextDark, TextAnchor.UpperLeft, FontStyle.Normal);
            plantStatus.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(145, -136), new Vector2(-90, -58));
            var close = UIFactory.Button(inner.transform, "Close", "X", UIFactory.Red, 30, null);
            ((RectTransform)close.transform).Fixed(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -8), new Vector2(64, 64));
            close.gameObject.AddComponent<ClosePlantPanel>();
            seedRow = Row(inner.rectTransform, "Seeds", 0.33f, 0.53f);
            plantButtonsRow = Row(inner.rectTransform, "Actions", 0.03f, 0.31f);
            return panel.gameObject;
        }

        static RectTransform Row(RectTransform parent, string name, float yMin, float yMax)
        {
            var row = UIFactory.Rect(parent, name).Anchor(new Vector2(0, yMin), new Vector2(1, yMax), new Vector2(10, 0), new Vector2(-10, 0));
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10; h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            return row;
        }

        static GameObject FindWindow(RectTransform body)
        {
            // Body -> Inner -> Frame -> Dim (window root)
            return body.parent.parent.parent.gameObject;
        }
    }
}
