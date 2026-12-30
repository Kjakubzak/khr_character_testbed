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

        private void OnEnable()
        {
            UiVisibility.Changed += ApplyVisibility;
            ApplyVisibility();
        }

        private void OnDisable() => UiVisibility.Changed -= ApplyVisibility;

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

        /// <summary>Create a panel on a fresh GameObject with a title and a scrollable body.</summary>
        public static DemoUiBuilder Create(string title, Vector2 panelSize = default)
        {
            var go = new GameObject("DemoUI");
            var builder = go.AddComponent<DemoUiBuilder>();
            builder.Build(title, panelSize == default ? DefaultPanelSize : panelSize);
            return builder;
        }

        /// <summary>Build the canvas, panel, title, and scroll body. Called once by <see cref="Create"/>.</summary>
        public void Build(string title, Vector2 panelSize)
        {
            KhrDebugTheme.EnsureEventSystem();

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            gameObject.AddComponent<GraphicRaycaster>();
            Group = gameObject.AddComponent<CanvasGroup>();
            ApplyVisibility();

            // Root panel, pinned to the top-left.
            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            var panelRt = (RectTransform)panel.transform;
            panelRt.SetParent(transform, false);
            panelRt.anchorMin = new Vector2(0f, 1f);
            panelRt.anchorMax = new Vector2(0f, 1f);
            panelRt.pivot = new Vector2(0f, 1f);
            panelRt.anchoredPosition = new Vector2(10f, -10f);
            panelRt.sizeDelta = panelSize;
            KhrDebugTheme.StylePanel(panel.GetComponent<Image>());
            Panel = panelRt;

            var panelLayout = panel.AddComponent<VerticalLayoutGroup>();
            panelLayout.padding = new RectOffset(6, 6, 6, 8);
            panelLayout.spacing = 6f;
            panelLayout.childControlWidth = true;
            panelLayout.childControlHeight = true;
            panelLayout.childForceExpandWidth = true;
            panelLayout.childForceExpandHeight = false;

            // Drag the title bar to move the panel; drag the corner grip to resize it.
            var titleBar = KhrDebugTheme.TitleBar(panelRt, string.IsNullOrEmpty(title) ? "Panel" : title, out _);
            titleBar.gameObject.AddComponent<DemoPanelDrag>().Init(panelRt, DemoPanelDrag.DragMode.Move);
            var grip = KhrDebugTheme.Grip(panelRt);
            grip.gameObject.AddComponent<DemoPanelDrag>().Init(panelRt, DemoPanelDrag.DragMode.Resize);

            // Scroll body fills the remaining height.
            var scrollGo = DefaultControls.CreateScrollView(_res);
            scrollGo.name = "ScrollView";
            var scrollRt = (RectTransform)scrollGo.transform;
            scrollRt.SetParent(panelRt, false);
            var scrollLe = scrollGo.AddComponent<LayoutElement>();
            scrollLe.flexibleWidth = 1f;
            scrollLe.flexibleHeight = 1f;

            var scrollRect = scrollGo.GetComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            KhrDebugTheme.StyleScrollView(scrollRect);

            Content = scrollRect.content;
            Content.anchorMin = new Vector2(0f, 1f);
            Content.anchorMax = new Vector2(1f, 1f);
            Content.pivot = new Vector2(0.5f, 1f);

            var contentLayout = Content.gameObject.AddComponent<VerticalLayoutGroup>();
            contentLayout.padding = new RectOffset(6, 8, 4, 6);
            contentLayout.spacing = 5f;
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;

            var fitter = Content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ApplyFont(gameObject);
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

        /// <summary>Append a section header (small accent caps over a divider).</summary>
        public RectTransform AddSection(string title)
        {
            var header = KhrDebugTheme.SectionHeader(Content, title);
            ApplyFont(header.gameObject);
            return header;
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
            // rounded box and an accent check so the checked state is visible.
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

            var go = DefaultControls.CreateDropdown(_res);
            go.name = "Dropdown";
            ((RectTransform)go.transform).SetParent(row, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = ControlWidth;
            le.flexibleWidth = 1f;   // fill the rest of the row so long option text has room
            le.minHeight = 22f;

            var dropdown = go.GetComponent<Dropdown>();
            dropdown.ClearOptions();
            if (options != null && options.Count > 0)
            {
                dropdown.AddOptions(options);
                dropdown.SetValueWithoutNotify(Mathf.Clamp(value, 0, options.Count - 1));
            }
            if (onChanged != null) dropdown.onValueChanged.AddListener(onChanged);

            // DefaultControls names the always-visible caption Text "Label" and the popup item
            // Text "Item Label". On some uGUI versions the Dropdown's captionText / itemText
            // references come back unwired (null), so the selected value never renders and the
            // control shows as a blank box (even for short values like "Humanoid"). Wire them
            // explicitly by name when missing.
            if (dropdown.captionText == null)
            {
                var lbl = go.transform.Find("Label");
                if (lbl != null) dropdown.captionText = lbl.GetComponent<Text>();
            }
            if (dropdown.itemText == null)
            {
                foreach (var t in go.GetComponentsInChildren<Text>(true))
                    if (t.gameObject.name == "Item Label") { dropdown.itemText = t; break; }
            }

            // Every dropdown Text (caption + the inactive popup item template) needs a valid font and
            // must not wrap or truncate — the default template does, which on a narrow control shows
            // blank text. Force overflow; a long caption is cut by a mask before the arrow instead.
            // The theme gives them the light panel text colour.
            KhrDebugTheme.StyleDropdown(dropdown);
            KhrDebugTheme.ClipCaption(dropdown);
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
            le.minHeight = 22f;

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
