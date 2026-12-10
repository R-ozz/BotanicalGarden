using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BotanicalGarden.UI
{
    /// <summary>
    /// Builds UGUI elements with the pieces cut from the provided UI sheet (Arayuz.png, working copies in Art/UI/Windows):
    /// wooden window frame, painted headers (Mağaza / Envanter / Siparişler), tabs, cells, rows and buttons.
    /// Used both by the editor setup (to create the real hierarchy) and at runtime (list rows).
    /// </summary>
    public static class UIFactory
    {
        public static readonly Color Cream = new Color32(0xF8, 0xEB, 0xD5, 0xFF);
        public static readonly Color CreamDark = new Color32(0xEE, 0xD9, 0xB8, 0xFF);
        public static readonly Color Wood = new Color32(0xC6, 0x86, 0x52, 0xFF);
        public static readonly Color WoodDark = new Color32(0x8A, 0x55, 0x2E, 0xFF);
        public static readonly Color TextDark = new Color32(0x5A, 0x3A, 0x22, 0xFF);
        public static readonly Color Green = new Color32(0x74, 0xB8, 0x45, 0xFF);
        public static readonly Color Orange = new Color32(0xEE, 0x9E, 0x4C, 0xFF);
        public static readonly Color Red = new Color32(0xD8, 0x5A, 0x4E, 0xFF);
        public static readonly Color Blue = new Color32(0x5E, 0xA9, 0xC9, 0xFF);
        public static readonly Color Pink = new Color32(0xEC, 0x7F, 0x9C, 0xFF);
        public static readonly Color Gray = new Color32(0xB0, 0xA8, 0x9C, 0xFF);

        public static Sprite RoundedSprite;
        public static Font Font;

        public enum WindowStyle { Generic, Shop, Inventory, Orders }
        // Skin (set by UIManager from the Arayuz.png working copies). Null -> plain fallback widgets.
        public static Sprite SkinBody, SkinShopHeader, SkinInventoryHeader, SkinOrdersHeader, SkinTab, SkinTabActive;

        static Font GetFont()
        {
            if (Font == null) Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return Font;
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Anchor(this RectTransform rt, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = offMin; rt.offsetMax = offMax;
            return rt;
        }

        public static RectTransform Fixed(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float pad = 0f) =>
            rt.Anchor(Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -pad));

        public static Image Panel(Transform parent, string name, Color color, bool raycast = true)
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = RoundedSprite;
            img.type = RoundedSprite ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static Image Icon(Transform parent, string name, Sprite sprite)
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string name, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold)
        {
            var rt = Rect(parent, name);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = GetFont();
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Max(10, size / 2);
            t.resizeTextMaxSize = size;
            return t;
        }

        public static Button Button(Transform parent, string name, string label, Color color, int fontSize = 30, UnityAction onClick = null)
        {
            var img = Panel(parent, name, color);
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.disabledColor = new Color(0.7f, 0.7f, 0.7f, 0.6f);
            btn.colors = colors;
            var t = Label(img.transform, "Label", label, fontSize, Color.white);
            t.rectTransform.Stretch(6f);
            var shadow = t.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.35f);
            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        public static void SetLabel(this Button b, string text)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t) t.text = text;
        }

        /// <summary>Scroll view; returns the content transform. Grid if cellSize given, else vertical list.</summary>
        public static RectTransform Scroll(Transform parent, string name, Vector2? cellSize = null, float spacing = 12f)
        {
            var root = Rect(parent, name);
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0, 0, 0, 0.001f);
            var sr = root.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 40f;

            var viewport = Rect(root, "Viewport").Stretch();
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect(viewport, "Content");
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1); content.offsetMin = content.offsetMax = Vector2.zero;
            if (cellSize.HasValue)
            {
                var g = content.gameObject.AddComponent<GridLayoutGroup>();
                g.cellSize = cellSize.Value; g.spacing = new Vector2(spacing, spacing);
                g.padding = new RectOffset(8, 8, 8, 8);
                g.childAlignment = TextAnchor.UpperCenter;
            }
            else
            {
                var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
                v.spacing = spacing; v.padding = new RectOffset(8, 8, 8, 8);
                v.childControlHeight = false; v.childControlWidth = true; v.childForceExpandHeight = false;
            }
            var fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = viewport; sr.content = content;
            return content;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i).gameObject;
                c.SetActive(false);
                Object.Destroy(c);
            }
        }

        /// <summary>
        /// Window in the Arayuz.png style: wooden frame body (9-slice) + painted header strip on top.
        /// Shop / Inventory / Orders use their own painted header (title painted in it); other windows use the orders header
        /// with a blank title plate and a live title. The close button sits on the painted X.
        /// </summary>
        public static RectTransform Window(Transform parent, string name, string title, Vector2 size, out Text titleText, out Button close,
                                           WindowStyle style = WindowStyle.Generic)
        {
            var dim = Panel(parent, name, new Color(0f, 0f, 0f, 0.45f));
            dim.sprite = null; dim.type = Image.Type.Simple;
            dim.rectTransform.Stretch();
            if (SkinBody == null) return PlainWindow(dim, title, size, out titleText, out close);

            var hs = style == WindowStyle.Shop ? SkinShopHeader : style == WindowStyle.Inventory ? SkinInventoryHeader : SkinOrdersHeader;
            float hh = size.x * hs.rect.height / hs.rect.width;
            var frame = Icon(dim.transform, "Frame", SkinBody);
            frame.preserveAspect = false; frame.type = Image.Type.Sliced; frame.pixelsPerUnitMultiplier = 0.55f; frame.raycastTarget = true;
            frame.rectTransform.Fixed(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -hh * 0.45f), size);
            var inner = Rect(frame.transform, "Inner").Stretch();

            var header = Icon(frame.transform, "Header", hs);
            header.preserveAspect = false;
            header.rectTransform.anchorMin = new Vector2(0, 1); header.rectTransform.anchorMax = new Vector2(1, 1);
            header.rectTransform.pivot = new Vector2(0.5f, 0f);
            header.rectTransform.anchoredPosition = new Vector2(0, -hh * 0.06f);
            header.rectTransform.sizeDelta = new Vector2(0, hh);

            titleText = Label(header.transform, "Title", title, 40, TextDark);
            if (style == WindowStyle.Generic)
            {
                var plate = Panel(header.transform, "TitlePlate", Color.white, false);
                plate.sprite = SkinTab; plate.type = Image.Type.Sliced; plate.pixelsPerUnitMultiplier = 0.6f;
                plate.rectTransform.Anchor(new Vector2(0.30f, 0.06f), new Vector2(0.72f, 1.02f), Vector2.zero, Vector2.zero);
                titleText.transform.SetParent(plate.transform, false);
                titleText.rectTransform.Stretch(6);
            }
            else titleText.gameObject.SetActive(false);   // the title is painted in this header

            Vector2 x = style == WindowStyle.Shop ? new Vector2(0.949f, 0.39f) : style == WindowStyle.Inventory ? new Vector2(0.948f, 0.38f)
                                                                                : new Vector2(0.953f, 0.5f);
            var hot = Panel(header.transform, "Close", new Color(1, 1, 1, 0), true);
            hot.sprite = null;
            float s = size.x * 0.085f;
            hot.rectTransform.Fixed(new Vector2(x.x, x.y), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(s, s));
            close = hot.gameObject.AddComponent<Button>();
            close.targetGraphic = hot; close.transition = Selectable.Transition.None;

            return Rect(inner, "Body").Anchor(Vector2.zero, Vector2.one, new Vector2(34, 30), new Vector2(-34, -14));
        }

        static RectTransform PlainWindow(Image dim, string title, Vector2 size, out Text titleText, out Button close)
        {
            var frame = Panel(dim.transform, "Frame", Wood);
            frame.rectTransform.Fixed(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), size);
            var inner = Panel(frame.transform, "Inner", Cream);
            inner.rectTransform.Stretch(10f);
            var ribbon = Panel(frame.transform, "TitleRibbon", Orange);
            ribbon.rectTransform.Fixed(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(380, 70));
            titleText = Label(ribbon.transform, "Title", title, 36, Color.white);
            titleText.rectTransform.Stretch(4);
            close = Button(frame.transform, "Close", "X", Red, 32);
            ((RectTransform)close.transform).Fixed(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-12, -12), new Vector2(64, 64));
            return Rect(inner.transform, "Body").Anchor(Vector2.zero, Vector2.one, new Vector2(16, 16), new Vector2(-16, -48));
        }

        /// <summary>Button that is just a painted sprite (e.g. "Satın Al", "Teslim Et", check, trash).</summary>
        public static Button SpriteButton(Transform parent, string name, Sprite sprite, UnityAction onClick = null)
        {
            var img = Icon(parent, name, sprite);
            img.raycastTarget = true; img.preserveAspect = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var c = b.colors; c.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.75f); c.pressedColor = new Color(0.85f, 0.85f, 0.85f); b.colors = c;
            if (onClick != null) b.onClick.AddListener(onClick);
            return b;
        }

        /// <summary>Panel drawn with a sliced skin sprite.</summary>
        public static Image Skinned(Transform parent, string name, Sprite sprite, float ppuMultiplier = 1f, bool raycast = false)
        {
            var img = Panel(parent, name, Color.white, raycast);
            if (sprite) { img.sprite = sprite; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = ppuMultiplier; }
            return img;
        }
    }
}
