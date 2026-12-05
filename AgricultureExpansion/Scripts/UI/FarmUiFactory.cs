#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using AgricultureExpansion.Utilities;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace AgricultureExpansion.UI
{
    /// <summary>
    /// Modern dark-navy UnityEngine.UI component factory matching AdvancedRDLab / BizMan aesthetics:
    /// procedural 9-sliced rounded rectangles, subtle 1px borders, crisp Dynamic SDF TextMeshPro
    /// fonts (full Thai + English + UI symbols), pill badges, KPI tiles, progress bars, and ScrollViews.
    /// </summary>
    public static class FarmUiFactory
    {
        public static readonly Color BgBackdrop = new(0.01f, 0.02f, 0.04f, 0.72f);
        public static readonly Color BgWindow = new(0.043f, 0.067f, 0.106f, 0.99f);
        public static readonly Color BgTopBar = new(0.039f, 0.059f, 0.094f, 1f);
        public static readonly Color BgSidebar = new(0.039f, 0.059f, 0.094f, 1f);
        public static readonly Color BgCard = new(0.067f, 0.094f, 0.153f, 1f);
        public static readonly Color BgCardSelected = new(0.055f, 0.180f, 0.135f, 1f);
        public static readonly Color BgCardDark = new(0.051f, 0.075f, 0.122f, 1f);
        public static readonly Color BgPillDark = new(0.075f, 0.106f, 0.161f, 1f);
        public static readonly Color BgPillGreen = new(0.051f, 0.173f, 0.125f, 1f);
        public static readonly Color BgPillAmber = new(0.200f, 0.145f, 0.055f, 1f);
        public static readonly Color BgPillRed = new(0.220f, 0.075f, 0.085f, 1f);
        public static readonly Color BgNav = new(0.059f, 0.086f, 0.137f, 1f);

        public static readonly Color BorderSubtle = new(0.122f, 0.165f, 0.235f, 1f);
        public static readonly Color BorderLight = new(0.149f, 0.200f, 0.282f, 1f);
        public static readonly Color BorderBlue = new(0.169f, 0.424f, 0.690f, 1f);
        public static readonly Color BorderGreen = new(0.106f, 0.369f, 0.259f, 1f);
        public static readonly Color BorderAmber = new(0.450f, 0.320f, 0.100f, 1f);
        public static readonly Color BorderRed = new(0.480f, 0.160f, 0.180f, 1f);
        public static readonly Color DividerColor = new(0.110f, 0.149f, 0.212f, 1f);

        public static readonly Color AccentBlue = new(0.169f, 0.424f, 0.690f, 1f);
        public static readonly Color AccentCyan = new(0.220f, 0.741f, 0.973f, 1f);
        public static readonly Color AccentGreen = new(0.133f, 0.773f, 0.369f, 1f);
        public static readonly Color AccentGreenDark = new(0.086f, 0.502f, 0.290f, 1f);
        public static readonly Color AccentAmber = new(0.851f, 0.569f, 0.118f, 1f);
        public static readonly Color AccentRed = new(0.820f, 0.224f, 0.196f, 1f);
        public static readonly Color AccentPurple = new(0.420f, 0.300f, 0.720f, 1f);
        public static readonly Color AccentMuted = new(0.133f, 0.169f, 0.231f, 1f);

        public static readonly Color TextPrimary = new(0.945f, 0.961f, 0.980f, 1f);
        public static readonly Color TextSecondary = new(0.796f, 0.835f, 0.882f, 1f);
        public static readonly Color TextMuted = new(0.580f, 0.639f, 0.722f, 1f);
        public static readonly Color TextGold = new(0.984f, 0.749f, 0.141f, 1f);
        public static readonly Color TextSuccess = new(0.204f, 0.827f, 0.600f, 1f);
        public static readonly Color TextWarn = new(0.984f, 0.749f, 0.235f, 1f);
        public static readonly Color TextDanger = new(0.973f, 0.443f, 0.443f, 1f);

        private static readonly Dictionary<int, Sprite> FillSpriteCache = new();
        private static readonly Dictionary<int, Sprite> BorderSpriteCache = new();
        private static TMP_FontAsset? _cachedTmpFont;
        private static bool _tmpFontInitialized;

        public static TMP_FontAsset? GetDefaultTmpFont()
        {
            if (_tmpFontInitialized && _cachedTmpFont != null)
                return _cachedTmpFont;

            _tmpFontInitialized = true;
            try
            {
                string fontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
                TMP_FontAsset? primary = null;
                TMP_FontAsset? boldFace = null;

                if (!string.IsNullOrEmpty(fontsDir) && Directory.Exists(fontsDir))
                {
                    (string reg, string bold)[] candidates =
                    {
                        ("LeelawUI.ttf", "LeelaUIb.ttf"),
                        ("tahoma.ttf", "tahomabd.ttf"),
                        ("segoeui.ttf", "segoeuib.ttf")
                    };

                    foreach (var (regFile, boldFile) in candidates)
                    {
                        string regPath = Path.Combine(fontsDir, regFile);
                        if (!File.Exists(regPath)) continue;

                        primary = CreateDynamicSdfFont(regPath, $"AGRI_SDF_{Path.GetFileNameWithoutExtension(regFile)}");
                        if (primary != null)
                        {
                            string boldPath = Path.Combine(fontsDir, boldFile);
                            if (File.Exists(boldPath))
                                boldFace = CreateDynamicSdfFont(boldPath, $"AGRI_SDF_{Path.GetFileNameWithoutExtension(boldFile)}");
                            break;
                        }
                    }
                }

                primary ??= TMP_Settings.defaultFontAsset;
                if (primary != null)
                {
                    if (boldFace != null && primary.fontWeightTable != null && primary.fontWeightTable.Length > 7)
                    {
                        var pair = primary.fontWeightTable[7];
                        pair.regularTypeface = boldFace;
                        primary.fontWeightTable[7] = pair;
                    }
                    else
                    {
                        primary.boldStyle = 0.5f;
                    }

                    var fallbacks = new List<TMP_FontAsset>();
                    if (!string.IsNullOrEmpty(fontsDir))
                    {
                        string symPath = Path.Combine(fontsDir, "seguisym.ttf");
                        if (File.Exists(symPath))
                        {
                            var sym = CreateDynamicSdfFont(symPath, "AGRI_SDF_Symbols");
                            if (sym != null) fallbacks.Add(sym);
                        }
                    }
                    if (TMP_Settings.defaultFontAsset != null && TMP_Settings.defaultFontAsset != primary)
                        fallbacks.Add(TMP_Settings.defaultFontAsset);

                    if (fallbacks.Count > 0)
                    {
                        primary.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                        foreach (var fb in fallbacks)
                            if (!primary.fallbackFontAssetTable.Contains(fb)) primary.fallbackFontAssetTable.Add(fb);
                    }
                }

                _cachedTmpFont = primary;
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Failed to create SDF TMP font: {ex.Message}");
                _cachedTmpFont = TMP_Settings.defaultFontAsset;
            }

            return _cachedTmpFont;
        }

        private static TMP_FontAsset? CreateDynamicSdfFont(string fontPath, string assetName)
        {
            try
            {
                var fa = TMP_FontAsset.CreateFontAsset(fontPath, 0, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048);
                if (fa == null) return null;
                fa.name = assetName;
                fa.isMultiAtlasTexturesEnabled = true;
                fa.hideFlags = HideFlags.DontUnloadUnusedAsset;
                if (fa.material != null) fa.material.hideFlags = HideFlags.DontUnloadUnusedAsset;
                if (fa.atlasTexture != null) fa.atlasTexture.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return fa;
            }
            catch
            {
                return null;
            }
        }

        private static TextAlignmentOptions MapAlignment(TextAnchor align) => align switch
        {
            TextAnchor.UpperLeft => TextAlignmentOptions.TopLeft,
            TextAnchor.UpperCenter => TextAlignmentOptions.Top,
            TextAnchor.UpperRight => TextAlignmentOptions.TopRight,
            TextAnchor.MiddleLeft => TextAlignmentOptions.Left,
            TextAnchor.MiddleCenter => TextAlignmentOptions.Center,
            TextAnchor.MiddleRight => TextAlignmentOptions.Right,
            TextAnchor.LowerLeft => TextAlignmentOptions.BottomLeft,
            TextAnchor.LowerCenter => TextAlignmentOptions.Bottom,
            TextAnchor.LowerRight => TextAlignmentOptions.BottomRight,
            _ => TextAlignmentOptions.Left
        };

        private static FontStyles MapFontStyle(FontStyle style) => style switch
        {
            FontStyle.Bold => FontStyles.Bold,
            FontStyle.Italic => FontStyles.Italic,
            FontStyle.BoldAndItalic => FontStyles.Bold | FontStyles.Italic,
            _ => FontStyles.Normal
        };

        public static Sprite GetRoundedFillSprite(int radius)
        {
            radius = Mathf.Clamp(radius, 2, 20);
            if (FillSpriteCache.TryGetValue(radius, out var cached) && cached != null)
                return cached;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = (size - 1) * 0.5f;
            float r = radius;
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - half) - (half - r - 0.5f);
                    float dy = Mathf.Abs(y - half) - (half - r - 0.5f);
                    float dist = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f)) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - dist));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            float b = radius + 2f;
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            FillSpriteCache[radius] = sprite;
            return sprite;
        }

        public static Sprite GetRoundedBorderSprite(int radius)
        {
            radius = Mathf.Clamp(radius, 2, 20);
            if (BorderSpriteCache.TryGetValue(radius, out var cached) && cached != null)
                return cached;

            const int size = 64;
            const float thickness = 1.35f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = (size - 1) * 0.5f;
            float r = radius;
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - half) - (half - r - 0.5f);
                    float dy = Mathf.Abs(y - half) - (half - r - 0.5f);
                    float dist = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f)) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
                    float alpha = Mathf.Clamp01(Mathf.Clamp01(0.5f - dist) - Mathf.Clamp01(0.5f - (dist + thickness)));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            float b = radius + 3f;
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            BorderSpriteCache[radius] = sprite;
            return sprite;
        }

        public static GameObject CreatePanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        public static GameObject CreateRoundedPanel(string name, Transform parent, Color fillColor, Color? borderColor = null, int radius = 10)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = GetRoundedFillSprite(radius);
            img.type = Image.Type.Sliced;
            img.color = fillColor;

            if (borderColor.HasValue)
            {
                var borderGo = new GameObject("Border");
                borderGo.transform.SetParent(go.transform, false);
                var bImg = borderGo.AddComponent<Image>();
                bImg.sprite = GetRoundedBorderSprite(radius);
                bImg.type = Image.Type.Sliced;
                bImg.color = borderColor.Value;
                bImg.raycastTarget = false;
                var ble = borderGo.AddComponent<LayoutElement>();
                ble.ignoreLayout = true;
                StretchFull(borderGo.GetComponent<RectTransform>());
            }

            return go;
        }

        public static Image CreateIcon(Transform parent, Sprite? sprite, Color color, float size)
        {
            var go = new GameObject("Icon");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = true;
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = size;
            le.preferredHeight = size;
            le.minWidth = size;
            le.minHeight = size;
            le.flexibleWidth = 0f;
            le.flexibleHeight = 0f;
            return img;
        }

        public static GameObject CreateDivider(Transform parent, float height = 1f)
        {
            var div = CreatePanel("Divider", parent, DividerColor);
            var le = div.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            le.flexibleWidth = 1f;
            le.flexibleHeight = 0f;
            return div;
        }

        public static GameObject CreateCard(Transform parent, string name, Color? bg = null, int padding = 16, float spacing = 10f, Color? border = null, int radius = 12)
        {
            var card = CreateRoundedPanel(name, parent, bg ?? BgCard, border ?? BorderSubtle, radius);
            var vlg = card.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(padding, padding, padding, padding);
            vlg.spacing = spacing;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var le = card.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.flexibleHeight = 0f;
            return card;
        }

        public static GameObject CreatePill(Transform parent, string text, Color fillColor, Color borderColor, Color textColor, int fontSize = 12, float height = 28f, int paddingH = 12)
        {
            var pill = CreateRoundedPanel("Pill_" + text, parent, fillColor, borderColor, 14);
            var hlg = pill.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(paddingH, paddingH, 0, 0);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.childAlignment = TextAnchor.MiddleCenter;

            var le = pill.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            le.flexibleWidth = 0f;
            le.flexibleHeight = 0f;

            var t = CreateText(pill.transform, text, fontSize, FontStyle.Bold, textColor, TextAnchor.MiddleCenter, preferredHeight: height);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            return pill;
        }

        public static GameObject CreateKeyValueRow(Transform parent, string label, string value, Color valueColor, int fontSize = 12)
        {
            var row = CreateHorizontalRow(parent, "KV_" + label, 6f, 20f);
            CreateText(row.transform, label, fontSize, FontStyle.Normal, TextMuted, TextAnchor.MiddleLeft, flexibleWidth: 1f, preferredHeight: 20f);
            var valTxt = CreateText(row.transform, value, fontSize, FontStyle.Bold, valueColor, TextAnchor.MiddleRight, preferredHeight: 20f);
            valTxt.textWrappingMode = TextWrappingModes.NoWrap;
            valTxt.overflowMode = TextOverflowModes.Overflow;
            return row;
        }

        public static GameObject CreateKpiTile(Transform parent, string label, string value, Color valueColor)
        {
            var tile = CreateRoundedPanel("Kpi_" + label, parent, BgCardDark, BorderSubtle, radius: 10);
            var le = tile.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.flexibleHeight = 0f;
            le.preferredHeight = 76f;
            le.minHeight = 76f;

            var vlg = tile.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 11, 11);
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            CreateText(tile.transform, label, 11, FontStyle.Normal, TextMuted, TextAnchor.MiddleLeft, preferredHeight: 16f);
            CreateText(tile.transform, value, 20, FontStyle.Bold, valueColor, TextAnchor.MiddleLeft, preferredHeight: 28f);
            return tile;
        }

        public static GameObject CreateHorizontalRow(Transform parent, string name, float spacing = 8f, float preferredHeight = -1f)
        {
            var row = new GameObject(name);
            row.transform.SetParent(parent, false);
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.childAlignment = TextAnchor.MiddleLeft;

            var le = row.AddComponent<LayoutElement>();
            le.flexibleHeight = 0f;
            if (preferredHeight > 0f)
            {
                le.preferredHeight = preferredHeight;
                le.minHeight = preferredHeight;
            }
            return row;
        }

        public static TextMeshProUGUI CreateText(
            Transform parent,
            string content,
            int fontSize = 14,
            FontStyle style = FontStyle.Normal,
            Color? color = null,
            TextAnchor align = TextAnchor.MiddleLeft,
            float flexibleWidth = -1f,
            float preferredHeight = -1f)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            var tmpFont = GetDefaultTmpFont();
            if (tmpFont != null) text.font = tmpFont;
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = MapFontStyle(style);
            text.color = color ?? TextPrimary;
            text.alignment = MapAlignment(align);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.richText = true;
            text.raycastTarget = false;

            var le = go.AddComponent<LayoutElement>();
            le.flexibleHeight = 0f;
            if (flexibleWidth >= 0f) le.flexibleWidth = flexibleWidth;
            if (preferredHeight > 0f)
            {
                le.preferredHeight = preferredHeight;
                le.minHeight = preferredHeight;
            }
            return text;
        }

        public static Button CreateButton(
            Transform parent,
            string label,
            Color bgColor,
            Action onClick,
            float preferredWidth = -1f,
            float preferredHeight = 34f,
            int fontSize = 13,
            bool interactable = true,
            Color? textColor = null,
            Color? borderColor = null,
            int radius = 8)
        {
            var go = CreateRoundedPanel("Btn_" + label, parent, interactable ? bgColor : AccentMuted, borderColor, radius);
            var le = go.AddComponent<LayoutElement>();
            if (preferredWidth > 0f)
            {
                le.preferredWidth = preferredWidth;
                le.minWidth = preferredWidth;
                le.flexibleWidth = 0f;
            }
            else
            {
                le.flexibleWidth = 1f;
            }
            le.preferredHeight = preferredHeight;
            le.minHeight = preferredHeight;
            le.flexibleHeight = 0f;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            btn.interactable = interactable;
            if (interactable) btn.onClick.AddListener(() => onClick());

            var resolvedTextColor = textColor ?? (interactable ? Color.white : TextMuted);
            var txt = CreateText(go.transform, label, fontSize, FontStyle.Bold, resolvedTextColor, TextAnchor.MiddleCenter);
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            StretchFull(txt.rectTransform);
            return btn;
        }

        public static (ScrollRect Scroll, RectTransform Content) CreateScrollView(Transform parent, int padding = 10)
        {
            var scrollGo = CreatePanel("ScrollView", parent, new Color(0f, 0f, 0f, 0f));
            var scrollLe = scrollGo.AddComponent<LayoutElement>();
            scrollLe.flexibleWidth = 1f;
            scrollLe.flexibleHeight = 1f;
            scrollLe.minHeight = 60f;

            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32f;

            var viewportGo = CreatePanel("Viewport", scrollGo.transform, Color.white);
            StretchFull(viewportGo.GetComponent<RectTransform>());
            var mask = viewportGo.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(viewportGo.transform, false);
            var contentRect = contentGo.AddComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = Vector2.zero;

            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(padding, padding, padding, padding);
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewportGo.GetComponent<RectTransform>();
            scroll.content = contentRect;
            return (scroll, contentRect);
        }

        public static void CreateProgressBar(Transform parent, float ratio, Color fillColor, float height = 7f)
        {
            int r = Mathf.Clamp((int)(height * 0.5f), 2, 8);
            var bg = CreateRoundedPanel("ProgressBg", parent, new Color(0.118f, 0.161f, 0.231f, 1f), radius: r);
            var le = bg.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            le.flexibleWidth = 1f;
            le.flexibleHeight = 0f;

            float clamped = Mathf.Clamp01(ratio);
            if (clamped > 0.005f)
            {
                var fill = CreateRoundedPanel("ProgressFill", bg.transform, fillColor, radius: r);
                var rect = fill.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0f, 0f);
                rect.anchorMax = new Vector2(clamped, 1f);
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }
        }

        public static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
