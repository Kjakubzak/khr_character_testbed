using System.Collections.Generic;
using KhrCharacterDebug;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Samples.Shared
{
    /// <summary>
    /// Builds a Screen-Space-Overlay uGUI control panel entirely in code (no prefabs needed). Controls are created
    /// with <see cref="DefaultControls"/> so their internal hierarchies (slider fill/handle, dropdown template,
    /// scroll view viewport) are always correctly wired, then appended as rows to a scrollable column and styled with
    /// the shared <see cref="KhrDebugTheme"/> (the same look as the semantic Debug panel). The overlay canvas renders
    /// identically on Built-in, URP, and HDRP.
    /// </summary>
    public class DemoUiBuilder : MonoBehaviour
    {
        /// <summary>Parent for appended rows (the scroll view's content).</summary>
        public RectTransform Content { get; private set; }

        /// <summary>The root panel RectTransform (top-left by default); expose it so callers can re-dock the panel.</summary>
        public RectTransform Panel { get; private set; }

        /// <summary>The panel's title bar.</summary>
        public RectTransform TitleBar { get; private set; }

        /// <summary>Shows or hides the whole panel as <see cref="UiVisibility"/> says; the panel is never deactivated.</summary>
        public CanvasGroup Group { get; private set; }

        private string _visibilityId = UiVisibility.ScenePanel;

        /// <summary>The panel's id in <see cref="UiVisibility"/>; every builder is a scene panel unless its owner says otherwise.</summary>
        public string VisibilityId
        {
            get => _visibilityId;
            set
            {
                _visibilityId = value;
                ApplyVisibility();
            }
        }

        private static readonly List<DemoUiBuilder> LiveBuilders = new List<DemoUiBuilder>();

        /// <summary>Every built panel that is not destroyed.</summary>
        public static IReadOnlyList<DemoUiBuilder> Live
        {
            get
            {
                LiveBuilders.RemoveAll(b => b == null);
                return LiveBuilders;
            }
        }

        /// <summary>
        /// A scene's own panel (built without an explicit size): the sample host docks it at the top of the left
        /// column. A panel built with a size is placed by its owner.
        /// </summary>
        public bool IsScenePanel { get; private set; }

        /// <summary>What the rail's "&lt; Hub" button does; null leaves the button out.</summary>
        public UnityAction HubAction { get; set; }

        private void OnEnable()
        {
            UiVisibility.Changed += ApplyVisibility;
            ApplyVisibility();
        }

        private void OnDisable() => UiVisibility.Changed -= ApplyVisibility;

        private void OnDestroy() => LiveBuilders.Remove(this);

        private void ApplyVisibility() => UiVisibility.Apply(Group, _visibilityId);

        /// <summary>The size of a panel created without one: every scene's own panel, top-left.</summary>
        public static readonly Vector2 DefaultPanelSize = new Vector2(340f, 480f);

        private DefaultControls.Resources _res;

        private const int FontSize = SemanticDebugStyle.Panel.FontSize;
        private const float RowHeight = KhrDebugTheme.ControlHeight;
        private const float LabelWidth = 120f;
        private const float ControlWidth = 150f;

        // Labels created in the plain label colour; Debug mode re-tints only these, never a caller's own colour.
        private readonly List<Text> _plainLabels = new List<Text>();
        private static bool _debugTint;

        /// <summary>
        /// While the semantic Debug mode is on, ordinary labels turn light grey so white never reads as file data.
        /// Setting it re-tints every panel's plain labels.
        /// </summary>
        public static bool DebugTint
        {
            get => _debugTint;
            set
            {
                if (_debugTint == value) return;
                var from = PlainLabelColor;
                _debugTint = value;
                var to = PlainLabelColor;
                foreach (var builder in KhrFind.All<DemoUiBuilder>(includeInactive: true))
                    if (builder != null) builder.Retint(from, to);
            }
        }

        public static Color PlainLabelColor => _debugTint ? KhrDebugTheme.TextSecondary : KhrDebugTheme.TextPrimary;

        private void Retint(Color from, Color to)
        {
            foreach (var label in _plainLabels)
                if (label != null && label.color == from) label.color = to;
        }

        /// <summary>
        /// Create a panel on a fresh GameObject with a title and a scrollable body. The panel goes in the scene of
        /// <paramref name="owner"/> when given (else the active scene), so an additively loaded scene's panels unload
        /// with it and its <c>SemanticDebugHost</c> docks them.
        /// </summary>
        public static DemoUiBuilder Create(string title, Vector2 panelSize = default, Component owner = null)
        {
            var go = new GameObject("DemoUI");
            // A scene that is unloading is no longer a move target.
            if (owner != null && owner.gameObject.scene.isLoaded) KhrFind.PlaceInSceneOf(go, owner.gameObject);
            var builder = go.AddComponent<DemoUiBuilder>();
            builder.IsScenePanel = panelSize == default;
            builder.Build(title, builder.IsScenePanel ? DefaultPanelSize : panelSize);
            return builder;
        }

        /// <summary>Build the canvas, panel, title, and scroll body. Called once by <see cref="Create"/>.</summary>
        public void Build(string title, Vector2 panelSize)
        {
            KhrDebugTheme.EnsureEventSystem();

            KhrDebugTheme.OverlayCanvas(gameObject, KhrDebugTheme.SortScene);
            Group = gameObject.AddComponent<CanvasGroup>();
            ApplyVisibility();

            // The shared shell, pinned to the top-left: drag the title bar to move it, the corner grip to resize it.
            var panelRt = KhrDebugTheme.PanelShell<DemoPanelDrag>(transform, title, false, out var titleBar, out _);
            panelRt.anchorMin = new Vector2(0f, 1f);
            panelRt.anchorMax = new Vector2(0f, 1f);
            panelRt.pivot = new Vector2(0f, 1f);
            panelRt.anchoredPosition = new Vector2(PanelLayout.Margin, -PanelLayout.Margin);
            panelRt.sizeDelta = panelSize;
            Panel = panelRt;
            TitleBar = titleBar;
            _collapse = TitleBarButton(titleBar, Glyph(false), () => RailExpanded = false);
            _collapse.gameObject.SetActive(false);
            if (!LiveBuilders.Contains(this)) LiveBuilders.Add(this);

            // Scroll body fills the remaining height.
            var scrollGo = DefaultControls.CreateScrollView(_res);
            scrollGo.name = "ScrollView";
            var scrollRt = (RectTransform)scrollGo.transform;
            scrollRt.SetParent(panelRt, false);
            var scrollLe = scrollGo.AddComponent<LayoutElement>();
            scrollLe.flexibleWidth = 1f;
            scrollLe.flexibleHeight = 1f;

            _scrollView = scrollGo;
            var scrollRect = scrollGo.GetComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            KhrDebugTheme.StyleScrollView(scrollRect);

            Content = scrollRect.content;
            Content.anchorMin = new Vector2(0f, 1f);
            Content.anchorMax = new Vector2(1f, 1f);
            Content.pivot = new Vector2(0.5f, 1f);

            var contentLayout = Content.gameObject.AddComponent<VerticalLayoutGroup>();
            contentLayout.padding = new RectOffset(0, 8, 0, 4);
            contentLayout.spacing = 4f;
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;

            var fitter = Content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ApplyFont(gameObject);
        }

        // ── Docking ────────────────────────────────────────────────────

        private GameObject _scrollView;
        private Button _collapse;
        private RectTransform _railColumn;
        private bool _rail;
        private bool _railExpanded;
        private bool _docked;
        private Rect _dockColumn;
        private bool _dockFit;
        private Vector2 _dockedPosition;
        private Vector2 _dockedSize;

        /// <summary>
        /// The panel's height when every row shows: shell padding, title bar, spacing and the measured rows. A
        /// collapsed rail measures its buttons instead.
        /// </summary>
        public float PreferredHeight
        {
            get
            {
                var layout = Panel != null ? Panel.GetComponent<VerticalLayoutGroup>() : null;
                if (layout == null) return 0f;
                float body = Rail && !RailExpanded
                    ? (_railColumn != null ? LayoutUtility.GetPreferredHeight(_railColumn) : 0f)
                    : KhrDebugTheme.TitleBarHeight + layout.spacing + (Content != null ? Content.rect.height : 0f);
                return layout.padding.vertical + body;
            }
        }

        /// <summary>
        /// Places the panel at the top-left of <paramref name="column"/> (canvas units from the canvas's top-left),
        /// as wide as the column and, with <paramref name="fitContent"/>, only as tall as its rows up to the column
        /// height. Called every frame by its host: a panel the user moved or resized keeps that place until the
        /// column changes (for example on a screen resize).
        /// </summary>
        public void Dock(Rect column, bool fitContent = true)
        {
            if (Panel == null) return;
            bool columnChanged = !_docked || column != _dockColumn || fitContent != _dockFit;
            bool userMoved = _docked && (Panel.anchoredPosition != _dockedPosition || Panel.sizeDelta != _dockedSize);
            if (userMoved && !columnChanged) return;
            float height = fitContent ? Mathf.Min(Mathf.Ceil(PreferredHeight), column.height) : column.height;
            var position = new Vector2(column.x, -column.y);
            var size = new Vector2(column.width, Mathf.Max(0f, height));
            _docked = true;
            _dockColumn = column;
            _dockFit = fitContent;
            _dockedPosition = position;
            _dockedSize = size;
            Panel.anchorMin = Panel.anchorMax = Panel.pivot = new Vector2(0f, 1f);
            if (Panel.anchoredPosition != position) Panel.anchoredPosition = position;
            if (Panel.sizeDelta != size) Panel.sizeDelta = size;
        }

        /// <summary>
        /// The layout solver's step 3: the panel collapses to a narrow rail that holds only "&lt; Hub" (when
        /// <see cref="HubAction"/> is set) and an expand button.
        /// </summary>
        public bool Rail
        {
            get => _rail;
            set
            {
                if (_rail == value) return;
                _rail = value;
                if (!value) _railExpanded = false;
                ApplyRail();
            }
        }

        /// <summary>While <see cref="Rail"/> is on: the user expanded the panel over the free centre.</summary>
        public bool RailExpanded
        {
            get => _railExpanded;
            set
            {
                if (_railExpanded == value) return;
                _railExpanded = value && _rail;
                ApplyRail();
            }
        }

        private void ApplyRail()
        {
            bool collapsed = _rail && !_railExpanded;
            if (collapsed && _railColumn == null) BuildRail();
            if (_railColumn != null) _railColumn.gameObject.SetActive(collapsed);
            if (TitleBar != null) TitleBar.gameObject.SetActive(!collapsed);
            if (_scrollView != null) _scrollView.SetActive(!collapsed);
            if (_collapse != null) _collapse.gameObject.SetActive(_rail && _railExpanded);
            var layout = Panel != null ? Panel.GetComponent<VerticalLayoutGroup>() : null;
            if (layout != null) layout.padding = collapsed ? new RectOffset(4, 4, 8, 8) : KhrDebugTheme.PanelPadding();
        }

        private void BuildRail()
        {
            var go = new GameObject("Rail", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            _railColumn = (RectTransform)go.transform;
            _railColumn.SetParent(Panel, false);
            var layout = go.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 4f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            if (HubAction != null) TitleBarButton(_railColumn, "< Hub", HubAction);
            TitleBarButton(_railColumn, Glyph(true), () => RailExpanded = true);
        }

        // "[>]" / "[<]" unless the font is known to draw the arrow glyphs.
        private static string Glyph(bool expand) =>
            SemanticDebugStyle.UseUnicodeGlyphs ? (expand ? "\u25BA" : "\u25C4") : (expand ? "[>]" : "[<]");

        private Button TitleBarButton(RectTransform parent, string caption, UnityAction onClick)
        {
            var go = DefaultControls.CreateButton(_res);
            go.name = "RailButton";
            ((RectTransform)go.transform).SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = RowHeight;
            le.minWidth = 28f;
            var button = go.GetComponent<Button>();
            KhrDebugTheme.StyleButton(button);
            var text = go.GetComponentInChildren<Text>(true);
            if (text != null)
            {
                text.text = caption;
                text.fontSize = KhrDebugTheme.TitleActionFontSize;
                text.supportRichText = false;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            if (onClick != null) button.onClick.AddListener(onClick);
            ApplyFont(go);
            return button;
        }

        /// <summary>Destroy all appended rows (used when rebuilding for a swapped character).</summary>
        public void ClearRows()
        {
            if (Content == null) return;
            for (int i = Content.childCount - 1; i >= 0; i--)
                Destroy(Content.GetChild(i).gameObject);
        }

        /// <summary>Append a read-only text row. Long text wraps to multiple lines so it stays fully visible.</summary>
        public Text AddLabel(string text)
        {
            var row = NewRow("LabelRow");
            var t = MakeText(row, text);
            // Labels wrap (MakeText defaults to single-line Overflow for controls' captions); a standalone label
            // must wrap and grow vertically so the full text is visible within the panel width instead of being
            // clipped where it overflows the panel's right edge.
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minHeight = RowHeight - 6f; // floor only; the row grows to the wrapped text's preferred height
            ApplyFont(t.gameObject);
            _plainLabels.Add(t);
            return t;
        }

        /// <summary>Append a section heading: the one heading style (14 px bold over a divider).</summary>
        public RectTransform AddSection(string title)
        {
            var header = KhrDebugTheme.SectionHeader(Content, title);
            ApplyFont(header.gameObject);
            return header;
        }

        /// <summary>
        /// Append a provenance row: the class chip first, then the wrapping text in the class colour (for example a
        /// [!] UNITY warning). It keeps its class colour while Debug mode tints plain labels.
        /// </summary>
        public Text AddClassRow(DebugClass cls, string text)
        {
            var row = NewRow("ClassRow");
            KhrDebugTheme.Chip(row, cls);
            var t = KhrDebugTheme.WrappingLabel(row, text, KhrDebugTheme.BodyFontSize, SemanticDebugStyle.TextColor(cls));
            t.gameObject.GetComponent<LayoutElement>().minHeight = RowHeight - 6f;
            return t;
        }

        /// <summary>Append a row of class chips, for example the Debug-mode legend.</summary>
        public RectTransform AddChipRow(IEnumerable<DebugClass> classes)
        {
            var row = NewRow("ChipRow");
            row.GetComponent<HorizontalLayoutGroup>().spacing = 4f;
            foreach (var cls in classes) KhrDebugTheme.Chip(row, cls);
            return row;
        }

        /// <summary>Append a full-width button.</summary>
        public Button AddButton(string label, UnityAction onClick)
        {
            var row = NewRow("ButtonRow");
            var go = DefaultControls.CreateButton(_res);
            go.name = "Button";
            ((RectTransform)go.transform).SetParent(row, false);
            var le = go.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minHeight = RowHeight;

            var caption = go.GetComponentInChildren<Text>(true);
            if (caption != null) caption.text = label;

            var button = go.GetComponent<Button>();
            KhrDebugTheme.StyleButton(button);
            if (onClick != null) button.onClick.AddListener(onClick);

            ApplyFont(go);
            return button;
        }

        /// <summary>Append a row of side-by-side buttons after an optional label; a click passes the button's index.</summary>
        public Button[] AddButtonRow(string label, IReadOnlyList<string> captions, UnityAction<int> onClick)
        {
            var row = NewRow("ButtonRow");
            row.GetComponent<HorizontalLayoutGroup>().spacing = 4f;
            if (!string.IsNullOrEmpty(label)) MakeRowLabel(row, label);
            var buttons = new Button[captions != null ? captions.Count : 0];
            for (int i = 0; i < buttons.Length; i++)
            {
                var go = DefaultControls.CreateButton(_res);
                go.name = "Button";
                ((RectTransform)go.transform).SetParent(row, false);
                var le = go.AddComponent<LayoutElement>();
                le.flexibleWidth = 1f;
                le.minHeight = RowHeight;
                var caption = go.GetComponentInChildren<Text>(true);
                if (caption != null)
                {
                    caption.text = captions[i];
                    caption.supportRichText = false;
                }
                var button = go.GetComponent<Button>();
                KhrDebugTheme.StyleButton(button);
                int index = i;
                if (onClick != null) button.onClick.AddListener(() => onClick(index));
                ApplyFont(go);
                buttons[i] = button;
            }
            return buttons;
        }

        /// <summary>Marks a button of a choice row as the selected one (<see cref="KhrDebugTheme.ChromeSelected"/>).</summary>
        public static void SetSelected(Button button, bool selected) => KhrDebugTheme.SetSelected(button, selected);

        /// <summary>Whether <see cref="SetSelected"/> marked the button.</summary>
        public static bool IsSelected(Button button) => KhrDebugTheme.IsSelected(button);

        /// <summary>Append a labelled slider.</summary>
        public Slider AddSlider(string label, UnityAction<float> onChanged, float min = 0f, float max = 1f, float value = 0f)
        {
            var row = NewRow("SliderRow");
            MakeRowLabel(row, label);

            var go = DefaultControls.CreateSlider(_res);
            go.name = "Slider";
            ((RectTransform)go.transform).SetParent(row, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = ControlWidth;
            le.minHeight = 18f;

            var slider = go.GetComponent<Slider>();
            KhrDebugTheme.StyleSlider(slider);
            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(Mathf.Clamp(value, min, max));
            if (onChanged != null) slider.onValueChanged.AddListener(onChanged);

            ApplyFont(go);
            return slider;
        }

        /// <summary>Append a labelled toggle (used for binary expressions).</summary>
        public Toggle AddToggle(string label, UnityAction<bool> onChanged, bool value = false)
        {
            var row = NewRow("ToggleRow");
            MakeRowLabel(row, label);

            var go = DefaultControls.CreateToggle(_res);
            go.name = "Toggle";
            ((RectTransform)go.transform).SetParent(row, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = 28f;
            le.minHeight = 20f;

            // The toggle ships its own label; clear it since the row already has one on the left.
            var inner = go.GetComponentInChildren<Text>(true);
            if (inner != null) inner.text = string.Empty;

            var toggle = go.GetComponent<Toggle>();
            // DefaultControls builds the toggle from an unpopulated Resources (white quads); the theme gives it a
            // rounded box with the control outline and a check mark so the checked state is visible.
            KhrDebugTheme.StyleToggle(toggle);
            toggle.SetIsOnWithoutNotify(value);
            if (onChanged != null) toggle.onValueChanged.AddListener(onChanged);

            ApplyFont(go);
            return toggle;
        }

        /// <summary>Append a labelled dropdown.</summary>
        public Dropdown AddDropdown(string label, System.Collections.Generic.List<string> options, UnityAction<int> onChanged, int value = 0)
        {
            var row = NewRow("DropdownRow");
            MakeRowLabel(row, label);

            // The theme's factory wires the caption and item texts, styles them, keeps file strings literal and clips
            // a long caption before the arrow.
            var dropdown = KhrDebugTheme.Dropdown(row);
            var go = dropdown.gameObject;
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = ControlWidth;
            le.flexibleWidth = 1f;   // fill the rest of the row so long option text has room
            le.minHeight = RowHeight;

            dropdown.ClearOptions();
            if (options != null && options.Count > 0)
            {
                dropdown.AddOptions(options);
                dropdown.SetValueWithoutNotify(Mathf.Clamp(value, 0, options.Count - 1));
            }
            if (onChanged != null) dropdown.onValueChanged.AddListener(onChanged);

            // Every dropdown Text (caption + the inactive popup item template) must not wrap or truncate — the
            // default template does, which on a narrow control shows blank text. A long caption is cut by a mask
            // before the arrow instead.
            foreach (var t in go.GetComponentsInChildren<Text>(true))
            {
                t.font = UiFont();
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.alignment = TextAnchor.MiddleLeft;
            }

            // Set the caption explicitly then refresh — Unity's Dropdown.Set only fires
            // RefreshShownValue when the value CHANGES, so an initial value of 0 can leave the
            // caption unpopulated on first setup.
            if (dropdown.captionText != null && options != null && options.Count > 0)
                dropdown.captionText.text = options[Mathf.Clamp(value, 0, options.Count - 1)];
            dropdown.RefreshShownValue();

            return dropdown;
        }

        /// <summary>Append a labelled single-line text input.</summary>
        public InputField AddInputField(string label, string value, UnityAction<string> onEndEdit)
        {
            var row = NewRow("InputRow");
            MakeRowLabel(row, label);

            var go = DefaultControls.CreateInputField(_res);
            go.name = "InputField";
            ((RectTransform)go.transform).SetParent(row, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = ControlWidth;
            le.minHeight = RowHeight;

            var field = go.GetComponent<InputField>();
            KhrDebugTheme.StyleInput(field);
            field.text = value ?? string.Empty;
            if (onEndEdit != null) field.onEndEdit.AddListener(onEndEdit);

            ApplyFont(go);
            return field;
        }

        private RectTransform NewRow(string name)
        {
            var row = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)row.transform;
            rt.SetParent(Content, false);

            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 6f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            var le = row.AddComponent<LayoutElement>();
            le.minHeight = RowHeight;
            le.flexibleWidth = 1f;
            return rt;
        }

        private void MakeRowLabel(RectTransform row, string label)
        {
            var t = MakeText(row, label);
            t.alignment = TextAnchor.MiddleLeft;
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = LabelWidth;
            le.flexibleWidth = 1f;
            le.minHeight = RowHeight - 6f;
            _plainLabels.Add(t);
        }

        private Text MakeText(Transform parent, string text)
        {
            var go = DefaultControls.CreateText(_res);
            go.name = "Text";
            ((RectTransform)go.transform).SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text ?? string.Empty;
            t.color = PlainLabelColor;
            t.fontSize = FontSize;
            t.alignment = TextAnchor.MiddleLeft;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            // Labels carry file strings (names, paths); a name such as "<color=red>" must render literally.
            t.supportRichText = false;
            return t;
        }

        private static Font UiFont() => KhrDebugTheme.Font != null ? KhrDebugTheme.Font : Font.CreateDynamicFontFromOSFont("Arial", FontSize);

        private static void ApplyFont(GameObject root)
        {
            var f = UiFont();
            if (f == null) return;
            foreach (var t in root.GetComponentsInChildren<Text>(true))
                if (t.font == null) t.font = f;
        }
    }
}
