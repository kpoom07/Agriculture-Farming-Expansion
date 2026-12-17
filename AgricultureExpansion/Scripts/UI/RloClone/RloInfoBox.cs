#nullable enable
using System;
using System.Collections.Generic;
using AgricultureExpansion.Utilities;
using Localizor.LanguageChangeEvent;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AgricultureExpansion.UI.RloClone
{
    /// <summary>
    /// Exact left-pane white card cloned from Big Ambitions' MyEmployees ("Left/WhiteBox"),
    /// ported directly from Real Life Overhaul (Core/GameUi/InfoBox*.cs).
    /// Three-part frame: fixed Head (title + accent bar + chips), scrolling Body (section cards,
    /// rows, meters, notes), fixed Foot (ButtonFlow action buttons + guide footer).
    /// </summary>
    public sealed class RloInfoBox
    {
        private const string HairlineName = "Hairline";
        public const int Positive = 0, Negative = 1, Additional = 2;

        private Transform _box = null!;
        private GameObject _title = null!, _line = null!, _buttons = null!;
        private GameObject? _headline, _switch;

        // Look read from game
        private Sprite? _round, _tick;
        private TMP_FontAsset? _headingFont;
        private Color _ink = new(0.067f, 0.082f, 0.098f, 1f);
        private Color _muted = new(0.349f, 0.412f, 0.459f, 1f);
        private Color _rule = new(0.741f, 0.78f, 0.812f, 1f);
        private Color _good = new(0.369f, 0.651f, 0.376f, 1f);
        private Color _warn = new(0.949f, 0.553f, 0.153f, 1f);
        private Color _bad = new(0.929f, 0.251f, 0.341f, 1f);
        private Color _accent = new(0.349f, 0.412f, 0.459f, 1f);
        private bool _medium;

        // Templates
        private GameObject _bodyT = null!, _subT = null!, _noteT = null!, _headerT = null!, _chipsT = null!, _chipT = null!;
        private GameObject _groupT = null!, _rowT = null!, _pairT = null!, _meterT = null!, _checkT = null!, _guideT = null!;

        // Frame
        private Transform? _head, _content, _foot;
        private RectTransform? _contentRect, _viewport;
        private ScrollRect? _scroll;
        private Transform? _group;
        private bool _bodyStarted;
        private string? _pageKey, _lastKey;
        private float _lastY;
        private RloPartKind[] _kinds = new RloPartKind[64];
        private bool[] _toFoot = new bool[64];

        // Header state
        private Transform? _headerRow, _chips;
        private float _chipsWidth;
        private bool _chipsBelow, _footMade;

        // Pooling
        private Transform? _parked;
        private readonly List<GameObject> _live = new(48);
        private readonly List<GameObject> _liveFrom = new(48);
        private readonly Dictionary<GameObject, List<GameObject>> _spare = new(16);
        private Color _lineColour, _checkColour, _checkMarkColour;
        private Sprite? _checkMarkSprite;

        public static RloInfoBox? From(Transform whiteBox, Transform templates, ScrollRect? style = null)
        {
            var box = new RloInfoBox { _box = whiteBox };
            box._title = Take(whiteBox, "EmployeePersonalData/EmployeeName", templates, "Title")!;
            box._line = Take(whiteBox, "EmployeePersonalData/EmployeeInfoRow1/Age", templates, "Line")!;
            box._headline = Take(whiteBox, "CurrentBusinessHeadline", templates, "Headline");
            box._switch = Take(whiteBox, "Demands/DemandTemplate", templates, "Switch");
            box._buttons = Take(whiteBox, "Buttons", templates, "Buttons")!;
            if (box._title == null || box._line == null || box._buttons == null)
            {
                ModLogger.Warn("RloInfoBox: MyEmployees WhiteBox missing Title, Line, or Buttons");
                return null;
            }
            box.ReadLook(whiteBox);
            RloUiClone.KeepOnly(whiteBox, "Background");
            Wrap(box._title.GetComponent<TMP_Text>());
            Wrap(box._line.GetComponent<TMP_Text>());
            PrepareButtons(box._buttons);
            box.MakeLook(templates);
            box.Keep(templates);
            box.Frame(whiteBox, style);
            return box;
        }

        public void SetAccent(int rgb)
        {
            _accent = new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        private static GameObject? Take(Transform whiteBox, string path, Transform templates, string name)
        {
            Transform? part = whiteBox.Find(path);
            if (part == null) return null;
            part.SetParent(templates, false);
            part.name = name;
            part.gameObject.SetActive(true);
            if (!part.CompareTag("Untagged")) part.gameObject.tag = "Untagged";
            return part.gameObject;
        }

        private static void Wrap(TMP_Text? text)
        {
            if (text != null)
            {
                text.textWrappingMode = TextWrappingModes.Normal;
                text.overflowMode = TextOverflowModes.Overflow;
            }
        }

        private static void PrepareButtons(GameObject buttons)
        {
            var line = buttons.GetComponent<HorizontalLayoutGroup>();
            if (line != null) UnityEngine.Object.DestroyImmediate(line);
            if (buttons.GetComponent<LayoutGroup>() == null)
                buttons.AddComponent<RloButtonFlow>();
            var size = buttons.GetComponent<LayoutElement>();
            if (size != null) size.minHeight = size.preferredHeight = -1f;
        }

        private void ReadLook(Transform whiteBox)
        {
            var line = _line.GetComponent<TMP_Text>();
            if (line != null)
            {
                _ink = line.color;
                var weights = line.font != null ? line.font.fontWeightTable : null;
                _medium = weights != null && weights.Length > 5 && weights[5].regularTypeface != null;
            }
            if (_headline != null)
            {
                var heading = _headline.GetComponentInChildren<TMP_Text>(true);
                if (heading != null) { _muted = heading.color; _headingFont = heading.font; }
                Transform? splitter = _headline.transform.Find("SplitterGray");
                var rule = splitter != null ? splitter.GetComponent<Image>() : null;
                if (rule != null) _rule = rule.color;
            }
            Transform? bar = whiteBox.Find("SatisfactionPanel/SatisfactionProgressBar/BarIndicator");
            Transform? back = bar != null ? bar.Find("Background") : null;
            Transform? fill = bar != null ? bar.Find("Fill Area/Fill") : null;
            var backImage = back != null ? back.GetComponent<Image>() : null;
            var fillImage = fill != null ? fill.GetComponent<Image>() : null;
            _round = backImage != null ? backImage.sprite : null;
            if (fillImage != null) _good = fillImage.color;
            if (_switch != null)
            {
                var toggle = _switch.GetComponentInChildren<Toggle>(true);
                var mark = toggle != null ? toggle.graphic as Image : null;
                _tick = mark != null ? mark.sprite : null;
            }
            try
            {
                var references = InstanceBehavior<GlobalReferences>.Instance;
                if (references != null && references.colors != null)
                {
                    _bad = references.colors.red;
                    _warn = references.colors.orange;
                    _good = references.colors.green;
                }
            }
            catch { }
        }

        private Color Ink(RloCellTone tone) => tone switch
        {
            RloCellTone.Green => Color.Lerp(_good, _ink, 0.3f),
            RloCellTone.Yellow => Color.Lerp(_warn, _ink, 0.25f),
            RloCellTone.Red => _bad,
            _ => _ink
        };

        private Color Paint(RloCellTone tone) => tone switch
        {
            RloCellTone.Green => _good,
            RloCellTone.Yellow => _warn,
            RloCellTone.Red => _bad,
            _ => _accent
        };

        private void MakeLook(Transform templates)
        {
            _bodyT = Words(templates, "Line", RloLookRules.BodySize, _ink, FontStyles.Normal);
            _subT = Words(templates, "Subtitle", RloLookRules.SubtitleSize, _muted, FontStyles.Normal);
            _noteT = Words(templates, "Note", RloLookRules.NoteSize, _muted, FontStyles.Normal);
            _guideT = Words(templates, "Guide", RloLookRules.NoteSize, _muted, FontStyles.Normal);

            // Header with accent bar
            _headerT = Holder(templates, "Header", 16f, new RectOffset(0, 0, (int)(RloLookRules.AccentHeight + 14f), 0), TextAnchor.UpperLeft);
            GameObject title = UnityEngine.Object.Instantiate(_title, _headerT.transform, false);
            title.name = "Title";
            Plain(title);
            var titleText = title.GetComponent<TMP_Text>();
            titleText.margin = Vector4.zero;
            titleText.raycastTarget = false;
            titleText.alignment = TextAlignmentOptions.TopLeft;
            var titleSize = title.GetComponent<LayoutElement>() ?? title.AddComponent<LayoutElement>();
            titleSize.minHeight = titleSize.preferredHeight = -1f;
            titleSize.minWidth = 0f;
            titleSize.flexibleWidth = 1f;
            Image accent = Picture(_headerT.transform, "Accent", _round, _accent);
            Pin((RectTransform)accent.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(RloLookRules.AccentWidth, RloLookRules.AccentHeight));
            Round(accent, RloLookRules.AccentHeight);

            // Chips
            _chipsT = Holder(templates, "Chips", 10f, new RectOffset(0, 0, 10, 0), TextAnchor.UpperRight);
            _chipsT.AddComponent<LayoutElement>().flexibleWidth = 0f;
            _chipT = Holder(templates, "Chip", 0f, new RectOffset(18, 18, 6, 6), TextAnchor.MiddleCenter);
            Image ground = _chipT.AddComponent<Image>();
            ground.sprite = _round;
            ground.type = _round != null ? Image.Type.Sliced : Image.Type.Simple;
            ground.raycastTarget = false;
            Round(ground, RloLookRules.ChipSize * 1.25f + 12f);
            GameObject chipWords = Words(_chipT.transform, "Text", RloLookRules.ChipSize, _accent, FontStyles.Bold | FontStyles.UpperCase);
            var chipText = chipWords.GetComponent<TMP_Text>();
            chipText.characterSpacing = RloLookRules.ChipTracking;
            chipText.textWrappingMode = TextWrappingModes.NoWrap;
            chipText.alignment = TextAlignmentOptions.Center;

            // Section card
            _groupT = Column(templates, "Group",
                new RectOffset((int)RloLeftPaneRules.GroupPadX, (int)RloLeftPaneRules.GroupPadX, (int)RloLeftPaneRules.GroupPadTop, (int)RloLeftPaneRules.GroupPadBottom),
                RloLeftPaneRules.GroupSpacing);
            Image card = _groupT.AddComponent<Image>();
            card.sprite = _round;
            card.type = _round != null ? Image.Type.Sliced : Image.Type.Simple;
            card.color = Color.Lerp(_rule, Color.white, 0.8f);
            card.raycastTarget = false;
            Round(card, 48f);
            GameObject heading = Words(_groupT.transform, "Heading", RloLookRules.HeadingSize, _muted, FontStyles.SmallCaps | FontStyles.Bold);
            var headingText = heading.GetComponent<TMP_Text>();
            headingText.characterSpacing = RloLookRules.HeadingTracking;
            headingText.lineSpacing = 0f;
            if (_headingFont != null) headingText.font = _headingFont;
            Bar(_groupT.transform, "Rule", null, _rule, RloLookRules.RuleHeight);

            // Row (label + value)
            _rowT = Holder(templates, "Row", RloLeftPaneRules.RowGap, new RectOffset(0, 0, 0, 0), TextAnchor.UpperLeft);
            Words(_rowT.transform, "Label", RloLookRules.LabelSize, _muted, FontStyles.Normal);
            GameObject value = Words(_rowT.transform, "Value", RloLookRules.BodySize, _ink, _medium ? FontStyles.Normal : FontStyles.Bold);
            var valueText = value.GetComponent<TMP_Text>();
            valueText.alignment = TextAlignmentOptions.TopRight;
            if (_medium) valueText.fontWeight = FontWeight.Medium;
            _rowT.transform.GetChild(0).gameObject.AddComponent<LayoutElement>().flexibleWidth = 0f;
            var valueSize = value.AddComponent<LayoutElement>();
            valueSize.minWidth = 0f;
            valueSize.flexibleWidth = 1f;

            // Row pair
            _pairT = Holder(templates, "RowPair", RloLeftPaneRules.PairGap, new RectOffset(0, 0, 0, 0), TextAnchor.UpperLeft);
            for (int i = 0; i < 2; i++)
            {
                GameObject half = UnityEngine.Object.Instantiate(_rowT, _pairT.transform, false);
                half.name = "Half";
                var share = half.AddComponent<LayoutElement>();
                share.minWidth = share.preferredWidth = 0f;
                share.flexibleWidth = 1f;
            }

            // Meter
            _meterT = Column(templates, "Meter", new RectOffset(0, 0, 0, 0), 8f);
            UnityEngine.Object.Instantiate(_rowT, _meterT.transform, false).name = "Row";
            Image track = Bar(_meterT.transform, "Track", _round, Color.Lerp(_rule, Color.white, 0.35f), RloLookRules.MeterHeight);
            Round(track, RloLookRules.MeterHeight);
            Image fill = Picture(track.transform, "Fill", _round, _good);
            Round(fill, RloLookRules.MeterHeight);
            var fillRect = (RectTransform)fill.transform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;

            // Check
            _checkT = Holder(templates, "Check", 14f, new RectOffset(0, 0, 0, 0), TextAnchor.UpperLeft);
            Image tick = Picture(_checkT.transform, "Mark", _tick ?? _round, _good);
            tick.preserveAspect = true;
            tick.type = Image.Type.Simple;
            var tickSize = tick.GetComponent<LayoutElement>();
            tickSize.ignoreLayout = false;
            tickSize.minWidth = tickSize.preferredWidth = RloLookRules.MarkSize;
            tickSize.minHeight = tickSize.preferredHeight = RloLookRules.BodySize * 1.3f;
            tickSize.flexibleWidth = 0f;
            GameObject words = Words(_checkT.transform, "Text", RloLookRules.BodySize, _ink, FontStyles.Normal);
            var wordsSize = words.AddComponent<LayoutElement>();
            wordsSize.minWidth = 0f;
            wordsSize.flexibleWidth = 1f;
        }

        private void Keep(Transform templates)
        {
            var holder = new GameObject("Parked", typeof(RectTransform));
            holder.transform.SetParent(templates, false);
            _parked = holder.transform;
            _lineColour = _bodyT.GetComponent<TMP_Text>().color;
            _checkColour = _checkT.transform.Find("Text").GetComponent<TMP_Text>().color;
            var mark = _checkT.transform.Find("Mark").GetComponent<Image>();
            _checkMarkSprite = mark.sprite;
            _checkMarkColour = mark.color;
        }

        private void Frame(Transform whiteBox, ScrollRect? style)
        {
            var layout = whiteBox.GetComponent<VerticalLayoutGroup>();
            if (layout == null)
            {
                _content = whiteBox;
                _contentRect = whiteBox as RectTransform;
                return;
            }
            var fitter = whiteBox.GetComponent<ContentSizeFitter>();
            if (fitter != null) fitter.enabled = false;

            layout.padding = new RectOffset(RloLeftPaneRules.PadLeft, RloLeftPaneRules.PadRight, RloLeftPaneRules.PadTop, RloLeftPaneRules.PadBottom);
            layout.spacing = 0f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            _head = Column(whiteBox, "Head", new RectOffset(0, RloLeftPaneRules.Gutter, 0, 10), 2f).transform;
            MakeBody(whiteBox, style);
            GameObject foot = Column(whiteBox, "Foot", new RectOffset(0, RloLeftPaneRules.Gutter, 14, 0), 4f);
            _foot = foot.transform;
            Hairline(_foot);
            _head.gameObject.SetActive(false);
            _foot.gameObject.SetActive(false);
        }

        private void MakeBody(Transform whiteBox, ScrollRect? style)
        {
            var body = new GameObject("Body", typeof(RectTransform), typeof(LayoutElement), typeof(ScrollRect));
            body.transform.SetParent(whiteBox, false);
            var size = body.GetComponent<LayoutElement>();
            size.minHeight = 0f;
            size.preferredHeight = 0f;
            size.flexibleHeight = 1f;

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            viewport.transform.SetParent(body.transform, false);
            _viewport = (RectTransform)viewport.transform;
            _viewport.anchorMin = Vector2.zero;
            _viewport.anchorMax = Vector2.one;
            _viewport.pivot = new Vector2(0f, 1f);
            _viewport.offsetMin = _viewport.offsetMax = Vector2.zero;
            var catcher = viewport.GetComponent<Image>();
            catcher.color = new Color(0f, 0f, 0f, 0f);
            catcher.raycastTarget = true;

            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(_viewport, false);
            _content = content.transform;
            _contentRect = (RectTransform)_content;
            _contentRect.anchorMin = new Vector2(0f, 1f);
            _contentRect.anchorMax = new Vector2(1f, 1f);
            _contentRect.pivot = new Vector2(0.5f, 1f);
            _contentRect.anchoredPosition = Vector2.zero;
            _contentRect.sizeDelta = Vector2.zero;

            var stack = content.GetComponent<VerticalLayoutGroup>();
            stack.padding = new RectOffset(0, RloLeftPaneRules.Gutter, 4, 28);
            stack.spacing = RloLeftPaneRules.BodySpacing;
            stack.childAlignment = TextAnchor.UpperLeft;
            stack.childControlWidth = true;
            stack.childControlHeight = true;
            stack.childForceExpandWidth = true;
            stack.childForceExpandHeight = false;

            var fit = content.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scroll = body.GetComponent<ScrollRect>();
            _scroll.viewport = _viewport;
            _scroll.content = _contentRect;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = style != null ? style.movementType : ScrollRect.MovementType.Clamped;
            _scroll.elasticity = style != null ? style.elasticity : 0.1f;
            _scroll.inertia = style != null && style.inertia;
            _scroll.decelerationRate = style != null ? style.decelerationRate : 0.135f;
            _scroll.scrollSensitivity = style != null && style.scrollSensitivity > 0f ? style.scrollSensitivity : 40f;
            CopyBar(body.transform, style != null ? style.verticalScrollbar : null);
        }

        private void CopyBar(Transform body, Scrollbar? source)
        {
            if (source == null || _scroll == null) return;
            try
            {
                GameObject copy = UnityEngine.Object.Instantiate(source.gameObject, body, false);
                copy.name = "ScrollBar";
                foreach (MonoBehaviour s in copy.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    string? ns = s != null ? s.GetType().Namespace : null;
                    if (s != null && (ns == null || !ns.StartsWith("UnityEngine", StringComparison.Ordinal)))
                        UnityEngine.Object.DestroyImmediate(s);
                }
                var element = copy.GetComponent<LayoutElement>() ?? copy.AddComponent<LayoutElement>();
                element.ignoreLayout = true;
                var rect = (RectTransform)copy.transform;
                rect.anchorMin = new Vector2(1f, 0f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(1f, 0.5f);
                rect.anchoredPosition = new Vector2(-(RloLeftPaneRules.Gutter - RloLeftPaneRules.BarWidth) * 0.5f, 0f);
                rect.sizeDelta = new Vector2(RloLeftPaneRules.BarWidth, -8f);
                Scrollbar? bar = copy.GetComponent<Scrollbar>();
                if (bar == null) { UnityEngine.Object.DestroyImmediate(copy); return; }
                bar.onValueChanged = new Scrollbar.ScrollEvent();
                var track = copy.GetComponent<Image>();
                if (track != null) track.color = Color.Lerp(_rule, Color.white, 0.4f);
                var handle = bar.handleRect != null ? bar.handleRect.GetComponent<Image>() : null;
                if (handle != null) handle.color = _muted;
                _scroll.verticalScrollbar = bar;
                _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
                copy.SetActive(true);
            }
            catch { }
        }

        private void Hairline(Transform under)
        {
            Image line = Picture(under, HairlineName, null, _rule);
            var rect = (RectTransform)line.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(-RloLeftPaneRules.Gutter, RloLookRules.RuleHeight);
        }

        // ---------------- PUBLIC WRITING API ----------------

        public void Clear()
        {
            _headerRow = null;
            _chips = null;
            _chipsWidth = 0f;
            _chipsBelow = false;
            _group = null;
            _bodyStarted = false;
            _footMade = false;

            _lastKey = _pageKey;
            _pageKey = null;
            _lastY = _scroll != null && _contentRect != null ? _contentRect.anchoredPosition.y : 0f;

            for (int i = _live.Count - 1; i >= 0; i--)
            {
                if (_live[i] != null) Park(_live[i], _liveFrom[i]);
            }
            _live.Clear();
            _liveFrom.Clear();
            Sweep(_head);
            Sweep(_content);
            Sweep(_foot);
        }

        public TMP_Text Header(string words)
        {
            EndSection();
            GameObject header = Add(_headerT, Head());
            header.transform.Find("Accent").GetComponent<Image>().color = _accent;
            var title = header.transform.Find("Title").GetComponent<TMP_Text>();
            title.text = words ?? string.Empty;
            if (_pageKey == null) _pageKey = title.text;
            _headerRow = header.transform;
            _chips = null;
            _chipsWidth = 0f;
            _chipsBelow = false;
            return title;
        }

        public void Title(string words) => Header(words);

        public TMP_Text Subtitle(string words) => Text(_subT, words, Head(), false);

        public TMP_Text Chip(string words, RloCellTone tone = RloCellTone.Plain)
        {
            words ??= string.Empty;
            if (_chips == null)
            {
                if (_headerRow != null)
                {
                    _chips = Add(_chipsT, _headerRow).transform;
                }
                else
                {
                    _chips = Add(_chipsT, Body()).transform;
                    var line = _chips.GetComponent<HorizontalLayoutGroup>();
                    line.childAlignment = TextAnchor.UpperLeft;
                    line.padding = new RectOffset(0, 0, 0, 0);
                    _chipsBelow = true;
                }
            }
            GameObject chip = Add(_chipT, _chips);
            Color paint = Paint(tone);
            chip.GetComponent<Image>().color = new Color(paint.r, paint.g, paint.b, 0.16f);
            var text = chip.transform.Find("Text").GetComponent<TMP_Text>();
            text.color = tone == RloCellTone.Plain ? _accent : Ink(tone);
            text.text = words;
            if (!_chipsBelow)
            {
                _chipsWidth += text.preferredWidth + 36f + (_chipsWidth > 0f ? 10f : 0f);
                var size = _chips.GetComponent<LayoutElement>();
                size.minWidth = size.preferredWidth = _chipsWidth;
                if (RloLeftPaneRules.ChipsBelow(_chipsWidth, Room())) ChipsUnder();
            }
            return text;
        }

        private void ChipsUnder()
        {
            Transform? row = _headerRow;
            _chipsBelow = true;
            if (row == null || row.parent == null || _chips == null) return;
            _chips.SetParent(row.parent, false);
            _chips.SetSiblingIndex(row.GetSiblingIndex() + 1);
            var size = _chips.GetComponent<LayoutElement>();
            size.minWidth = size.preferredWidth = -1f;
            var line = _chips.GetComponent<HorizontalLayoutGroup>();
            line.childAlignment = TextAnchor.UpperLeft;
            line.padding = new RectOffset(0, 0, 4, 0);
        }

        public Transform SectionWords(string words)
        {
            EndSection();
            _bodyStarted = true;
            GameObject card = Add(_groupT, _content);
            _group = card.transform;
            RloUiClone.Words(card.transform.Find("Heading"), words);
            return card.transform;
        }

        public void EndSection()
        {
            _group = null;
            _headerRow = null;
        }

        public TMP_Text RowWords(string label, string value, RloCellTone tone = RloCellTone.Plain)
        {
            GameObject row = Add(_rowT);
            return Fill(row.transform, RloLookRules.Label(label), value ?? string.Empty, tone, Room(), out _, out _);
        }

        public TMP_Text MeterWords(string label, float share, string figure, RloCellTone tone = RloCellTone.Plain)
        {
            GameObject meter = Add(_meterT);
            TMP_Text value = Fill(meter.transform.GetChild(0), RloLookRules.Label(label), figure ?? string.Empty, tone, Room(), out _, out _);
            var fill = (RectTransform)meter.transform.Find("Track/Fill");
            float f = RloLookRules.Clamp(share);
            fill.anchorMax = new Vector2(f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var paint = fill.GetComponent<Image>();
            paint.color = Paint(tone == RloCellTone.Plain ? RloCellTone.Green : tone);
            paint.enabled = f > 0f;
            return value;
        }

        public TMP_Text Check(string words, bool met)
        {
            GameObject check = Add(_checkT);
            var text = check.transform.Find("Text").GetComponent<TMP_Text>();
            text.text = words ?? string.Empty;
            var mark = check.transform.Find("Mark").GetComponent<Image>();
            if (met && _tick != null)
            {
                mark.color = Ink(RloCellTone.Green);
                return text;
            }
            mark.sprite = _round;
            mark.color = met ? Ink(RloCellTone.Green) : _bad;
            mark.rectTransform.localScale = new Vector3(0.5f, 0.5f, 1f);
            if (!met) text.color = _bad;
            return text;
        }

        public TMP_Text Line(string words, RloCellTone tone = RloCellTone.Plain)
        {
            TMP_Text text = Text(_bodyT, words);
            if (tone != RloCellTone.Plain) text.color = Ink(tone);
            return text;
        }

        public TMP_Text Note(string words) => Text(_noteT, words);

        public TMP_InputField NumberInput(string label, int currentValue, string placeholder, Action<int> onCommitted)
        {
            Transform parent = Body();
            GameObject row = Holder(parent, "NumberInputRow", RloLeftPaneRules.RowGap, new RectOffset(0, 0, 4, 4), TextAnchor.MiddleLeft);

            GameObject lblObj = Words(row.transform, "Label", RloLookRules.LabelSize, _muted, FontStyles.Normal);
            var lblText = lblObj.GetComponent<TMP_Text>();
            lblText.text = RloLookRules.Label(label);
            lblText.alignment = TextAlignmentOptions.MidlineLeft;
            var lblSize = lblObj.AddComponent<LayoutElement>();
            lblSize.minWidth = 0f;
            lblSize.flexibleWidth = 1f;

            var fieldGo = new GameObject("InputField", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            fieldGo.transform.SetParent(row.transform, false);
            var fieldSize = fieldGo.GetComponent<LayoutElement>();
            fieldSize.minWidth = 150f;
            fieldSize.preferredWidth = 170f;
            fieldSize.minHeight = 46f;
            fieldSize.preferredHeight = 46f;
            fieldSize.flexibleWidth = 0f;

            var bg = fieldGo.GetComponent<Image>();
            bg.sprite = _round;
            bg.type = _round != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = Color.white;
            bg.raycastTarget = true;
            Round(bg, 46f);

            var outline = fieldGo.AddComponent<Outline>();
            outline.effectColor = _rule;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var textArea = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            textArea.transform.SetParent(fieldGo.transform, false);
            var areaRect = (RectTransform)textArea.transform;
            areaRect.anchorMin = Vector2.zero;
            areaRect.anchorMax = Vector2.one;
            areaRect.offsetMin = new Vector2(12f, 4f);
            areaRect.offsetMax = new Vector2(-12f, -4f);

            GameObject phObj = Words(textArea.transform, "Placeholder", RloLookRules.BodySize, _muted, FontStyles.Italic);
            var phText = phObj.GetComponent<TMP_Text>();
            phText.text = placeholder ?? string.Empty;
            phText.alignment = TextAlignmentOptions.MidlineRight;
            phText.textWrappingMode = TextWrappingModes.NoWrap;
            phText.overflowMode = TextOverflowModes.Ellipsis;
            phText.richText = false;
            var phRect = (RectTransform)phObj.transform;
            phRect.anchorMin = Vector2.zero;
            phRect.anchorMax = Vector2.one;
            phRect.offsetMin = phRect.offsetMax = Vector2.zero;

            GameObject txtObj = Words(textArea.transform, "Text", RloLookRules.BodySize, _ink, _medium ? FontStyles.Normal : FontStyles.Bold);
            var txtComp = txtObj.GetComponent<TMP_Text>();
            txtComp.text = string.Empty;
            txtComp.alignment = TextAlignmentOptions.MidlineRight;
            txtComp.textWrappingMode = TextWrappingModes.NoWrap;
            txtComp.overflowMode = TextOverflowModes.Overflow;
            txtComp.richText = false;
            if (_medium) txtComp.fontWeight = FontWeight.Medium;
            var txtRect = (RectTransform)txtObj.transform;
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = txtRect.offsetMax = Vector2.zero;

            var input = fieldGo.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = areaRect;
            input.textComponent = txtComp;
            input.placeholder = phText;
            input.contentType = TMP_InputField.ContentType.IntegerNumber;
            input.characterLimit = 6;
            input.caretWidth = 2;
            input.customCaretColor = true;
            input.caretColor = _ink;
            input.selectionColor = new Color(_accent.r, _accent.g, _accent.b, 0.25f);
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.text = currentValue > 0 ? currentValue.ToString() : string.Empty;

            var colors = input.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.96f, 0.98f, 1f, 1f);
            colors.selectedColor = new Color(0.93f, 0.97f, 1f, 1f);
            colors.pressedColor = new Color(0.93f, 0.97f, 1f, 1f);
            input.colors = colors;

            input.onEndEdit.AddListener(raw =>
            {
                RloUiClone.Safe(() =>
                {
                    int parsed = 0;
                    if (!string.IsNullOrWhiteSpace(raw) && int.TryParse(raw.Trim(), out int v))
                        parsed = Math.Max(0, v);
                    if (parsed != currentValue)
                        onCommitted?.Invoke(parsed);
                });
            });

            return input;
        }

        public TMP_Text GuideLink(string pageWords)
        {
            EndSection();
            string words = "คู่มือ: <b>" + pageWords + "</b>";
            if (_footMade) return Note(words);
            _footMade = true;
            return Text(_guideT, words, _foot);
        }

        public Transform ButtonRow(Transform? parent = null)
        {
            if (parent == null) EndSection();
            GameObject row = Add(_buttons, parent);
            var flow = row.GetComponent<RloButtonFlow>();
            if (flow != null)
            {
                flow.Begin();
                return row.transform;
            }
            for (int i = 0; i < row.transform.childCount; i++)
                row.transform.GetChild(i).gameObject.SetActive(false);
            return row.transform;
        }

        public static Button? Button(Transform? row, int kind, string label, Action click, bool interactable = true)
        {
            if (row == null || row.childCount == 0) return null;
            var flow = row.GetComponent<RloButtonFlow>();
            Transform? child = flow != null ? flow.Take(kind, label) : row.GetChild(Mathf.Clamp(kind, 0, row.childCount - 1));
            if (child == null) return null;
            child.gameObject.SetActive(true);
            var text = child.GetComponentInChildren<TMP_Text>(true);
            if (text != null) RloUiClone.Words(text, label);
            Button? button = RloUiClone.Rewire(child, click);
            if (button != null) button.interactable = interactable;
            return button;
        }

        public void Done()
        {
            MoveFoot();
            if (_head != null) _head.gameObject.SetActive(_head.childCount > 0);
            if (_foot != null) _foot.gameObject.SetActive(_foot.childCount > 1);
            if (_scroll != null && _contentRect != null)
            {
                float y = RloLeftPaneRules.KeepOffset(RloLeftPaneRules.SamePage(_lastKey, _pageKey), _lastY, float.MaxValue, 0f);
                _contentRect.anchoredPosition = new Vector2(_contentRect.anchoredPosition.x, y);
                _scroll.StopMovement();
            }
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)_box);
        }

        // ---------------- INTERNALS ----------------

        private Transform Body()
        {
            _bodyStarted = true;
            return _group != null ? _group : _content!;
        }

        private Transform Head() => _head != null && !_bodyStarted ? _head : Body();

        private bool Ours(Transform? place) =>
            place != null && (place == _head || place == _content || place == _foot || place == _group);

        private float Room()
        {
            float gutter = _head != null ? RloLeftPaneRules.Gutter : 0f;
            float width = _contentRect != null ? _contentRect.rect.width : 0f;
            float room = width > 200f ? width - gutter : RloLeftPaneRules.DefaultRoom;
            return _group != null ? room - 2f * RloLeftPaneRules.GroupPadX : room;
        }

        private TMP_Text Text(GameObject template, string words, Transform? parent = null, bool endsHeader = true)
        {
            if (endsHeader) _headerRow = null;
            GameObject made = Add(template, parent);
            var text = made.GetComponent<TMP_Text>();
            text.text = words ?? string.Empty;
            return text;
        }

        private TMP_Text Fill(Transform row, string label, string value, RloCellTone tone, float room, out float labelWidth, out float valueWidth)
        {
            var name = row.GetChild(0).GetComponent<TMP_Text>();
            var figure = row.GetChild(1).GetComponent<TMP_Text>();
            bool named = label.Length > 0;
            name.gameObject.SetActive(named);
            name.text = label;
            figure.text = value;
            figure.color = Ink(tone);
            labelWidth = named ? name.preferredWidth + RloLeftPaneRules.Slack : 0f;
            valueWidth = value.Length > 0 ? figure.preferredWidth + RloLeftPaneRules.Slack : 0f;
            var size = name.GetComponent<LayoutElement>();
            size.minWidth = size.preferredWidth = RloLeftPaneRules.LabelWidth(labelWidth, valueWidth, room, RloLeftPaneRules.RowGap);
            return figure;
        }

        private GameObject Add(GameObject template, Transform? parent = null)
        {
            Transform target = parent ?? Body();
            bool kept = Kept(template) && Ours(target);
            GameObject? made = kept ? Reuse(template, target) : null;
            if (made == null)
            {
                made = UnityEngine.Object.Instantiate(template, target, false);
                made.name = template.name;
                made.SetActive(true);
            }
            if (kept)
            {
                _live.Add(made);
                _liveFrom.Add(template);
            }
            return made;
        }

        private bool Kept(GameObject? template) =>
            template != null && _parked != null &&
            (template == _bodyT || template == _subT || template == _noteT || template == _headerT ||
             template == _groupT || template == _rowT || template == _pairT || template == _meterT ||
             template == _checkT || template == _guideT || template == _buttons);

        private GameObject? Reuse(GameObject template, Transform target)
        {
            if (!_spare.TryGetValue(template, out List<GameObject>? spare)) return null;
            while (spare.Count > 0)
            {
                GameObject part = spare[spare.Count - 1];
                spare.RemoveAt(spare.Count - 1);
                if (part == null) continue;
                part.transform.SetParent(target, false);
                if (!part.activeSelf) part.SetActive(true);
                return part;
            }
            return null;
        }

        private void Park(GameObject part, GameObject template)
        {
            if (template == _bodyT) part.GetComponent<TMP_Text>().color = _lineColour;
            else if (template == _headerT)
            {
                Transform? chips = part.transform.Find("Chips");
                if (chips != null) { chips.gameObject.SetActive(false); chips.SetParent(null, false); UnityEngine.Object.Destroy(chips.gameObject); }
            }
            else if (template == _checkT)
            {
                part.transform.Find("Text").GetComponent<TMP_Text>().color = _checkColour;
                var mark = part.transform.Find("Mark").GetComponent<Image>();
                mark.sprite = _checkMarkSprite;
                mark.color = _checkMarkColour;
                mark.rectTransform.localScale = Vector3.one;
            }
            else if (template == _groupT || template == _pairT || template == _buttons)
            {
                for (int i = part.transform.childCount - 1; i >= template.transform.childCount; i--)
                {
                    GameObject added = part.transform.GetChild(i).gameObject;
                    added.SetActive(false);
                    added.transform.SetParent(null, false);
                    UnityEngine.Object.Destroy(added);
                }
            }
            part.transform.SetParent(_parked, false);
            if (!_spare.TryGetValue(template, out List<GameObject>? spare))
            {
                spare = new List<GameObject>(16);
                _spare[template] = spare;
            }
            spare.Add(part);
        }

        private static void Sweep(Transform? under)
        {
            if (under == null) return;
            for (int i = under.childCount - 1; i >= 0; i--)
            {
                Transform child = under.GetChild(i);
                if (child.name != "Background" && child.name != HairlineName)
                {
                    child.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(child.gameObject);
                }
            }
        }

        private void MoveFoot()
        {
            if (_foot == null) return;
            int n = _live.Count;
            if (_kinds.Length < n) { _kinds = new RloPartKind[n * 2]; _toFoot = new bool[n * 2]; }
            for (int i = 0; i < n; i++)
            {
                var t = _liveFrom[i];
                _kinds[i] = t == _buttons ? RloPartKind.Buttons
                    : (t == _bodyT || t == _noteT || t == _subT || t == _headerT || t == _guideT) ? RloPartKind.Light
                    : RloPartKind.Heavy;
            }
            if (RloLeftPaneRules.FootRows(_kinds, n, _toFoot) == 0) return;
            int at = 1;
            for (int i = 0; i < n; i++)
            {
                if (_toFoot[i] && _live[i] != null)
                {
                    _live[i].transform.SetParent(_foot, false);
                    _live[i].transform.SetSiblingIndex(at++);
                }
            }
        }

        private GameObject Words(Transform parent, string name, float size, Color colour, FontStyles style)
        {
            GameObject made = UnityEngine.Object.Instantiate(_line, parent, false);
            made.name = name;
            Plain(made);
            var text = made.GetComponent<TMP_Text>();
            text.fontSize = size;
            text.color = colour;
            text.fontStyle = style;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.margin = Vector4.zero;
            text.lineSpacing = RloLookRules.LineSpacing;
            text.paragraphSpacing = 0f;
            text.richText = true;
            return made;
        }

        private static void Plain(GameObject made)
        {
            var localised = made.GetComponent<TextLocalizationComponent>();
            if (localised != null) UnityEngine.Object.DestroyImmediate(localised);
        }

        private static GameObject Column(Transform parent, string name, RectOffset padding, float spacing)
        {
            var made = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            made.transform.SetParent(parent, false);
            var group = made.GetComponent<VerticalLayoutGroup>();
            group.padding = padding;
            group.spacing = spacing;
            group.childAlignment = TextAnchor.UpperLeft;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
            return made;
        }

        private static GameObject Holder(Transform parent, string name, float spacing, RectOffset padding, TextAnchor align)
        {
            var made = new GameObject(name, typeof(RectTransform));
            made.transform.SetParent(parent, false);
            var group = made.AddComponent<HorizontalLayoutGroup>();
            group.spacing = spacing;
            group.padding = padding;
            group.childAlignment = align;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;
            return made;
        }

        private static Image Picture(Transform parent, string name, Sprite? sprite, Color colour)
        {
            var made = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            made.transform.SetParent(parent, false);
            made.GetComponent<LayoutElement>().ignoreLayout = true;
            var image = made.GetComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        private static void Pin(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 at, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
        }

        private static void Round(Image image, float height)
        {
            if (image.sprite == null || image.sprite.border.x <= 0f) return;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = Mathf.Max(0.01f, image.sprite.border.x * 2f / height);
        }

        private static Image Bar(Transform parent, string name, Sprite? sprite, Color colour, float height)
        {
            Image made = Picture(parent, name, sprite, colour);
            var size = made.GetComponent<LayoutElement>();
            size.ignoreLayout = false;
            size.minHeight = size.preferredHeight = height;
            size.flexibleWidth = 1f;
            return made;
        }
    }
}
