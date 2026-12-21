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
        [Tooltip("Working copies cut from the provided UI sheet Arayuz.png (Assets/Art/UI/Windows).")]
        public Sprite uiBody, uiShopHeader, uiInventoryHeader, uiOrdersHeader, uiTab, uiTabActive, uiCell, uiRow,
                      uiSlot, uiSlotSelected, uiBuy, uiDeliver, uiCheck, uiTrash, uiRewardPill, uiCoinSmall;
        public Sprite[] uiInvTabs = new Sprite[0];

        [Header("Built hierarchy (auto)")]
        public Canvas canvas;
        public Text levelText, xpText, coinsText, gemsText, toastText;
        public Image xpFill, expansionArt;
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
            Active(scanWindow) || Active(expansionWindow) || Active(buildWindow) || Active(catalogWindow) ||
            DialogueUI.IsOpen;

        static bool Active(GameObject g) => g != null && g.activeSelf;

        int _shopTab;   // 0 Tümü, 1 Tohum, 2 Araçlar, 3 Malzemeler, 4 Dekorasyon, 5 Mekanlar
        int _invTab;    // 0 Bitkiler, 1 Araçlar, 2 Malzemeler, 3 Mobilya/Dekor, 4 Özel (sahip olunan mekanlar)
        readonly List<(Image img, Text text)> _shopTabViews = new List<(Image, Text)>();
        readonly List<Image> _invTabViews = new List<Image>();
        PlantController _plant;
        ExpansionData _expansion;
        float _toastTimer;
        int _resetClicks;
        readonly Queue<string> _toasts = new Queue<string>();

        // ---------------------------------------------------------------- lifecycle

        void Awake()
        {
            Instance = this;
            ApplySkin();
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
            canvas.sortingLayerName = BotanicalGarden.Core.SortingLayers.UI;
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
            _shopTabViews.Clear(); _invTabViews.Clear();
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
            BuildShopTabs();
            BuildInventoryTabs();
        }

        void ApplySkin()
        {
            UIFactory.RoundedSprite = uiTab ? uiTab : roundedSprite;
            UIFactory.SkinBody = uiBody; UIFactory.SkinShopHeader = uiShopHeader; UIFactory.SkinInventoryHeader = uiInventoryHeader;
            UIFactory.SkinOrdersHeader = uiOrdersHeader; UIFactory.SkinTab = uiTab; UIFactory.SkinTabActive = uiTabActive;
            if (uiOrdersHeader == null) UIFactory.SkinBody = null;   // incomplete skin -> plain widgets
        }

        static readonly string[] ShopTabNames = { "Tümü", "Tohumlar", "Araçlar", "Malzemeler", "Mobilya", "Mekanlar" };

        void BuildShopTabs()
        {
            UIFactory.Clear(shopTabs);
            for (int i = 0; i < ShopTabNames.Length; i++)
            {
                int idx = i;
                var img = UIFactory.Skinned(shopTabs, "Tab_" + ShopTabNames[i], uiTab, 0.8f, true);
                var b = img.gameObject.AddComponent<Button>();
                b.targetGraphic = img;
                b.onClick.AddListener(() => { _shopTab = idx; RefreshShop(); });
                var t = UIFactory.Label(img.transform, "Label", ShopTabNames[i], 26, UIFactory.TextDark);
                t.rectTransform.Stretch(4);
                img.gameObject.AddComponent<LayoutElement>().preferredWidth = 170;
                _shopTabViews.Add((img, t));
            }
        }

        void BuildInventoryTabs()
        {
            UIFactory.Clear(inventoryTabs);
            string[] fallback = { "Bitkiler", "Araçlar", "Malzemeler", "Mobilya", "Özel" };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                Image img;
                if (uiInvTabs != null && i < uiInvTabs.Length && uiInvTabs[i])
                {
                    img = UIFactory.Icon(inventoryTabs, "Tab_" + fallback[i], uiInvTabs[i]);   // painted icon + label
                    img.raycastTarget = true;
                }
                else
                {
                    img = UIFactory.Skinned(inventoryTabs, "Tab_" + fallback[i], uiTab, 0.8f, true);
                    UIFactory.Label(img.transform, "Label", fallback[i], 26, UIFactory.TextDark).rectTransform.Stretch(4);
                }
                var b = img.gameObject.AddComponent<Button>();
                b.targetGraphic = img;
                b.onClick.AddListener(() => { _invTab = idx; RefreshInventory(); });
                img.gameObject.AddComponent<LayoutElement>().preferredWidth = 200;
                _invTabViews.Add(img);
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
            // a newer level-up message replaces older queued ones (several XP gains in a row)
            if (msg.StartsWith("Seviye") && _toasts.Count > 0)
            {
                var keep = new Queue<string>();
                foreach (var t in _toasts) if (!t.StartsWith("Seviye")) keep.Enqueue(t);
                _toasts.Clear();
                foreach (var t in keep) _toasts.Enqueue(t);
            }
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
            _shopTab = !filter.HasValue ? 0 : filter == ItemCategory.Seed ? 1 : filter == ItemCategory.Tool ? 2
                     : filter == ItemCategory.Decoration || filter == ItemCategory.Furniture ? 4 : 3;
            Open(shopWindow);
            RefreshShop();
        }

        public void OpenPlaces() { _shopTab = 5; Open(shopWindow); RefreshShop(); }

        static bool InShopTab(ItemData it, int tab)
        {
            switch (tab)
            {
                case 1: return it.category == ItemCategory.Seed;
                case 2: return it.category == ItemCategory.Tool;
                case 3: return it.category == ItemCategory.Supply || it.category == ItemCategory.Pot || it.category == ItemCategory.Material;
                case 4: return it.category == ItemCategory.Decoration || it.category == ItemCategory.Furniture;
                default: return true;
            }
        }

        void RefreshShop()
        {
            for (int i = 0; i < _shopTabViews.Count; i++)
            {
                bool on = i == _shopTab;
                if (uiTabActive) _shopTabViews[i].img.sprite = on ? uiTabActive : uiTab;
                _shopTabViews[i].text.color = on ? Color.white : UIFactory.TextDark;
            }
            UIFactory.Clear(shopContent);
            if (_shopTab == 5) { RefreshPlacesInShop(); return; }
            int lvl = LevelManager.Instance.Level;
            // unlocked first, then by level and price
            var list = new List<ItemData>();
            foreach (var item in ShopManager.Instance.Catalog(null)) if (InShopTab(item, _shopTab)) list.Add(item);
            list.Sort((a, b) =>
            {
                bool ua = a.unlockLevel <= lvl, ub = b.unlockLevel <= lvl;
                if (ua != ub) return ua ? -1 : 1;
                int c = a.unlockLevel.CompareTo(b.unlockLevel);
                return c != 0 ? c : a.buyPrice.CompareTo(b.buyPrice);
            });
            foreach (var item in list)
            {
                var it = item;
                bool unlocked = ShopManager.Instance.IsUnlocked(it);
                bool owned = it.isTool && InventoryManager.Instance.Has(it);
                var cell = ItemCell(shopContent, it, it.displayName, it.icon);
                PriceRow(cell.transform, it.buyPrice);
                var b = BuyButton(cell.transform, () => ShopManager.Instance.Buy(it));
                b.interactable = unlocked && !owned;
                if (owned) Badge(cell.transform, "Sende");
                if (!unlocked) { Locked(cell); LevelTag(cell.transform, it.unlockLevel); }
            }
        }

        void RefreshPlacesInShop()
        {
            foreach (var e in GameDatabase.Instance.expansions)
            {
                if (e == null) continue;
                var exp = e;
                bool own = ExpansionManager.Instance.IsUnlocked(e.id);
                bool lvlOk = LevelManager.Instance.Level >= e.requiredLevel;
                var cell = ItemCell(shopContent, null, e.displayName, e.art, "Place_" + e.id);
                if (own)
                {
                    OwnedBadge(cell.transform);
                    continue;
                }
                PriceRow(cell.transform, e.coinCost);
                var b = BuyButton(cell.transform, () =>
                {
                    if (ExpansionManager.Instance.CanUnlock(exp, out _)) { ExpansionManager.Instance.TryUnlock(exp); RefreshShop(); }
                    else OpenExpansion(exp);   // shows what is missing (coins, materials)
                });
                b.interactable = lvlOk;
                if (!lvlOk)
                {
                    Locked(cell);
                    LevelTag(cell.transform, e.requiredLevel);
                }
            }
        }

        public void OpenInventory()
        {
            _invTab = 0;
            Open(inventoryWindow);
            RefreshInventory();
        }

        static bool InInventoryTab(ItemData it, int tab)
        {
            switch (tab)
            {
                case 0: return it.category == ItemCategory.Product;
                case 1: return it.category == ItemCategory.Tool;
                case 2: return it.category == ItemCategory.Seed || it.category == ItemCategory.Supply || it.category == ItemCategory.Pot || it.category == ItemCategory.Material;
                case 3: return it.category == ItemCategory.Decoration || it.category == ItemCategory.Furniture;
                default: return false;
            }
        }

        void RefreshInventory()
        {
            for (int i = 0; i < _invTabViews.Count; i++)
                _invTabViews[i].color = i == _invTab ? Color.white : new Color(0.82f, 0.78f, 0.72f, 1f);
            UIFactory.Clear(inventoryContent);
            inventoryCapacityText.text = $"Depo: {InventoryManager.Instance.UsedCapacity}/{InventoryManager.Instance.Capacity}" +
                                         (_invTab == 3 ? $"   •   Sera: {World.PlacementSystem.Used}/{World.PlacementSystem.Capacity}" : "");
            if (_invTab == 4)
            {
                foreach (var e in GameDatabase.Instance.expansions)
                    if (e != null && ExpansionManager.Instance.IsUnlocked(e.id))
                        ItemCell(inventoryContent, null, e.displayName, e.art, "Place_" + e.id);
                return;
            }
            foreach (var kv in InventoryManager.Instance.All())
            {
                var it = kv.Key;
                if (!InInventoryTab(it, _invTab)) continue;
                var cell = ItemCell(inventoryContent, it, it.displayName, it.icon);
                var count = UIFactory.Label(cell.transform, "Count", it.isTool ? "" : $"x{kv.Value}", 30, UIFactory.TextDark, TextAnchor.MiddleRight);
                count.rectTransform.Fixed(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16, 58), new Vector2(120, 34));
                if (it is PlaceableData placeable)
                {
                    // Yerleştirme modunu başlatır (sadece serada).
                    var b = UIFactory.Button(cell.transform, "Place", "Yerleştir", UIFactory.Green, 24, () =>
                    {
                        if (World.PlacementSystem.Instance == null) { GameEvents.ShowToast("Mobilyaları seranın içinde yerleştirebilirsin."); return; }
                        World.PlacementSystem.Instance.BeginPlace(placeable);
                    });
                    ((RectTransform)b.transform).Fixed(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 8), new Vector2(150, 46));
                }
                if (it.category == ItemCategory.Product)
                {
                    int quick = Mathf.Max(1, Mathf.RoundToInt(it.sellPrice * 0.7f));
                    var b = UIFactory.Button(cell.transform, "Sell", $"Sat {quick}", UIFactory.Orange, 24, () => ShopManager.Instance.QuickSell(it));
                    if (uiTabActive) { var bi = b.GetComponent<Image>(); bi.sprite = uiTabActive; bi.color = Color.white; }
                    ((RectTransform)b.transform).Fixed(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 8), new Vector2(150, 46));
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
                t.rectTransform.sizeDelta = new Vector2(0, 120);
            }
            foreach (var o in orders.ToArray())
            {
                var order = o;
                var item = GameDatabase.Instance.GetItem(o.itemId);
                var row = UIFactory.Skinned(ordersContent, "Order", uiRow, 0.8f);
                if (!uiRow) row.color = UIFactory.CreamDark;
                row.rectTransform.sizeDelta = new Vector2(0, 130);
                var icon = UIFactory.Icon(row.transform, "Icon", item ? item.icon : null);
                icon.rectTransform.Fixed(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(110, 110));
                int have = InventoryManager.Instance.Count(item);
                var txt = UIFactory.Label(row.transform, "Text",
                    $"{(item ? item.displayName : o.itemId)}\n<size=26>{Mathf.Min(have, o.amount)}/{o.amount}  •  {o.rewardXp} XP</size>",
                    32, UIFactory.TextDark, TextAnchor.MiddleLeft);
                txt.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(150, 6), new Vector2(-440, -6));

                var pill = UIFactory.Icon(row.transform, "Reward", uiRewardPill);
                pill.rectTransform.Fixed(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-110, 0), new Vector2(200, 70));
                pill.preserveAspect = false;
                var val = UIFactory.Label(pill.transform, "Value", o.rewardCoins.ToString("N0"), 30, UIFactory.TextDark, TextAnchor.MiddleRight);
                val.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(70, 0), new Vector2(-16, 0));

                bool can = OrderManager.Instance.CanDeliver(o);
                var deliver = UIFactory.SpriteButton(row.transform, "Deliver", uiCheck, () => OrderManager.Instance.Deliver(order));
                ((RectTransform)deliver.transform).Fixed(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-325, 0), new Vector2(80, 76));
                deliver.interactable = can;
                var discard = UIFactory.SpriteButton(row.transform, "Discard", uiTrash, () => OrderManager.Instance.Discard(order));
                ((RectTransform)discard.transform).Fixed(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(76, 76));
            }
            var info = UIFactory.Label(ordersContent, "Info", $"Tamamlanan sipariş: {OrderManager.Instance.CompletedCount}", 24, UIFactory.TextDark);
            info.rectTransform.sizeDelta = new Vector2(0, 50);
        }

        public void OpenSettings()
        {
            Open(settingsWindow);
            soundButton.SetLabel(AudioListener.volume > 0.5f ? "Ses: Açık" : "Ses: Kapalı");
            _resetClicks = 0; resetButton.SetLabel("İlerlemeyi Sıfırla");
            settingsInfo.text = "Kontroller: Tıkla/dokun = yürü & etkileşim, WASD/Oklar = yürü, Tekerlek/2 parmak = yakınlaş-uzaklaş, sürükle = haritayı kaydır.\n" +
                                $"Aktif oyun süresi: {Mathf.FloorToInt((GameClock.Instance ? GameClock.Instance.TotalActiveSeconds : 0) / 60f)} dk";
        }

        public void OpenExpansion(ExpansionData e)
        {
            _expansion = e;
            if (!Active(expansionWindow)) Open(expansionWindow);
            expansionTitle.text = e.displayName;
            if (expansionArt) { expansionArt.sprite = e.art; expansionArt.enabled = e.art != null; }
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
                var row = UIFactory.Skinned(buildContent, "Exp_" + e.id, uiRow, 0.8f);
                if (!uiRow) row.color = UIFactory.CreamDark;
                row.rectTransform.sizeDelta = new Vector2(0, 140);
                var art = UIFactory.Icon(row.transform, "Art", e.art);
                art.rectTransform.Fixed(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(170, 120));
                bool lvlOk = LevelManager.Instance.Level >= e.requiredLevel;
                if (!lvlOk && !open) art.color = new Color(0.62f, 0.6f, 0.56f, 1f);
                var txt = UIFactory.Label(row.transform, "Text",
                    $"{e.displayName}\n<size=24>{(open ? "<color=#3c8a2a>Sahipsin</color>" : $"Seviye {e.requiredLevel} • {e.coinCost} coin")}</size>",
                    30, UIFactory.TextDark, TextAnchor.MiddleLeft);
                txt.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(205, 6), new Vector2(-250, -6));
                var b = UIFactory.Button(row.transform, "Open", open ? "Açık" : "İncele", open ? UIFactory.Gray : UIFactory.Green, 26,
                    () => OpenExpansion(exp));
                ((RectTransform)b.transform).Fixed(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(200, 70));
                b.interactable = !open;
            }
        }

        public void OpenCatalog()
        {
            Open(catalogWindow);
            UIFactory.Clear(catalogContent);
            int lvl = LevelManager.Instance.Level;
            var plants = new List<PlantData>();
            foreach (var p0 in GameDatabase.Instance.plants) if (p0 != null) plants.Add(p0);
            plants.Sort((a, b) => a.unlockLevel != b.unlockLevel ? a.unlockLevel.CompareTo(b.unlockLevel) : a.seedCost.CompareTo(b.seedCost));
            foreach (var p in plants)
            {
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

        Image ItemCell(Transform parent, ItemData item, string title, Sprite iconSprite, string name = null)
        {
            var cell = UIFactory.Skinned(parent, name ?? ("Cell_" + (item ? item.id : "x")), uiCell, 0.9f);
            if (!uiCell) cell.color = UIFactory.CreamDark;
            var icon = UIFactory.Icon(cell.transform, "Icon", iconSprite);
            icon.rectTransform.Fixed(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(150, 100));
            // seed packets share a few bag sprites: show which plant it is with a small badge
            if (item && item.category == ItemCategory.Seed && item.plant && item.plant.matureSprite)
            {
                var plant = UIFactory.Icon(cell.transform, "PlantBadge", item.plant.matureSprite);
                plant.rectTransform.Fixed(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(52, -62), new Vector2(62, 62));
            }
            var label = UIFactory.Label(cell.transform, "Name", title, 22, UIFactory.TextDark);
            label.rectTransform.Fixed(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -112), new Vector2(196, 34));
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 14; label.resizeTextMaxSize = 22;
            return cell;
        }

        void PriceRow(Transform cell, int price)
        {
            var row = UIFactory.Rect(cell, "Price").Fixed(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 58), new Vector2(180, 34));
            var coin = UIFactory.Icon(row, "Coin", uiCoinSmall ? uiCoinSmall : coinIcon);
            coin.rectTransform.Fixed(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(34, 34));
            var t = UIFactory.Label(row, "Value", price.ToString("N0"), 28, UIFactory.TextDark, TextAnchor.MiddleLeft);
            t.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(66, 0), Vector2.zero);
        }

        Button BuyButton(Transform cell, UnityEngine.Events.UnityAction onClick)
        {
            Button b;
            if (uiBuy) b = UIFactory.SpriteButton(cell, "Buy", uiBuy, onClick);   // painted "Satın Al"
            else b = UIFactory.Button(cell, "Buy", "Satın Al", UIFactory.Green, 24, onClick);
            ((RectTransform)b.transform).Fixed(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 6), new Vector2(166, 50));
            return b;
        }

        static void Badge(Transform cell, string text)
        {
            var t = UIFactory.Label(cell, "Badge", text, 22, new Color(0.25f, 0.55f, 0.2f));
            t.rectTransform.Fixed(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10, -8), new Vector2(110, 30));
        }

        static void LevelTag(Transform cell, int level)
        {
            // drawn over the darkened picture, so it never collides with the name line
            var t = UIFactory.Label(cell, "LevelTag", $"Seviye {level}", 28, Color.white);
            t.rectTransform.Fixed(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -44), new Vector2(190, 40));
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.35f, 0.18f, 0.08f, 1f); o.effectDistance = new Vector2(2, -2);
        }

        void OwnedBadge(Transform cell)
        {
            var pill = UIFactory.Icon(cell, "Owned", uiCheck);
            pill.rectTransform.Fixed(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-50, 22), new Vector2(54, 54));
            if (!uiCheck) pill.enabled = false;
            var t = UIFactory.Label(cell, "Badge", "Sahipsin", 26, new Color(0.22f, 0.5f, 0.18f), TextAnchor.MiddleLeft);
            t.rectTransform.Fixed(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(34, 22), new Vector2(120, 40));
        }

        static void Locked(Image cell)
        {
            cell.color = new Color(0.75f, 0.72f, 0.68f, 1f);
            var icon = cell.transform.Find("Icon")?.GetComponent<Image>();
            if (icon) icon.color = new Color(0.35f, 0.33f, 0.3f, 0.85f);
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

            seedRow.anchorMax = new Vector2(d == null ? 0.66f : 1f, seedRow.anchorMax.y);
            plantButtonsRow.anchorMin = new Vector2(d == null ? 0.66f : 0f, plantButtonsRow.anchorMin.y);
            if (d == null)
            {
                seedRow.gameObject.SetActive(true);
                bool any = false;
                int shown = 0;
                foreach (var p in db.plants)
                {
                    if (p == null) continue;
                    int n = InventoryManager.Instance.Count(p.seedItem);
                    if (n <= 0 || shown >= 5) continue;
                    shown++;
                    any = true;
                    var plant = p;
                    var b = SlotButton(seedRow, "Seed_" + p.id, p.matureSprite, $"{p.displayName} x{n}", () =>
                    {
                        if (pm.Plant(id, plant)) { GameEvents.ShowToast($"{plant.displayName} ekildi. Sulamayı unutma!"); RefreshPlant(); }
                    });
                    if (p.unlockLevel > LevelManager.Instance.Level) b.interactable = false;
                }
                if (!any)
                {
                    SlotButton(seedRow, "GoShop", T(2, 4), "Tohum al", () => OpenShop(ItemCategory.Seed));
                }
                AddAction("Tara", T(4, 0), () => ShowScan(pm.Scan(id)));
                if (s != null && LevelManager.Instance.Level >= db.economy.soilSystemLevel && s.soil < 0.99f)
                    AddAction("Saksı Değiştir", T(0, 6), () => { pm.Repot(id, db.GetItem("soil_bag"), FirstPot()); RefreshPlant(); });
                AddMoveAction();
                return;
            }

            AddMoveAction();
            var stage = PlantManager.StageOf(s, d);
            // Action icons come from Tools.png: basket, watering can, magnifier, spray, trowel, fertilizer
            if (stage == GrowthStage.Ready) AddAction("Hasat", T(4, 6), () => { pm.Harvest(id); RefreshPlant(); }, true);
            AddAction($"Sula ({db.economy.wateringCost})", T(0, 0), () => { pm.Water(id); RefreshPlant(); }, stage != GrowthStage.Ready && s.waterSeconds <= 0f);
            AddAction("Tara", T(4, 0), () => ShowScan(pm.Scan(id)));
            if (s.hasPests) AddAction("İlaçla", T(0, 2), () => { pm.TreatPests(id, db.GetItem("tool_spray")); RefreshPlant(); }, true);
            if (LevelManager.Instance.Level >= db.economy.soilSystemLevel && s.soil < 0.99f)
                AddAction("Saksı Değiştir", T(0, 6), () => { pm.Repot(id, db.GetItem("soil_bag"), FirstPot()); RefreshPlant(); });
            if (stage != GrowthStage.Ready && InventoryManager.Instance.Has(db.GetItem("fertilizer")))
                AddAction("Gübrele", T(3, 5), () => { pm.Fertilize(id, db.GetItem("fertilizer")); RefreshPlant(); });
        }

        /// <summary>Saksı / raf yerleştirilmiş bir objeyse: "Taşı" (yerleştirme moduna geçer).</summary>
        void AddMoveAction()
        {
            var placed = _plant ? _plant.GetComponentInParent<World.PlacedObject>() : null;
            if (placed == null || World.PlacementSystem.Instance == null) return;
            AddAction("Taşı", T(1, 1), () => { CloseContextPanels(); World.PlacementSystem.Instance.BeginMove(placed); });
        }

        static ItemData FirstPot()
        {
            foreach (var kv in InventoryManager.Instance.All()) if (kv.Key.category == ItemCategory.Pot) return kv.Key;
            return GameDatabase.Instance.GetItem("pot_terracotta");
        }

        [Tooltip("Tools.png sub-sprites in row-major order (7 per row), for action icons.")]
        public Sprite[] toolIcons = new Sprite[0];

        Sprite T(int r, int c)
        {
            int i = r * 7 + c;
            return toolIcons != null && i < toolIcons.Length ? toolIcons[i] : null;
        }

        void AddAction(string label, Sprite icon, UnityEngine.Events.UnityAction a, bool highlight = false)
            => SlotButton(plantButtonsRow, "Act_" + label, icon, label, a, highlight);

        /// <summary>Tool slot from the UI sheet's quick bar: painted slot, tool icon, label under it.</summary>
        Button SlotButton(RectTransform row, string name, Sprite icon, string label, UnityEngine.Events.UnityAction a, bool highlight = false)
        {
            var root = UIFactory.Rect(row, name);
            root.gameObject.AddComponent<LayoutElement>().preferredWidth = 150;
            var slot = UIFactory.Icon(root, "Slot", highlight && uiSlotSelected ? uiSlotSelected : uiSlot);
            slot.raycastTarget = true;
            if (!slot.sprite) { slot.sprite = UIFactory.RoundedSprite; slot.type = Image.Type.Sliced; slot.color = UIFactory.CreamDark; }
            slot.rectTransform.Anchor(new Vector2(0.5f, 0.3f), new Vector2(0.5f, 1f), new Vector2(-50, 0), new Vector2(50, 0));
            var ic = UIFactory.Icon(slot.transform, "Icon", icon);
            ic.rectTransform.Stretch(14);
            var t = UIFactory.Label(root, "Label", label, 20, UIFactory.TextDark);
            t.rectTransform.Anchor(Vector2.zero, new Vector2(1f, 0.3f), Vector2.zero, Vector2.zero);
            var b = slot.gameObject.AddComponent<Button>();
            b.targetGraphic = slot;
            b.onClick.AddListener(a);
            return b;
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
            ApplySkin();   // the editor builds this hierarchy before Awake: the Arayuz skin must be set first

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
            var body = UIFactory.Window(root, name, title, new Vector2(1200, 760), out _, out var close);
            closes.Add(close);
            content = UIFactory.Scroll(body, "List");
            content.parent.parent.GetComponent<RectTransform>().Stretch();
            return FindWindow(body);
        }

        GameObject BuildShop(RectTransform root, List<Button> closes)
        {
            var body = UIFactory.Window(root, "ShopWindow", "Mağaza", new Vector2(1300, 720), out _, out var close, UIFactory.WindowStyle.Shop);
            closes.Add(close);
            shopTabs = Row(body, "Tabs", 0.88f, 1f);
            shopContent = UIFactory.Scroll(body, "Grid", new Vector2(210, 250), 14f);
            shopContent.parent.parent.GetComponent<RectTransform>().Anchor(Vector2.zero, new Vector2(1, 0.86f), Vector2.zero, Vector2.zero);
            return FindWindow(body);
        }

        GameObject BuildInventory(RectTransform root, List<Button> closes)
        {
            var body = UIFactory.Window(root, "InventoryWindow", "Envanter", new Vector2(1300, 740), out _, out var close, UIFactory.WindowStyle.Inventory);
            closes.Add(close);
            inventoryTabs = Row(body, "Tabs", 0.84f, 1f);
            inventoryCapacityText = UIFactory.Label(body, "Capacity", "Depo", 26, UIFactory.TextDark, TextAnchor.MiddleRight);
            inventoryCapacityText.rectTransform.Anchor(new Vector2(0.78f, 0.84f), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            ((RectTransform)inventoryTabs).anchorMax = new Vector2(0.78f, 1f);
            inventoryContent = UIFactory.Scroll(body, "Grid", new Vector2(210, 236), 14f);
            inventoryContent.parent.parent.GetComponent<RectTransform>().Anchor(Vector2.zero, new Vector2(1, 0.82f), Vector2.zero, Vector2.zero);
            return FindWindow(body);
        }

        GameObject BuildOrders(RectTransform root, List<Button> closes)
        {
            var body = UIFactory.Window(root, "OrdersWindow", "Siparişler", new Vector2(1200, 700), out _, out var close, UIFactory.WindowStyle.Orders);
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
            var body = UIFactory.Window(root, "ExpansionWindow", "Mekan", new Vector2(1100, 620), out var title, out var close);
            closes.Add(close);
            expansionTitle = title;
            expansionArt = UIFactory.Icon(body, "Art", null);
            expansionArt.rectTransform.Anchor(new Vector2(0, 0.2f), new Vector2(0.36f, 1f), new Vector2(10, 0), new Vector2(0, -10));
            expansionText = UIFactory.Label(body, "Text", "", 28, UIFactory.TextDark, TextAnchor.UpperLeft, FontStyle.Normal);
            expansionText.rectTransform.Anchor(new Vector2(0.37f, 0.2f), Vector2.one, new Vector2(10, 0), new Vector2(-20, -20));
            expansionUnlockButton = UIFactory.Button(body, "Unlock", "Alanı Aç", UIFactory.Green, 32);
            ((RectTransform)expansionUnlockButton.transform).Fixed(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(320, 84));
            return FindWindow(body);
        }

        GameObject BuildPlantPanel(RectTransform root)
        {
            var panel = UIFactory.Skinned(root, "PlantPanel", uiBody, 0.7f, true);
            if (!uiBody) panel.color = UIFactory.Wood;
            panel.rectTransform.Fixed(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-60, 20), new Vector2(1160, 330));
            var inner = UIFactory.Rect(panel.transform, "Inner").Stretch(22);
            plantIconImage = UIFactory.Icon(inner.transform, "Icon", plantIcon);
            plantIconImage.rectTransform.Fixed(new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -10), new Vector2(120, 120));
            plantTitle = UIFactory.Label(inner.transform, "Title", "Bitki", 36, UIFactory.TextDark, TextAnchor.MiddleLeft);
            plantTitle.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(145, -56), new Vector2(-90, -6));
            plantStatus = UIFactory.Label(inner.transform, "Status", "", 26, UIFactory.TextDark, TextAnchor.UpperLeft, FontStyle.Normal);
            plantStatus.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(145, -136), new Vector2(-90, -58));
            var close = UIFactory.Button(inner.transform, "Close", "X", UIFactory.Red, 30, null);
            ((RectTransform)close.transform).Fixed(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -8), new Vector2(64, 64));
            close.gameObject.AddComponent<ClosePlantPanel>();
            seedRow = Row(inner, "Seeds", 0.0f, 0.5f);
            plantButtonsRow = Row(inner, "Actions", 0.0f, 0.5f);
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
