using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace KhrCharacterDebug
{
    /// <summary>
    /// The Debug canvas: a legend, the subject picker, one button per offered tool, the open tool sections and a credit
    /// footer. It is its own root object (no other panel system's child), hidden with a <see cref="CanvasGroup"/>.
    /// </summary>
    public class KhrDebugPanel : MonoBehaviour
    {
        public const string CanvasName = "KhrSemanticDebugCanvas";
        public const float DockMargin = 10f;
        public const float DockWidth = 480f;
        private const float LiveInterval = 0.1f;
        private const float SlowInterval = 1f;

        /// <summary>The views this build knows, by tool. A tool without a view is not listed.</summary>
        public static readonly Dictionary<DebugTool, Func<KhrDebugView>> Views = new Dictionary<DebugTool, Func<KhrDebugView>>
        {
            { DebugTool.Provenance, () => new ProvenanceView() },
            { DebugTool.ExpressionTable, () => new ExpressionTableView() },
            { DebugTool.SuppressionGraph, () => new SuppressionGraphView() },
            { DebugTool.CameraHints, () => new CameraHintsView() },
            { DebugTool.Gaze, () => new GazeView() },
            { DebugTool.SkeletonRoles, () => new SkeletonRolesView() },
            { DebugTool.Writers, () => new WritersView() },
        };

        private static readonly string[] ToolLabels = { "", "Card", "Expressions", "Suppression", "Cameras", "Gaze", "Skeleton", "Writers" };

        public CanvasGroup Group { get; private set; }
        public RectTransform PanelRect { get; private set; }
        public RectTransform WorldLabels { get; private set; }
        public KhrDebugDraw Draw { get; private set; }
        public KhrCharacterSemanticDebug Owner { get; private set; }
        public GameObject Subject { get; private set; }
        public IReadOnlyList<GameObject> Subjects => _subjects;

        private readonly List<GameObject> _subjects = new List<GameObject>();
        private readonly Dictionary<DebugTool, bool> _open = new Dictionary<DebugTool, bool>();
        private readonly Dictionary<DebugTool, (KhrDebugView View, RectTransform Section)> _built =
            new Dictionary<DebugTool, (KhrDebugView, RectTransform)>();
        private readonly Dictionary<DebugTool, Button> _toolButtons = new Dictionary<DebugTool, Button>();
        private RectTransform _content;
        private ScrollRect _scroll;
        private RectTransform _scrollTarget;
        private LayoutElement _tailPad;
        private RectTransform _padTarget;
        private float _padViewportHeight;
        private RectTransform _toolbar;
        private RectTransform _footer;
        private Dropdown _subjectPicker;
        private Text _status;
        private string _footerKey;
        private float _nextLive;
        private float _nextSlow;
        private bool _visible;
        private bool _overlaysVisible = true;
        private bool _drewLines;
        private int _statusKey = -1;

        /// <summary>Section refresh passes so far; tests check a hidden panel does none.</summary>
        internal int Refreshes { get; private set; }
        internal int StatusBuilds { get; private set; }
        internal int OverlayViewCount => _overlayViews.Count;
        internal string StatusText => _status != null ? _status.text : null;
        /// <summary>SetVisible calls that changed anything; tests check an unchanged state writes nothing.</summary>
        internal int VisibilityWrites { get; private set; }

        private static bool _failBuildForTests;
        private static bool _buildFailureLogged;

        internal static bool FailBuildForTests
        {
            get => _failBuildForTests;
            set { _failBuildForTests = value; _buildFailureLogged = false; }
        }

        /// <summary>Builds the canvas. On any failure the partial canvas is removed, the first failure is logged and
        /// null is returned.</summary>
        public static KhrDebugPanel Create(KhrCharacterSemanticDebug owner)
        {
            GameObject go = null;
            KhrDebugPanel panel = null;
            try
            {
                go = new GameObject(CanvasName);
                if (owner != null) KhrFind.PlaceInSceneOf(go, owner.gameObject);
                panel = go.AddComponent<KhrDebugPanel>();
                panel.Owner = owner;
                panel.Build();
                KhrDebugTheme.EnsureEventSystem();
                return panel;
            }
            catch (Exception e)
            {
                if (panel != null) panel.DisposeViews();
                KhrFind.Destroy(go);
                if (!_buildFailureLogged)
                {
                    _buildFailureLogged = true;
                    // Our sentence leads: Unity would title a wrapped exception with the inner message.
                    Debug.LogError("The semantic Debug panel could not be built; nothing was left behind.\n" + e);
                }
                return null;
            }
        }

        /// <summary>
        /// Pins the panel to the screen's right edge, <see cref="DockWidth"/> wide, and stretches it from
        /// <paramref name="top"/> pixels below the screen's top to <paramref name="bottom"/> pixels above its bottom, so
        /// it follows the screen height. A new panel fills that column with the default margins.
        /// </summary>
        public void DockRight(float top = DockMargin, float bottom = DockMargin, float right = DockMargin)
        {
            PanelRect.anchorMin = new Vector2(1f, 0f);
            PanelRect.anchorMax = PanelRect.pivot = Vector2.one;
            PanelRect.anchoredPosition = new Vector2(-right, -top);
            PanelRect.sizeDelta = new Vector2(DockWidth, -(top + bottom));
        }

        public bool IsOpen(DebugTool tool) => _open.TryGetValue(tool, out bool open) && open;

        public void SetOpen(DebugTool tool, bool open)
        {
            if (IsOpen(tool) == open) return;
            _open[tool] = open;
            if (open) TurnOnOverlay(tool);
            if (open) OpenSection(tool);
            else CloseSection(tool);
            if (open && _built.TryGetValue(tool, out var opened)) _scrollTarget = opened.Section;
            RebuildToolbar();
        }

        // Opening a tool shows its 3D overlay; its key hides it again.
        private void TurnOnOverlay(DebugTool tool)
        {
            if (Owner == null) return;
            if (tool == DebugTool.CameraHints) Owner.ShowFrusta = true;
            if (tool == DebugTool.Gaze) Owner.ShowGaze = true;
            if (tool == DebugTool.SkeletonRoles) Owner.ShowRoles = true;
        }

        public void SelectSubject(GameObject subject)
        {
            if (Subject == subject) return;
            Subject = subject;
            SubjectChanged();
            RefreshSubjectPicker();
            RebuildSections();
        }

        private void SubjectChanged()
        {
            foreach (var view in _overlayViews.Values) view?.Dispose();
            _overlayViews.Clear();
            if (Owner != null) Owner.SuppressionFocus = -1;
        }

        public void SetVisible(bool panelVisible, bool overlaysVisible)
        {
            if (panelVisible && !_visible) _nextSlow = _nextLive = 0f;
            _visible = panelVisible;
            _overlaysVisible = overlaysVisible;
            if (Group == null) return;
            float alpha = panelVisible ? 1f : 0f;
            bool changed = false;
            if (Group.alpha != alpha) { Group.alpha = alpha; changed = true; }
            if (Group.blocksRaycasts != panelVisible) { Group.blocksRaycasts = panelVisible; changed = true; }
            if (Group.interactable != panelVisible) { Group.interactable = panelVisible; changed = true; }
            if (Draw != null && Draw.Visible != overlaysVisible) { Draw.Visible = overlaysVisible; changed = true; }
            if (WorldLabels != null && WorldLabels.gameObject.activeSelf != overlaysVisible)
            {
                WorldLabels.gameObject.SetActive(overlaysVisible);
                changed = true;
            }
            if (changed) VisibilityWrites++;
        }

        /// <summary>Called once per frame by the owner after every other script (execution order 200).</summary>
        public void Tick()
        {
            bool overlays = _overlaysVisible && Owner != null && (Owner.ShowFrusta || Owner.ShowGaze || Owner.ShowRoles);
            if (!_visible && !overlays)
            {
                if (_drewLines && Draw != null)
                {
                    Draw.Begin();
                    Draw.End();
                }
                _drewLines = false;
                return;
            }

            float now = Time.unscaledTime;
            if (now >= _nextSlow)
            {
                _nextSlow = now + SlowInterval;
                RefreshSubjects();
                if (_visible)
                {
                    foreach (var entry in _built) SafeSlow(entry.Key, entry.Value.View);
                    RefreshFooter();
                    Refreshes++;
                }
            }
            if (_visible && Owner != null && !Owner.Frozen && now >= _nextLive)
            {
                _nextLive = now + LiveInterval;
                foreach (var entry in _built) SafeLive(entry.Key, entry.Value.View);
                Refreshes++;
            }
            if (_visible) UpdateStatus();
            if (_visible) RefreshTailPad();
            if (_visible && _scrollTarget != null) ScrollIntoView();

            if (Draw == null) return;
            Draw.Begin();
            if (overlays && Subject != null)
                foreach (var tool in Views.Keys)
                    if (Owner.GetAvailability(tool) != ToolAvailability.NotOffered)
                        SafeDraw(tool, ViewFor(tool));
            Draw.End();
            _drewLines = true;
        }

        // Puts the top of the last opened section at the top of the viewport; the tail padding lets the last section
        // get there too.
        private void ScrollIntoView()
        {
            var target = _scrollTarget;
            _scrollTarget = null;
            if (_scroll == null || _content == null || target == null || target.parent != _content) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            var viewport = Viewport;
            float top = SectionTop(target);
            float pad = _tailPad != null ? _tailPad.minHeight : 0f;
            float needed = PanelScroll.TailPadding(top, viewport.rect.height, _content.rect.height - pad);
            if (_tailPad != null && !Mathf.Approximately(needed, pad))
            {
                SetTailPad(needed);
                LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            }
            _padTarget = target;
            _padViewportHeight = viewport.rect.height;
            _scroll.StopMovement();
            _content.anchoredPosition = new Vector2(_content.anchoredPosition.x,
                PanelScroll.ScrollTo(top, viewport.rect.height, _content.rect.height));
        }

        // At zero the padding is out of the layout, so the content's spacing does not add a gap for it.
        private void SetTailPad(float height)
        {
            if (_tailPad == null) return;
            _tailPad.minHeight = height;
            _tailPad.ignoreLayout = height <= 0f;
        }

        private void ResetTailPad()
        {
            SetTailPad(0f);
            _padTarget = null;
        }

        // The panel follows the screen height, so the padding follows the viewport: the last scrolled-to section can
        // still reach the top after the screen grows. The scroll position is left alone.
        private void RefreshTailPad()
        {
            if (_padTarget == null || _scroll == null || _content == null) return;
            float height = Viewport.rect.height;
            if (Mathf.Approximately(height, _padViewportHeight)) return;
            _padViewportHeight = height;
            if (_padTarget.parent != _content)
            {
                ResetTailPad();
                return;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            float pad = _tailPad != null ? _tailPad.minHeight : 0f;
            SetTailPad(PanelScroll.TailPadding(SectionTop(_padTarget), height, _content.rect.height - pad));
        }

        private RectTransform Viewport => _scroll.viewport != null ? _scroll.viewport : (RectTransform)_scroll.transform;

        private static float SectionTop(RectTransform section) =>
            -section.anchoredPosition.y - section.rect.height * (1f - section.pivot.y);

        /// <summary>Pixels between the viewport's top and the tool section's top (positive: the section starts lower);
        /// tests check an opened tool reaches the top even when it is the last section.</summary>
        internal float SectionOffsetFromViewportTop(DebugTool tool)
        {
            if (!_built.TryGetValue(tool, out var built) || built.Section == null || _scroll == null) return float.NaN;
            var v = new Vector3[4];
            var s = new Vector3[4];
            Viewport.GetWorldCorners(v);
            built.Section.GetWorldCorners(s);
            return v[1].y - s[1].y;
        }

        /// <summary>True when the top of the tool's section is inside the scroll viewport; tests check an opened tool
        /// is visible.</summary>
        internal bool IsSectionTopInView(DebugTool tool)
        {
            if (!_built.TryGetValue(tool, out var built) || built.Section == null || _scroll == null) return false;
            var viewport = Viewport;
            var v = new Vector3[4];
            var s = new Vector3[4];
            viewport.GetWorldCorners(v);
            built.Section.GetWorldCorners(s);
            float sectionTop = s[1].y;
            return sectionTop <= v[1].y + 1f && sectionTop >= v[0].y + 1f;
        }

        // Overlays draw even while a tool's section is closed, so their views live outside the sections.
        private readonly Dictionary<DebugTool, KhrDebugView> _overlayViews = new Dictionary<DebugTool, KhrDebugView>();

        private KhrDebugView ViewFor(DebugTool tool)
        {
            if (_built.TryGetValue(tool, out var built)) return built.View;
            if (!_overlayViews.TryGetValue(tool, out var view))
                _overlayViews[tool] = view = Views.TryGetValue(tool, out var make) ? make() : null;
            return view;
        }

        private void UpdateStatus()
        {
            if (_status == null || Owner == null) return;
            int key = (Owner.ShowFrusta ? 1 : 0) | (Owner.ShowGaze ? 2 : 0) | (Owner.ShowRoles ? 4 : 0) | (Owner.Frozen ? 8 : 0);
            if (key == _statusKey) return;
            _statusKey = key;
            _status.text = StatusLine();
            StatusBuilds++;
        }

        // Only the keys that work in this scene are listed (see KhrCharacterSemanticDebug.HandleKey).
        private string StatusLine()
        {
            string On(bool on) => on ? "on" : "off";
            var parts = new List<string>();
            if (Owner.Offers(DebugTool.CameraHints)) parts.Add($"{Owner.FrustaKey} frusta {On(Owner.ShowFrusta)}");
            if (Owner.Offers(DebugTool.Gaze)) parts.Add($"{Owner.GazeKey} gaze {On(Owner.ShowGaze)}");
            if (Owner.Offers(DebugTool.SkeletonRoles)) parts.Add($"{Owner.RolesKey} roles {On(Owner.ShowRoles)}");
            parts.Add($"{Owner.FreezeKey} {(Owner.Frozen ? "frozen" : "live")}");
            return string.Join("  ·  ", parts);
        }

        // ── Build ─────────────────────────────────────────────────────

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;
            gameObject.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            gameObject.AddComponent<GraphicRaycaster>();
            Group = gameObject.AddComponent<CanvasGroup>();

            WorldLabels = new GameObject("WorldLabels", typeof(RectTransform)).GetComponent<RectTransform>();
            WorldLabels.SetParent(transform, false);
            WorldLabels.anchorMin = Vector2.zero;
            WorldLabels.anchorMax = Vector2.zero;
            WorldLabels.pivot = Vector2.zero;
            // Overlay labels follow their own keys and H, not Tab, so they ignore the panel's CanvasGroup.
            WorldLabels.gameObject.AddComponent<Canvas>();
            var labelGroup = WorldLabels.gameObject.AddComponent<CanvasGroup>();
            labelGroup.ignoreParentGroups = true;
            labelGroup.blocksRaycasts = false;
            labelGroup.interactable = false;
            Draw = new KhrDebugDraw(WorldLabels);

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            PanelRect = (RectTransform)panel.transform;
            PanelRect.SetParent(transform, false);
            DockRight();
            KhrDebugTheme.StylePanel(panel.GetComponent<Image>(), opaque: true);
            var layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(6, 6, 6, 8);
            layout.spacing = 6f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var title = KhrDebugTheme.TitleBar(PanelRect, "Semantic debug", out _);
            title.gameObject.AddComponent<KhrPanelDrag>().Init(PanelRect, KhrPanelDrag.DragMode.Move);
            var hint = KhrDebugTheme.Label(title, Owner != null ? Owner.ToggleHint : string.Empty,
                SemanticDebugStyle.Panel.FontSizeSmall, KhrDebugTheme.HintText);
            hint.alignment = TextAnchor.MiddleRight;

            BuildLegend();
            BuildSubjectRow();
            if (FailBuildForTests) throw new InvalidOperationException("FailBuildForTests");
            _toolbar = new GameObject("Tools", typeof(RectTransform), typeof(KhrToolbarGrid), typeof(LayoutElement)).GetComponent<RectTransform>();
            _toolbar.SetParent(PanelRect, false);
            var grid = _toolbar.GetComponent<KhrToolbarGrid>();
            grid.cellSize = new Vector2(112f, 22f);
            grid.spacing = new Vector2(4f, 4f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            var toolbarLayout = _toolbar.GetComponent<LayoutElement>();
            toolbarLayout.minHeight = 48f;
            toolbarLayout.flexibleWidth = 1f;

            BuildScroll();

            _footer = new GameObject("Footer", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement)).GetComponent<RectTransform>();
            _footer.SetParent(PanelRect, false);
            var footerLayout = _footer.GetComponent<VerticalLayoutGroup>();
            footerLayout.spacing = 3f;
            footerLayout.childControlWidth = footerLayout.childControlHeight = true;
            footerLayout.childForceExpandWidth = true;
            footerLayout.childForceExpandHeight = false;
            _status = KhrDebugTheme.Label(PanelRect, string.Empty, SemanticDebugStyle.Panel.FontSizeSmall, KhrDebugTheme.HintText);
            _status.gameObject.AddComponent<LayoutElement>().minHeight = 14f;

            var grip = KhrDebugTheme.Grip(PanelRect);
            grip.gameObject.AddComponent<KhrPanelDrag>().Init(PanelRect, KhrPanelDrag.DragMode.Resize);

            foreach (DebugTool tool in Enum.GetValues(typeof(DebugTool)))
            {
                _open[tool] = Owner == null ? tool == DebugTool.Provenance : Owner.GetAvailability(tool) == ToolAvailability.OnByDefault;
                if (_open[tool]) TurnOnOverlay(tool);
            }

            RefreshSubjects();
            if (Subject == null && _subjects.Count > 0) Subject = _subjects[0];
            RefreshSubjectPicker();
            RebuildToolbar();
            RebuildSections();
            RefreshFooter();
            SetVisible(false, true);
        }

        private void BuildLegend()
        {
            var first = Row(PanelRect, "Legend", 4f);
            foreach (var cls in new[] { DebugClass.File, DebugClass.SpecCalc, DebugClass.Derived, DebugClass.Policy })
                KhrDebugTheme.Chip(first, cls);
            var meaning = KhrDebugTheme.Label(first, "file · spec formula · Unity · this app", SemanticDebugStyle.Panel.FontSizeSmall, KhrDebugTheme.HintText);
            meaning.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var second = Row(PanelRect, "Legend2", 4f);
            foreach (var cls in new[] { DebugClass.Violation, DebugClass.Warning, DebugClass.Absent, DebugClass.Host })
                KhrDebugTheme.Chip(second, cls);
            if (Owner == null || !Owner.ShowGlyphCheck) return;
            // If these draw as boxes the ASCII tags (the default) carry the same meaning.
            var glyphs = KhrDebugTheme.Label(second, "glyph check: ✖ ⚠ ⊘ ▼ Σ ×", SemanticDebugStyle.Panel.FontSizeSmall, KhrDebugTheme.HintText);
            glyphs.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        private void BuildSubjectRow()
        {
            var row = Row(PanelRect, "SubjectRow", 6f);
            var label = KhrDebugTheme.Label(row, "Subject", SemanticDebugStyle.Panel.FontSize, KhrDebugTheme.TextSecondary);
            label.gameObject.AddComponent<LayoutElement>().preferredWidth = 60f;
            var go = DefaultControls.CreateDropdown(new DefaultControls.Resources());
            go.name = "SubjectPicker";
            go.transform.SetParent(row, false);
            var le = go.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minHeight = 24f;
            _subjectPicker = go.GetComponent<Dropdown>();
            if (_subjectPicker.captionText == null) _subjectPicker.captionText = go.transform.Find("Label")?.GetComponent<Text>();
            if (_subjectPicker.itemText == null)
                _subjectPicker.itemText = go.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "Item Label");
            KhrDebugTheme.StyleDropdown(_subjectPicker);
            KhrDebugTheme.ClipCaption(_subjectPicker);
            _subjectPicker.onValueChanged.AddListener(i =>
            {
                if (i >= 0 && i < _subjects.Count) SelectSubject(_subjects[i]);
            });
        }

        private void BuildScroll()
        {
            var scrollGo = DefaultControls.CreateScrollView(new DefaultControls.Resources());
            scrollGo.name = "ScrollView";
            scrollGo.transform.SetParent(PanelRect, false);
            var le = scrollGo.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.flexibleHeight = 1f;
            var scroll = scrollGo.GetComponent<ScrollRect>();
            _scroll = scroll;
            scroll.horizontal = false;
            KhrDebugTheme.StyleScrollView(scroll);
            _content = scroll.content;
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            var layout = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(4, 10, 2, 6);
            layout.spacing = 8f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            _content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _tailPad = new GameObject("TailPad", typeof(RectTransform), typeof(LayoutElement)).GetComponent<LayoutElement>();
            _tailPad.transform.SetParent(_content, false);
            _tailPad.ignoreLayout = true;
        }

        public void RebuildToolbar()
        {
            _statusKey = -1;
            if (_toolbar == null) return;
            for (int i = _toolbar.childCount - 1; i >= 0; i--) KhrFind.Discard(_toolbar.GetChild(i).gameObject);
            _toolButtons.Clear();
            foreach (var tool in Views.Keys.OrderBy(t => (int)t))
            {
                if (Owner != null && Owner.GetAvailability(tool) == ToolAvailability.NotOffered) continue;
                if (Owner != null && Owner.GetAvailability(tool) == ToolAvailability.LegendOnly) continue;
                var go = DefaultControls.CreateButton(new DefaultControls.Resources());
                go.name = "Tool" + (int)tool;
                go.transform.SetParent(_toolbar, false);
                var caption = go.GetComponentInChildren<Text>(true);
                caption.text = $"D{(int)tool} {ToolLabels[(int)tool]}";
                var button = go.GetComponent<Button>();
                KhrDebugTheme.StyleButton(button, IsOpen(tool));
                caption.fontSize = SemanticDebugStyle.Panel.FontSizeSmall;
                var t = tool;
                button.onClick.AddListener(() => SetOpen(t, !IsOpen(t)));
                _toolButtons[tool] = button;
            }
        }

        private void RebuildSections()
        {
            if (_content == null) return;
            foreach (var entry in _built.Values)
            {
                entry.View.Dispose();
                if (entry.Section != null) KhrFind.Discard(entry.Section.gameObject);
            }
            _built.Clear();
            ResetTailPad();
            if (Subject == null)
            {
                OpenNoSubjectSection(DebugTool.Provenance, null);
                foreach (var tool in Views.Keys.OrderBy(t => (int)t))
                    if (tool != DebugTool.Provenance && IsOpen(tool)) OpenSection(tool);
                return;
            }
            foreach (var tool in Views.Keys.OrderBy(t => (int)t))
                if (IsOpen(tool)) OpenSection(tool);
            // The scene's primary tool opens below the card; bring it into view (the card is one scroll up).
            var primary = _built.Keys.Where(t => t != DebugTool.Provenance).OrderBy(t => (int)t).Cast<DebugTool?>().FirstOrDefault();
            _scrollTarget = primary.HasValue ? _built[primary.Value].Section : null;
        }

        private void OpenSection(DebugTool tool)
        {
            if (_content == null || _built.ContainsKey(tool) || !Views.ContainsKey(tool)) return;
            if (Owner != null && Owner.GetAvailability(tool) == ToolAvailability.NotOffered) return;
            var view = Views[tool]();
            if (Subject == null)
            {
                OpenNoSubjectSection(tool, view.Title);
                return;
            }
            string note = Owner != null ? Owner.GetNote(tool) : null;
            var section = Section(view.Title + (string.IsNullOrEmpty(note) ? "" : $"  ({note})"), view.WhatThisIs, view.Badges);
            section.SetSiblingIndex(_built.Keys.Count(t => t < tool));
            try
            {
                view.Build(Body(section), Subject, Owner, note);
            }
            catch (Exception e)
            {
                _failedViews.Add(view);
                LogViewFailure(tool, "build", e);
                KhrDebugView.ClearBody(Body(section));
                KhrDebugView.ClassRow(Body(section), DebugClass.Warning,
                    $"This view failed to build ({e.GetType().Name}). The Console has the details. The other views still work.");
            }
            _built[tool] = (view, section);
        }

        // The card slot explains the empty scene; every other open tool says it has nothing to show.
        private void OpenNoSubjectSection(DebugTool tool, string title)
        {
            var section = tool == DebugTool.Provenance
                ? Section("No subject", "No object in this scene has a UnityGLTF KhrCharacter hub or hint set yet.", null)
                : Section(title, null, null);
            section.SetSiblingIndex(_built.Keys.Count(t => t < tool));
            if (tool != DebugTool.Provenance)
                KhrDebugView.ClassRow(Body(section), DebugClass.Absent, DebugText.NoSubject(Owner != null ? Owner.NoSubjectHint : null));
            _built[tool] = (new EmptyView(tool), section);
        }

        // A view that throws stops being called; each failure is logged once per tool and phase.
        private readonly HashSet<KhrDebugView> _failedViews = new HashSet<KhrDebugView>();
        private readonly HashSet<string> _loggedFailures = new HashSet<string>();

        private void LogViewFailure(DebugTool tool, string phase, Exception e)
        {
            if (_loggedFailures.Add(tool + "/" + phase)) Debug.LogException(e);
        }

        private void SafeLive(DebugTool tool, KhrDebugView view)
        {
            if (view == null || _failedViews.Contains(view)) return;
            try { view.LiveRefresh(); }
            catch (Exception e) { _failedViews.Add(view); LogViewFailure(tool, "refresh", e); }
        }

        private void SafeSlow(DebugTool tool, KhrDebugView view)
        {
            if (view == null || _failedViews.Contains(view)) return;
            try { view.SlowRefresh(); }
            catch (Exception e) { _failedViews.Add(view); LogViewFailure(tool, "refresh", e); }
        }

        private void SafeDraw(DebugTool tool, KhrDebugView view)
        {
            if (view == null || _failedViews.Contains(view)) return;
            try { view.DrawWorld(Draw, Subject, Owner); }
            catch (Exception e) { _failedViews.Add(view); LogViewFailure(tool, "draw", e); }
        }

        private void CloseSection(DebugTool tool)
        {
            if (!_built.TryGetValue(tool, out var entry)) return;
            entry.View.Dispose();
            _failedViews.Remove(entry.View);
            if (entry.Section != null) KhrFind.Discard(entry.Section.gameObject);
            _built.Remove(tool);
            ResetTailPad();
        }

        private void RefreshSubjects()
        {
            var found = KhrDebugSubjects.Find();
            bool changed = found.Count != _subjects.Count || found.Where((s, i) => _subjects[i] != s).Any();
            if (!changed) return;
            _subjects.Clear();
            _subjects.AddRange(found);
            if (Subject == null || !_subjects.Contains(Subject))
            {
                Subject = _subjects.Count > 0 ? _subjects[0] : null;
                SubjectChanged();
                RebuildSections();
            }
            RefreshSubjectPicker();
        }

        private void RefreshSubjectPicker()
        {
            if (_subjectPicker == null) return;
            _subjectPicker.ClearOptions();
            var labels = _subjects.Select(KhrDebugSubjects.Label).ToList();
            if (labels.Count == 0) labels.Add("(no subject yet)");
            _subjectPicker.AddOptions(labels);
            int index = Math.Max(0, _subjects.IndexOf(Subject));
            _subjectPicker.SetValueWithoutNotify(index);
            if (_subjectPicker.captionText != null) _subjectPicker.captionText.text = labels[index];
            _subjectPicker.RefreshShownValue();
        }

        private void RefreshFooter()
        {
            if (_footer == null) return;
            var credits = _subjects.Select(CreditOf);
            var lines = DebugCredits.Footer(credits, PlayingClipNames());
            string key = string.Join("\n", lines);
            if (key == _footerKey) return;
            _footerKey = key;
            for (int i = _footer.childCount - 1; i >= 0; i--) KhrFind.Discard(_footer.GetChild(i).gameObject);
            if (lines.Count == 0) return;
            KhrDebugTheme.Divider(_footer);
            foreach (var line in lines)
            {
                var row = Row(_footer, "Credit", 6f);
                KhrDebugTheme.Chip(row, DebugClass.Credit);
                KhrDebugTheme.WrappingLabel(row, line, SemanticDebugStyle.Panel.FontSizeSmall, KhrDebugTheme.TextSecondary);
            }
        }

        private static string CreditOf(GameObject subject)
        {
            var source = subject != null ? subject.GetComponent<KhrSourceJson>() : null;
            return source != null ? source.EffectiveCredit : null;
        }

        public static List<string> PlayingClipNames()
        {
            var names = new List<string>();
            foreach (var animation in KhrFind.All<Animation>())
            {
                if (animation == null || !animation.isActiveAndEnabled || !animation.isPlaying) continue;
                foreach (AnimationState state in animation)
                    if (state != null && state.clip != null && animation.IsPlaying(state.name)) names.Add(state.clip.name);
            }
            return names;
        }

        // ── Layout helpers ─────────────────────────────────────────────

        public static RectTransform Row(Transform parent, string name, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var h = go.GetComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            var le = go.GetComponent<LayoutElement>();
            le.minHeight = 20f;
            le.flexibleWidth = 1f;
            return rt;
        }

        public static RectTransform Column(Transform parent, string name, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var v = go.GetComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            go.GetComponent<LayoutElement>().flexibleWidth = 1f;
            return rt;
        }

        private RectTransform Section(string title, string whatThisIs, DebugClass[] badges)
        {
            var section = Column(_content, "Section", 4f);
            if (_tailPad != null) _tailPad.transform.SetAsLastSibling();
            var image = section.gameObject.AddComponent<Image>();
            KhrDebugTheme.Fill(image, new Color(KhrDebugTheme.Surface.r, KhrDebugTheme.Surface.g, KhrDebugTheme.Surface.b, 0.85f), 6);
            image.raycastTarget = false;
            section.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(8, 8, 6, 8);
            var header = Row(section, "Header", 6f);
            var t = KhrDebugTheme.Label(header, title, SemanticDebugStyle.Panel.FontSize + 1, KhrDebugTheme.TextPrimary, FontStyle.Bold);
            t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            if (badges != null)
                foreach (var badge in badges) KhrDebugTheme.Chip(header, badge);
            if (!string.IsNullOrEmpty(whatThisIs))
                KhrDebugTheme.WrappingLabel(section, whatThisIs, SemanticDebugStyle.Panel.FontSizeSmall, KhrDebugTheme.HintText, FontStyle.Italic);
            KhrDebugTheme.Divider(section);
            Column(section, "Body", 3f);
            return section;
        }

        private static RectTransform Body(RectTransform section) => (RectTransform)section.Find("Body");

        private void OnDestroy() => DisposeViews();

        // Edit mode does not call OnDestroy on this component, so Create's failure path calls this directly.
        private void DisposeViews()
        {
            foreach (var entry in _built.Values) entry.View.Dispose();
            _built.Clear();
            foreach (var view in _overlayViews.Values) view?.Dispose();
            _overlayViews.Clear();
            Draw?.Dispose();
            Draw = null;
        }

        private sealed class EmptyView : KhrDebugView
        {
            private readonly DebugTool _tool;
            public EmptyView(DebugTool tool) => _tool = tool;
            public override DebugTool Tool => _tool;
            public override string Title => "No subject";
            public override string WhatThisIs => string.Empty;
            public override void Build(RectTransform body, GameObject subject, KhrCharacterSemanticDebug owner, string note) { }
        }
    }
}
