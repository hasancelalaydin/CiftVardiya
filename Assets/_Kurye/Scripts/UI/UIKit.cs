using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Kurye
{
    /// <summary>Koddan uGUI kurmak için kısa yardımcılar. Referans çözünürlük 1920x1080.</summary>
    public static class UIKit
    {
        public static readonly Color Panel = new Color(0.07f, 0.08f, 0.1f, 0.78f);
        public static readonly Color PanelSolid = new Color(0.09f, 0.1f, 0.13f, 0.97f);
        public static readonly Color Accent = Mats.Hex("ff8a1f");
        public static readonly Color Shady = Mats.Hex("9b59ff");
        public static readonly Color Good = Mats.Hex("2ee676");
        public static readonly Color Bad = Mats.Hex("ff4d4d");
        public static readonly Color Muted = new Color(1, 1, 1, 0.6f);
        /// <summary>Koyu zeminde okunaklı ikincil yazı (yarı saydam değil, düz renk).</summary>
        public static readonly Color Soft = new Color(0.78f, 0.8f, 0.85f, 1f);
        /// <summary>Açık zeminde (beyaz kartlar) ana ve ikincil yazı renkleri.</summary>
        public static readonly Color Ink = new Color(0.1f, 0.1f, 0.12f, 1f);
        public static readonly Color InkSoft = new Color(0.32f, 0.33f, 0.37f, 1f);

        public static Canvas Canvas(string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var s = go.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return c;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Tek noktaya sabitle (anchor = pivot noktası).</summary>
        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Ebeveyni kenar boşluklarıyla doldur.</summary>
        public static RectTransform Fill(this RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static Image Image(Transform parent, string name, Color color, Sprite sprite = null, int radius = 14)
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite ?? (radius > 0 ? ProcTex.RoundedRect(radius) : null);
            img.type = img.sprite != null && sprite == null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text Text(Transform parent, string name, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal, bool shadow = true)
        {
            var rt = Rect(parent, name);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Mats.UIFont;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            if (shadow)
            {
                var sh = rt.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0, 0, 0, 0.6f);
                sh.effectDistance = new Vector2(1.5f, -1.5f);
            }
            return t;
        }

        public static Button Button(Transform parent, string label, Color bg, Color fg, UnityAction onClick, int fontSize = 24, int radius = 12)
        {
            var img = Image(parent, "Btn_" + label, bg, null, radius);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            colors.colorMultiplier = 1.2f;
            b.colors = colors;
            b.targetGraphic = img;
            if (onClick != null) b.onClick.AddListener(onClick);
            if (!string.IsNullOrEmpty(label))
            {
                var t = Text(img.transform, "Yazi", label, fontSize, fg, TextAnchor.MiddleCenter, FontStyle.Bold, false);
                t.rectTransform.Fill(6, 2, 6, 2);
            }
            return b;
        }

        /// <summary>Dolu/boş çubuk. Fill dolgunun RectTransform'u; SetBar ile güncelle.</summary>
        public static RectTransform Bar(Transform parent, string name, Color back, Color fill, out Image fillImage)
        {
            var bg = Image(parent, name, back, null, 6);
            fillImage = Image(bg.transform, "Dolgu", fill, null, 6);
            var rt = fillImage.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(1, 1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return bg.rectTransform;
        }

        public static void SetBar(Image fill, float t)
        {
            var rt = fill.rectTransform;
            rt.anchorMax = new Vector2(Mathf.Clamp01(t), 1);
            fill.enabled = t > 0.005f;
        }

        public static VerticalLayoutGroup VList(RectTransform rt, float spacing, int padding = 0, bool expandWidth = true)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childControlWidth = expandWidth;
            v.childControlHeight = true;
            v.childForceExpandWidth = expandWidth;
            v.childForceExpandHeight = false;
            v.childAlignment = TextAnchor.UpperCenter;
            return v;
        }

        public static LayoutElement Height(Component c, float h)
        {
            var le = c.gameObject.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            le.minHeight = h;
            return le;
        }

        /// <summary>Kaydırıcı (ayarlar): arka çubuk, turuncu dolgu, yuvarlak tutamaç.</summary>
        public static Slider Slider(Transform parent, float min, float max, float value, UnityAction<float> onChange)
        {
            var root = Rect(parent, "Kaydirici");
            var s = root.gameObject.AddComponent<Slider>();
            var bg = Image(root, "Arka", new Color(1, 1, 1, 0.16f), null, 6);
            bg.rectTransform.anchorMin = new Vector2(0, 0.5f);
            bg.rectTransform.anchorMax = new Vector2(1, 0.5f);
            bg.rectTransform.sizeDelta = new Vector2(0, 12);
            bg.raycastTarget = true;
            var fillArea = Rect(root, "DolguAlani");
            fillArea.anchorMin = new Vector2(0, 0.5f);
            fillArea.anchorMax = new Vector2(1, 0.5f);
            fillArea.sizeDelta = new Vector2(0, 12);
            var fill = Image(fillArea, "Dolgu", Accent, null, 6);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0, 1);
            fill.rectTransform.sizeDelta = Vector2.zero;
            var handleArea = Rect(root, "TutamacAlani").Fill(14, 0, 14, 0);
            var handle = Image(handleArea, "Tutamac", Color.white, ProcTex.Circle(64));
            handle.rectTransform.sizeDelta = new Vector2(30, 30);
            handle.raycastTarget = true;
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            s.minValue = min;
            s.maxValue = max;
            s.value = value;
            s.onValueChanged.AddListener(onChange);
            return s;
        }

        /// <summary>Sola dayalı ikon (beyaz sprite, renkle boyanır).</summary>
        public static Image Icon(Transform parent, Sprite sprite, Color color, float size, Vector2 pos, Vector2 anchor)
        {
            var img = Image(parent, "Ikon", color, sprite);
            img.type = UnityEngine.UI.Image.Type.Simple;
            img.preserveAspect = true;
            img.rectTransform.Place(anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            return img;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i);
                c.SetParent(null, false); // yerleşim grubu aynı karede eskileri saymasın
                Object.Destroy(c.gameObject);
            }
        }

        public static string Money(int v) => (v < 0 ? "-" : "") + Mathf.Abs(v).ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", ".") + " TL";
    }
}
