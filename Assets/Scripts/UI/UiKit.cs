using System.Collections.Generic;
using ProjectFrontier.Net;
using ProjectFrontier.TouchInput;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectFrontier
{
    public enum UiButtonStyle { Primary, Secondary, Danger }

    /// <summary>
    /// Shared UI kit (#197 step 0): Pixelify Sans (SIL OFL 1.1, Resources/UiKit), procedural 9-slice panel/button/slot/tab/bar
    /// placeholders (Raifer art swaps in later, same sprite slots), and style helpers. Nothing here changes existing screens;
    /// each screen opts in one PR at a time. Sprites are generated once and cached; no per-frame work.
    /// </summary>
    public static class UiKit
    {
        // 12x12 texel boxes, 4-texel border. Sprite PPU 100 matches the Canvas referencePixelsPerUnit (100), so pixelsPerUnitMultiplier 0.5 draws 2 canvas units per texel = 8-unit border.
        private const int Tex = 12;
        private const int Border = 4;
        private const float TexelScale = 0.5f;

        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private static TMP_FontAsset _font;
        private static bool _fontTried;

        /// <summary>Pixelify Sans as a dynamic TMP font asset; null (TMP default) if the font resource is missing.</summary>
        public static TMP_FontAsset Font
        {
            get
            {
                if (_fontTried) return _font;
                _fontTried = true;
                var f = Resources.Load<Font>("UiKit/PixelifySans");
                if (f != null) _font = TMP_FontAsset.CreateFontAsset(f);
                if (_font != null) { _font.name = "PixelifySans (runtime)"; _font.hideFlags = HideFlags.HideAndDontSave; }
                return _font;
            }
        }

        private const string PrewarmChars = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~\u00B7\u2026\u2013\u2014";

        /// <summary>Loads the font and pre-adds printable ASCII to the dynamic atlas so first open of a screen does not rasterise glyphs mid-frame. Call once at startup.</summary>
        public static void Prewarm()
        {
            if (_prewarmed) return;
            _prewarmed = true;
            var f = Font;
            if (f != null) f.TryAddCharacters(PrewarmChars, out _);
        }

        private static bool _prewarmed;

        public static void ApplyFont(TMP_Text t)
        {
            if (t != null && Font != null) t.font = Font;
        }

        public static Sprite PanelSprite => Get("panel", FrontierPalette.InkDark, FrontierPalette.TimberDark, FrontierPalette.TimberWarm, FrontierPalette.CreamParchment);
        public static Sprite DarkPanelSprite => Get("panelDark", FrontierPalette.InkDark, FrontierPalette.TimberDark, FrontierPalette.BrassBorder, FrontierPalette.SlatePanel);
        public static Sprite SlotSprite => Get("slot", FrontierPalette.InkDark, FrontierPalette.TimberDark, FrontierPalette.InkDark, FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0.55f));
        public static Sprite SlotSelectedSprite => Get("slotSel", FrontierPalette.InkDark, FrontierPalette.HearthGold, FrontierPalette.TimberWarm, FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0.55f));
        public static Sprite TabSprite => Get("tab", FrontierPalette.InkDark, FrontierPalette.TimberDark, FrontierPalette.TimberWarm, FrontierPalette.TimberWarm);
        public static Sprite TabActiveSprite => Get("tabOn", FrontierPalette.InkDark, FrontierPalette.TimberDark, FrontierPalette.TimberWarm, FrontierPalette.CreamParchment);
        public static Sprite BarTroughSprite => Get("barTrough", FrontierPalette.InkDark, FrontierPalette.InkDark, FrontierPalette.InkDark, FrontierPalette.InkDark);
        public static Sprite BarFillSprite => Get("barFill", FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0f), FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0f), FrontierPalette.WithAlpha(Color.white, 0.35f), Color.white);

        public static Sprite ButtonSprite(UiButtonStyle style)
        {
            switch (style)
            {
                case UiButtonStyle.Primary: return Get("btnP", FrontierPalette.InkDark, FrontierPalette.FrontierTeal, FrontierPalette.CreamParchment, FrontierPalette.FrontierTeal);
                case UiButtonStyle.Danger: return Get("btnD", FrontierPalette.InkDark, FrontierPalette.DuskAlert, FrontierPalette.CreamParchment, FrontierPalette.DuskAlert);
                default: return Get("btnS", FrontierPalette.InkDark, FrontierPalette.TimberDark, FrontierPalette.TimberWarm, FrontierPalette.TimberWarm);
            }
        }

        public static void StylePanel(Image img, bool dark = false)
        {
            Slice(img, dark ? DarkPanelSprite : PanelSprite);
            img.color = Color.white;
        }

        public static void StyleSlot(Image img, bool selected)
        {
            Slice(img, selected ? SlotSelectedSprite : SlotSprite);
            img.color = Color.white;
        }

        public static void StyleTab(Image img, bool active)
        {
            Slice(img, active ? TabActiveSprite : TabSprite);
            img.color = Color.white;
        }

        /// <summary>Styles a button: sliced sprite, pressed tint, pixel font on its label, and a height raised to the 48 dp touch minimum.</summary>
        public static void StyleButton(Button b, UiButtonStyle style = UiButtonStyle.Secondary, bool enforceTouchHeight = true)
        {
            var img = b.targetGraphic as Image;
            if (img == null) img = b.GetComponent<Image>();
            if (img != null)
            {
                Slice(img, ButtonSprite(style));
                img.color = Color.white;
                b.targetGraphic = img;
            }
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.48f, 0.50f, 0.50f, 1f);
            b.colors = colors;
            ApplyFont(b.GetComponentInChildren<TMP_Text>());
            if (enforceTouchHeight && b.transform is RectTransform rt)
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, UiKitMetrics.TouchHeight(rt.sizeDelta.y));
        }

        /// <summary>Creates a full-stretch child of <paramref name="parent"/> that follows Screen.safeArea; put interactive content here.</summary>
        public static RectTransform SafeRoot(Transform parent, string name = "SafeRoot") => SafeAreaFitter.CreateChild(parent, name);

        /// <summary>Bar fill: a horizontal Image on top of a trough. Call with 0..1.</summary>
        public static void SetBar(Image fill, float t01)
        {
            if (fill == null) return;
            t01 = Mathf.Clamp01(t01);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            if (!Mathf.Approximately(fill.fillAmount, t01)) fill.fillAmount = t01;
        }

        private static void Slice(Image img, Sprite s)
        {
            img.sprite = s;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = TexelScale;
        }

        private static Sprite Get(string key, Color ink, Color frame, Color inner, Color fill)
        {
            if (Sprites.TryGetValue(key, out var cached) && cached != null) return cached;
            var tex = new Texture2D(Tex, Tex, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "UiKit_" + key, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < Tex; y++)
            {
                for (int x = 0; x < Tex; x++)
                {
                    int d = Mathf.Min(Mathf.Min(x, Tex - 1 - x), Mathf.Min(y, Tex - 1 - y));
                    // Corner texel cut for the pixel-rounded look.
                    bool corner = (x == 0 || x == Tex - 1) && (y == 0 || y == Tex - 1);
                    Color c = corner ? new Color(0f, 0f, 0f, 0f) : d == 0 ? ink : d <= 2 ? frame : d == 3 ? inner : fill;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, Tex, Tex), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(Border, Border, Border, Border));
            sprite.name = "UiKit_" + key;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            Sprites[key] = sprite;
            return sprite;
        }
    }
}
