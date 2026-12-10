using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BotanicalGarden.UI
{
    /// <summary>
    /// Builds UGUI elements in the colour language of the provided UI mockup (Arayuz.png): cream panels, wooden borders,
    /// green confirm buttons. These are PLACEHOLDER widgets until separate UI sprites are provided.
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

        /// <summary>Wooden-framed cream window with a title ribbon and a close button.</summary>
        public static RectTransform Window(Transform parent, string name, string title, Vector2 size, out Text titleText, out Button close)
        {
            var dim = Panel(parent, name, new Color(0f, 0f, 0f, 0.45f));
            dim.sprite = null; dim.type = Image.Type.Simple;
            dim.rectTransform.Stretch();
            var frame = Panel(dim.transform, "Frame", Wood);
            frame.rectTransform.Fixed(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), size);
            var inner = Panel(frame.transform, "Inner", Cream);
            inner.rectTransform.Stretch(10f);
            var ribbon = Panel(frame.transform, "TitleRibbon", Orange);
            ribbon.rectTransform.Fixed(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(380, 70));
            titleText = Label(ribbon.transform, "Title", title, 36, Color.white);
            titleText.rectTransform.Stretch(4);
            titleText.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.4f);
            close = Button(frame.transform, "Close", "X", Red, 32);
            ((RectTransform)close.transform).Fixed(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-12, -12), new Vector2(64, 64));
            var body = Rect(inner.transform, "Body").Anchor(Vector2.zero, Vector2.one, new Vector2(16, 16), new Vector2(-16, -48));
            return body;
        }
    }
}
