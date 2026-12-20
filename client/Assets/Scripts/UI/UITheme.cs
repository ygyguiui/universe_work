using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Starforge
{
    /// <summary>Visual language and runtime uGUI helpers for STARFORGE.</summary>
    public static class UITheme
    {
        public static readonly Color Void = Hex("#03060E");
        public static readonly Color Ink = Hex("#060B16");
        public static readonly Color Panel = Hex("#0A1322");
        public static readonly Color Panel2 = Hex("#101E32");
        public static readonly Color Panel3 = Hex("#15283F");
        public static readonly Color Line = Hex("#263A52");
        public static readonly Color Cyan = Hex("#32EBFF");
        public static readonly Color Pink = Hex("#FF3E9E");
        public static readonly Color Lime = Hex("#A8FF56");
        public static readonly Color Amber = Hex("#FFB340");
        public static readonly Color Violet = Hex("#A982FF");
        public static readonly Color Text = Hex("#ECF8FF");
        public static readonly Color Dim = Hex("#93A9C0");
        public static readonly Color Muted = Hex("#5E748D");
        public static readonly Color Danger = Hex("#FF6477");
        public static readonly Color Good = Hex("#45F0B8");

        public const float RefW = 1920f;
        public const float RefH = 1080f;

        private static Font fontCN;
        private static Font fontBold;
        private static Font fontMono;
        private static Font fontDisplay;
        private static Sprite rounded8;
        private static Sprite rounded16;
        private static Sprite circle;
        private static readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();

        public static Font FontCN
        {
            get
            {
                if (fontCN == null)
                    fontCN = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "SimSun", "Arial" }, 26);
                return fontCN;
            }
        }

        public static Font FontBold
        {
            get
            {
                if (fontBold == null)
                    fontBold = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI Bold", "Microsoft YaHei", "SimHei", "Arial" }, 26);
                return fontBold;
            }
        }

        public static Font FontMono
        {
            get
            {
                if (fontMono == null)
                    fontMono = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Cascadia Mono", "Courier New", "Microsoft YaHei UI" }, 24);
                return fontMono;
            }
        }

        public static Font FontDisplay
        {
            get
            {
                if (fontDisplay == null)
                    fontDisplay = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI Semibold", "Microsoft YaHei UI", "Arial" }, 32);
                return fontDisplay;
            }
        }

        public static Color Hex(string hex)
        {
            Color c;
            ColorUtility.TryParseHtmlString(hex, out c);
            return c;
        }

        public static Color A(Color c, float a)
        {
            c.a = a;
            return c;
        }

        public static string Tint(string text, Color color)
        {
            return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + text + "</color>";
        }

        public static Sprite Rounded(int radius)
        {
            int size = 40;
            int r = Mathf.Clamp(radius, 0, size / 2);
            var key = "r" + r;
            Sprite cached;
            if (spriteCache.TryGetValue(key, out cached)) return cached;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "SF_Rounded_" + r;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    float dx = Mathf.Max(r - px, 0f) + Mathf.Max(px - (size - r), 0f);
                    float dy = Mathf.Max(r - py, 0f) + Mathf.Max(py - (size - r), 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(r - dist + 0.5f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var border = new Vector4(r + 1, r + 1, r + 1, r + 1);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = key;
            spriteCache[key] = sprite;
            return sprite;
        }

        public static Sprite Circle
        {
            get
            {
                if (circle != null) return circle;
                const int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.name = "SF_Circle";
                tex.wrapMode = TextureWrapMode.Clamp;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x + 0.5f - size * 0.5f;
                        float dy = y + 0.5f - size * 0.5f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float alpha = Mathf.Clamp01(size * 0.5f - 1f - d);
                        pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                    }
                }
                tex.SetPixels32(pixels);
                tex.Apply(false, true);
                circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                circle.name = "SF_Circle";
                return circle;
            }
        }

        public static Sprite White
        {
            get
            {
                Sprite s;
                if (spriteCache.TryGetValue("white", out s)) return s;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                tex.Apply(false, true);
                s = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 100f);
                spriteCache["white"] = s;
                return s;
            }
        }
    }

    public class ButtonHandle
    {
        public Button button;
        public Image background;
        public Text label;
        public Outline outline;
        public RectTransform rect;
    }

    public static class UIFactory
    {
        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        public static RectTransform Rect(Transform parent, string name, float ax, float ay, float x, float y, float w, float h, float px = 0.5f, float py = 0.5f)
        {
            var rt = CreateRect(name, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(px, py);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static RectTransform Fill(string name, Transform parent, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            var rt = CreateRect(name, parent);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static Image AddImage(RectTransform rt, Color color, bool rounded = false, bool circle = false, bool raycast = false)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            if (circle)
            {
                img.sprite = UITheme.Circle;
                img.type = Image.Type.Simple;
            }
            else if (rounded)
            {
                img.sprite = UITheme.Rounded(12);
                img.type = Image.Type.Sliced;
            }
            else
            {
                img.sprite = UITheme.White;
                img.type = Image.Type.Simple;
            }
            img.pixelsPerUnitMultiplier = 1f;
            return img;
        }

        public static Image Img(string name, Transform parent, float ax, float ay, float x, float y, float w, float h, Color color, bool rounded = false, bool circle = false, float px = 0.5f, float py = 0.5f)
        {
            var rt = Rect(parent, name, ax, ay, x, y, w, h, px, py);
            return AddImage(rt, color, rounded, circle);
        }

        public static Image FillImage(string name, Transform parent, Color color, bool rounded = false, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            var rt = Fill(name, parent, left, bottom, right, top);
            return AddImage(rt, color, rounded);
        }

        public static Outline AddBorder(Image target, Color color, float thickness = 1.5f, bool rounded = true)
        {
            var outline = target.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(thickness, -thickness);
            outline.useGraphicAlpha = false;
            return outline;
        }

        public static Text AddText(RectTransform rt, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft,
            FontStyle style = FontStyle.Normal, bool mono = false, bool display = false, bool shadow = false)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = mono ? UITheme.FontMono : (display ? UITheme.FontDisplay : (style == FontStyle.Bold ? UITheme.FontBold : UITheme.FontCN));
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.raycastTarget = false;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.05f;
            if (shadow)
            {
                var sh = rt.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.65f);
                sh.effectDistance = new Vector2(1.5f, -2f);
            }
            return t;
        }

        public static Text Text(string name, Transform parent, float ax, float ay, float x, float y, float w, float h, string text, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal, bool mono = false, bool display = false, bool shadow = false, float px = 0.5f, float py = 0.5f)
        {
            var rt = Rect(parent, name, ax, ay, x, y, w, h, px, py);
            return AddText(rt, text, size, color, align, style, mono, display, shadow);
        }

        public static ButtonHandle Button(Transform parent, string name, float ax, float ay, float x, float y, float w, float h,
            string label, Color bg, Color fg, UnityAction onClick, int fontSize = 24, float radius = 10f)
        {
            var rt = Rect(parent, name, ax, ay, x, y, w, h);
            var img = AddImage(rt, bg, true, false, true);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            cb.pressedColor = new Color(0.78f, 0.82f, 0.88f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.55f, 0.58f, 0.62f, 0.65f);
            cb.fadeDuration = 0.08f;
            cb.colorMultiplier = 1.15f;
            btn.colors = cb;
            var txtRt = Fill("Label", rt, 10, 4, 10, 4);
            var txt = AddText(txtRt, label, fontSize, fg, TextAnchor.MiddleCenter, FontStyle.Bold);
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.35f);
            outline.effectDistance = new Vector2(1.5f, -2f);
            if (onClick != null) btn.onClick.AddListener(onClick);
            return new ButtonHandle { button = btn, background = img, label = txt, outline = outline, rect = rt };
        }

        public static void StyleButton(ButtonHandle h, string label, Color bg, Color fg, bool interactable)
        {
            if (h == null) return;
            h.background.color = bg;
            h.label.text = label;
            h.label.color = fg;
            h.button.interactable = interactable;
        }

        public static void AddLayoutElement(RectTransform rt, float preferredWidth = -1, float preferredHeight = -1, float flexibleWidth = -1, float flexibleHeight = -1)
        {
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = preferredWidth;
            le.preferredHeight = preferredHeight;
            le.flexibleWidth = flexibleWidth;
            le.flexibleHeight = flexibleHeight;
        }

        public static CanvasGroup AddCanvasGroup(RectTransform rt, float alpha = 1f, bool interactable = true, bool blocksRaycasts = true)
        {
            var cg = rt.gameObject.GetComponent<CanvasGroup>();
            if (cg == null) cg = rt.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = alpha;
            cg.interactable = interactable;
            cg.blocksRaycasts = blocksRaycasts;
            return cg;
        }

        /// <summary>Horizontal separator/glow rule used across panels.</summary>
        public static Image Rule(Transform parent, float ax, float ay, float x, float y, float width, Color color, float thickness = 2f, float height = 1f)
        {
            return Img("Rule", parent, ax, ay, x, y, width, thickness, color);
        }
    }
}
