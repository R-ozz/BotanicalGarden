using BotanicalGarden.AI;
using BotanicalGarden.Data;
using BotanicalGarden.Player;
using UnityEngine;
using UnityEngine.UI;

namespace BotanicalGarden.UI
{
    /// <summary>
    /// Müşteri konuşma penceresi. Kasada ve oyuncunun yanında AYNI pencere kullanılır; hangi soruların geleceğini
    /// bağlam (DialogueContext) belirler, satışın kendisi CustomerAI -> CustomerManager -> ShopManager zincirindedir.
    ///
    /// UI optimizasyonu (hocanın OptimizedPhysicsAndUI örneğindeki mantık):
    ///  - Pencere kendi iç içe (nested) Canvas'ında durur: metin değişince sadece bu küçük canvas yeniden çizilir,
    ///    HUD ve diğer pencereler yeniden "rebuild" edilmez.
    ///  - Seçenek butonları bir kere oluşturulur ve tekrar kullanılır (her soruda Instantiate/Destroy yok).
    ///  - Kapalıyken Canvas.enabled = false: GameObject'i kapatmaktan ucuzdur, layout bilgisi kaybolmaz.
    /// </summary>
    public class DialogueUI : MonoBehaviour
    {
        public static DialogueUI Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance._customer != null;

        const int MaxOptions = 4;

        Canvas _canvas;
        Text _question, _reply;
        readonly Button[] _optionButtons = new Button[MaxOptions];
        Button _sellButton, _cancelButton, _okButton;
        CustomerAI _customer;
        CustomerDialogueData _data;
        ItemData _offer;
        bool _bought;

        public CustomerAI Customer => _customer;
        public CustomerDialogueData Data => _data;

        void Awake() { Instance = this; }

        void Start() { EnsureBuilt(); }

        void EnsureBuilt()
        {
            if (_canvas != null) return;
            var ui = UIManager.Instance;
            Transform parent = ui != null && ui.canvas != null ? ui.canvas.transform : transform;

            var root = UIFactory.Rect(parent, "DialogueWindow").Stretch();
            _canvas = root.gameObject.AddComponent<Canvas>();
            _canvas.overrideSorting = true;
            _canvas.sortingLayerName = Core.SortingLayers.UI;
            _canvas.sortingOrder = 150;                         // HUD'un (100) üstünde
            root.gameObject.AddComponent<GraphicRaycaster>();   // nested canvas kendi raycaster'ını ister

            var dim = UIFactory.Panel(root, "Dim", new Color(0f, 0f, 0f, 0.35f));
            dim.sprite = null; dim.rectTransform.Stretch();

            var box = UIFactory.Panel(root, "Box", UIFactory.Cream);
            box.rectTransform.Fixed(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(1300, 470));
            var frame = box.gameObject.AddComponent<Outline>();
            frame.effectColor = UIFactory.WoodDark; frame.effectDistance = new Vector2(6, -6);

            _question = UIFactory.Label(box.transform, "Question", "", 36, UIFactory.TextDark, TextAnchor.UpperLeft);
            _question.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -150), new Vector2(-40, -24));

            _reply = UIFactory.Label(box.transform, "Reply", "", 32, UIFactory.WoodDark, TextAnchor.UpperLeft, FontStyle.Italic);
            _reply.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -260), new Vector2(-40, -160));

            // 4 seçenek: 2x2 ızgara
            for (int i = 0; i < MaxOptions; i++)
            {
                int index = i;   // closure için kopya
                var b = UIFactory.Button(box.transform, "Option" + i, "", UIFactory.Green, 28, () => OnOption(index));
                float x = i % 2 == 0 ? 0.25f : 0.75f;
                float y = i < 2 ? 150f : 40f;
                ((RectTransform)b.transform).Fixed(new Vector2(x, 0f), new Vector2(0.5f, 0f), new Vector2(0, y), new Vector2(600, 96));
                _optionButtons[i] = b;
            }

            _sellButton = UIFactory.Button(box.transform, "Sell", "Sat", UIFactory.Green, 32, OnSellOffer);
            ((RectTransform)_sellButton.transform).Fixed(new Vector2(0.35f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(320, 100));
            _cancelButton = UIFactory.Button(box.transform, "Cancel", "Vazgeç", UIFactory.Red, 32, OnCancelOffer);
            ((RectTransform)_cancelButton.transform).Fixed(new Vector2(0.65f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(320, 100));
            _okButton = UIFactory.Button(box.transform, "Ok", "Tamam", UIFactory.Orange, 32, Close);
            ((RectTransform)_okButton.transform).Fixed(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(360, 100));

            _canvas.enabled = false;
        }

        /// <summary>CustomerAI.StartTalk çağırır.</summary>
        public void Open(CustomerAI customer, CustomerDialogueData data)
        {
            EnsureBuilt();
            if (_customer != null && _customer != customer) Close();
            _customer = customer;
            _data = data;
            _offer = null;
            _bought = false;
            UIManager.Instance?.CloseContextPanels();
            PlayerInteraction.Instance?.CancelPending();
            if (InputReader.Instance) InputReader.Instance.GameplayEnabled = false;   // konuşurken oyuncu yürümesin

            _question.text = customer.Format(data.question);
            _reply.text = "";
            for (int i = 0; i < MaxOptions; i++)
            {
                bool used = data.options != null && i < data.options.Length;
                _optionButtons[i].gameObject.SetActive(used);
                if (used) _optionButtons[i].SetLabel(customer.Format(data.options[i].text));
            }
            ShowMode(options: true);
            _canvas.enabled = true;
        }

        void ShowMode(bool options = false, bool offer = false, bool ok = false)
        {
            if (!options) for (int i = 0; i < MaxOptions; i++) _optionButtons[i].gameObject.SetActive(false);
            _sellButton.gameObject.SetActive(offer);
            _cancelButton.gameObject.SetActive(offer);
            _okButton.gameObject.SetActive(ok);
        }

        void OnOption(int index)
        {
            if (_customer == null || _data == null || index >= _data.options.Length) return;
            Show(_customer.Choose(_data.options[index]));
        }

        void OnSellOffer()
        {
            if (_customer == null || _offer == null) return;
            Show(_customer.AcceptOffer(_offer));
        }

        void OnCancelOffer()
        {
            _offer = null;
            _reply.text = "Peki, başka zaman.";
            ShowMode(ok: true);
        }

        void Show(CustomerAI.Answer a)
        {
            _reply.text = a.reply;
            _bought |= a.bought;
            _offer = a.done ? null : a.offer;
            if (_offer != null) ShowMode(offer: true);
            else ShowMode(ok: true);
        }

        /// <summary>Pencereyi kapatır ve müşteriyi doğru AI durumuna geri gönderir.</summary>
        public void Close()
        {
            var c = _customer;
            _customer = null;
            _data = null;
            _offer = null;
            if (_canvas) _canvas.enabled = false;
            if (InputReader.Instance) InputReader.Instance.GameplayEnabled = true;
            if (c != null) c.EndTalk(_bought);
            _bought = false;
        }

        // ---- AutoTest yardımcıları: testler butonlara basmış gibi davranır
        public int OptionCount => _data != null && _data.options != null ? _data.options.Length : 0;
        public bool HasOffer => _offer != null;
        public string ReplyText => _reply ? _reply.text : "";
        public void PressOption(int i) => OnOption(i);
        public void PressSellOffer() => OnSellOffer();
    }
}
