using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityGLTF.KhrCharacter;

namespace KhrCharacterDebug
{
    /// <summary>What a subject's expression views read: the file facts, the passive response set and the optional writer.</summary>
    internal sealed class ExpressionSources
    {
        public FileFacts File;
        public ExpressionResponseSet Responses;
        public ExpressionController Controller;
        public GazeSolver Gaze;

        public static ExpressionSources For(GameObject subject)
        {
            var hub = subject != null ? subject.GetComponent<KhrCharacter>() : null;
            return new ExpressionSources
            {
                File = KhrSourceJson.FactsFor(subject),
                Responses = hub != null && hub.ExpressionResponses != null ? hub.ExpressionResponses
                    : subject != null ? subject.GetComponentInChildren<ExpressionResponseSet>(true) : null,
                Controller = subject != null ? subject.GetComponentInChildren<ExpressionController>(true) : null,
                Gaze = subject != null ? subject.GetComponentInChildren<GazeSolver>(true) : null,
            };
        }

        public int Count => File != null ? File.Expressions.Count : Responses != null ? Responses.Count : 0;

        public string Name(int index)
        {
            if (File != null && index < File.Expressions.Count) return File.Expressions[index].Name;
            return Responses != null && index < Responses.Entries.Count ? Responses.Entries[index].Name : null;
        }

        public double U(int index) => Controller?.Snapshot != null && index < Controller.Snapshot.U.Count ? Controller.Snapshot.U[index] : 0d;
        public double V(int index) => Controller?.Snapshot != null && index < Controller.Snapshot.V.Count ? Controller.Snapshot.V[index] : 0d;
        public bool Live => Controller != null && Controller.Snapshot != null;

        public double[] UVector()
        {
            var u = new double[Count];
            for (int i = 0; i < u.Length; i++) u[i] = U(i);
            return u;
        }

        public List<SuppressionEdge> Edges()
        {
            if (File != null) return SuppressionMath.EdgesFrom(File);
            var edges = new List<SuppressionEdge>();
            if (Responses == null) return edges;
            for (int i = 0; i < Responses.Entries.Count; i++)
                foreach (var s in Responses.Entries[i].Suppressions)
                    edges.Add(new SuppressionEdge
                    {
                        Source = i,
                        Target = s.TargetIndex,
                        Type = s.Type == SuppressionType.Block ? "block" : s.Type == SuppressionType.Blend ? "blend" : s.CustomType ?? "custom",
                        Amount = s.Amount,
                        Threshold = s.Threshold,
                        HasThreshold = s.HasThreshold,
                    });
            return edges;
        }

        public HashSet<string> GazeOutputs()
        {
            var names = new HashSet<string>();
            if (Gaze == null) return names;
            foreach (var n in new[] { Gaze.LookLeft, Gaze.LookRight, Gaze.LookUp, Gaze.LookDown })
                if (!string.IsNullOrEmpty(n)) names.Add(n);
            return names;
        }
    }

    /// <summary>A u/v bar: the orange outline is u (the host's input), the blue fill is v (after suppression). The
    /// track is a flat <see cref="KhrDebugTheme.UvTrack"/> fill with no stroke, so the only outline is u.</summary>
    internal sealed class UvBar
    {
        private readonly RectTransform _fill;
        private readonly RectTransform _outline;

        public UvBar(Transform parent, float width = 84f)
        {
            var go = new GameObject("UvBar", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            KhrDebugTheme.Fill(go.GetComponent<Image>(), KhrDebugTheme.UvTrack, 3);
            var le = go.GetComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = width;
            le.minHeight = le.preferredHeight = 10f;
            _fill = Part(go.transform, "V", SemanticDebugStyle.Fill(DebugClass.SpecCalc), false);
            _outline = Part(go.transform, "U", SemanticDebugStyle.Fill(DebugClass.Policy), true);
        }

        private static RectTransform Part(Transform parent, string name, Color color, bool outline)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(0f, 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            image.sprite = KhrDebugTheme.RoundedSprite(3, outline);
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return rt;
        }

        public void Set(double u, double v)
        {
            _outline.anchorMax = new Vector2(Mathf.Clamp01((float)u), 1f);
            _fill.anchorMax = new Vector2(Mathf.Clamp01((float)v), 1f);
        }
    }

    /// <summary>U-D2: one row per expression index, from the file entry through the Unity binding to the live u, v and t.</summary>
    public sealed class ExpressionTableView : KhrDebugView
    {
        public override DebugTool Tool => DebugTool.ExpressionTable;
        public override string Title => "Expression table";
        public override string WhatThisIs =>
            "Shows each file entry, its Unity binding and its live drivers. u is the host's input. v is u after suppression. t = v·T is the animation sample time. It is not a mapping editor.";
        public override DebugClass[] Badges => new[] { DebugClass.File, DebugClass.SpecCalc, DebugClass.Derived, DebugClass.Policy };

        private const float RowHeight = 46f;
        private const int VisibleRows = 8;

        private ExpressionSources _src;
        private ScrollRect _scroll;
        private RectTransform _content;
        private LayoutElement _scrollLayout;
        private Text _countText;
        private string _query = string.Empty;
        private List<int> _filtered = new List<int>();
        private readonly RowVirtualizer _window = new RowVirtualizer(RowHeight, capacity: 40, buffer: 2);
        private readonly List<ExpressionRow> _slots = new List<ExpressionRow>();
        private HashSet<int> _suppressionRows = new HashSet<int>();
        private KhrCharacterSemanticDebug _owner;
        private bool _fileOnly;
        private bool _live;

        /// <summary>One pooled row object; it is rebound to another entry when it scrolls out of view.</summary>
        private sealed class ExpressionRow
        {
            public RectTransform Root;
            public Text Name, Numbers, Time, Channels, Target, Driver;
            public RectTransform KindChip;
            public GameObject Kinds, Marker;
            public UvBar Bar;
            public int Index = -1;
        }

        public override void Build(RectTransform body, GameObject subject, KhrCharacterSemanticDebug owner, string note)
        {
            _owner = owner;
            _src = ExpressionSources.For(subject);
            _fileOnly = note == "file-only";
            if (_src.Count == 0)
            {
                ClassRow(body, DebugClass.Absent, "No KHR_character_expression entries in this subject");
                return;
            }
            var edges = _src.Edges();
            _suppressionRows = new HashSet<int>(edges.Select(e => e.Source).Concat(edges.Select(e => e.Target)));

            if (_src.Controller != null && !_fileOnly)
            {
                ClassRow(body, DebugClass.Policy, $"Writer: ExpressionController, OwnershipMode = {_src.Controller.OwnershipMode}");
                ClassRow(body, DebugClass.Policy, "Input: " + (string.IsNullOrEmpty(_src.Controller.SelectedInputMappingSet)
                    ? "direct native weights" : "mapped set " + _src.Controller.SelectedInputMappingSet) + " (direct and mapped exclude each other)");
                var weight = _src.Controller.Bindings?.FirstOrDefault(b => b.MorphFrameWeights != null && b.MorphFrameWeights.Length > 0);
                if (weight != null)
                    ClassRow(body, DebugClass.Derived, $"Blendshape #j is morph target j. Frame weight {weight.MorphFrameWeights[0].ToString("0.###", CultureInfo.InvariantCulture)} (UnityGLTF import option)");
                Note(body, SemanticDebugStyle.BarLegend);
            }
            else
            {
                ClassRow(body, DebugClass.Policy, "Passive: no expression writer. The table shows only FILE and SPEC-CALC values.");
            }

            var controls = KhrDebugPanel.Row(body, "Filter", 6f);
            var input = DefaultControls.CreateInputField(new DefaultControls.Resources()).GetComponent<InputField>();
            input.name = "ExpressionFilter";
            input.transform.SetParent(controls, false);
            var inputLe = input.gameObject.AddComponent<LayoutElement>();
            inputLe.flexibleWidth = 1f;
            inputLe.minHeight = KhrDebugTheme.ControlHeight;
            KhrDebugTheme.StyleInput(input);
            if (input.placeholder is Text placeholder) placeholder.text = "filter: name or [index]";
            if (note == "look rows")
            {
                input.SetTextWithoutNotify("look");
                _query = "look";
            }
            input.onValueChanged.AddListener(q => { _query = q; Rebuild(); });
            _countText = KhrDebugTheme.Label(controls, string.Empty, KhrDebugTheme.SmallFontSize, KhrDebugTheme.HintText);
            _countText.gameObject.AddComponent<LayoutElement>().minWidth = 78f;

            _live = _src.Controller != null && !_fileOnly;
            BuildScroll(body);
            Rebuild();
        }

        // The table scrolls inside its own viewport, so only the rows in view (plus a small buffer) exist.
        private void BuildScroll(RectTransform body)
        {
            var go = DefaultControls.CreateScrollView(new DefaultControls.Resources());
            go.name = "ExpressionRows";
            go.transform.SetParent(body, false);
            _scrollLayout = go.AddComponent<LayoutElement>();
            _scrollLayout.flexibleWidth = 1f;
            _scroll = Nested(go);
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            KhrDebugTheme.StyleScrollView(_scroll);
            _content = _scroll.content;
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _scroll.onValueChanged.AddListener(_ => UpdateWindow());
        }

        // DefaultControls adds a plain ScrollRect; swap in the one that hands unused wheel and drag to the panel.
        private static ScrollRect Nested(GameObject go)
        {
            var plain = go.GetComponent<ScrollRect>();
            var (content, viewport, bar, visibility, spacing) =
                (plain.content, plain.viewport, plain.verticalScrollbar, plain.verticalScrollbarVisibility, plain.verticalScrollbarSpacing);
            var hbar = plain.horizontalScrollbar;
            Object.DestroyImmediate(plain);
            if (hbar != null) hbar.gameObject.SetActive(false);
            var nested = go.AddComponent<KhrNestedScrollRect>();
            nested.content = content;
            nested.viewport = viewport;
            nested.verticalScrollbar = bar;
            nested.verticalScrollbarVisibility = visibility;
            nested.verticalScrollbarSpacing = spacing;
            return nested;
        }

        private void Rebuild()
        {
            if (_scroll == null) return;
            _filtered = _src.File != null
                ? ExpressionTable.Filter(_src.File.Expressions, _query)
                : Enumerable.Range(0, _src.Count).Where(i => string.IsNullOrEmpty(_query) || (_src.Name(i) ?? "").IndexOf(_query, System.StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            _countText.text = _filtered.Count == 0 ? "no match" : $"{_filtered.Count} of {_src.Count}";
            _window.Reset(_filtered.Count);
            _content.sizeDelta = new Vector2(0f, _window.ContentHeight);
            _scrollLayout.minHeight = _scrollLayout.preferredHeight = Mathf.Clamp(_filtered.Count, 1, VisibleRows) * RowHeight;
            _scroll.StopMovement();
            _content.anchoredPosition = Vector2.zero;
            UpdateWindow();
        }

        private void UpdateWindow()
        {
            if (_content == null) return;
            float offset = Mathf.Max(0f, _content.anchoredPosition.y);
            foreach (var (position, slot) in _window.Scroll(offset, _scrollLayout.preferredHeight))
            {
                while (_slots.Count <= slot) _slots.Add(CreateRow());
                Bind(_slots[slot], position);
            }
            foreach (int slot in _window.FreeSlots)
                if (slot < _slots.Count && _slots[slot].Root.gameObject.activeSelf)
                {
                    _slots[slot].Root.gameObject.SetActive(false);
                    _slots[slot].Index = -1;
                }
        }

        private ExpressionRow CreateRow()
        {
            var row = new ExpressionRow();
            var root = new GameObject("ExprRow", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            root.SetParent(_content, false);
            root.anchorMin = new Vector2(0f, 1f);
            root.anchorMax = new Vector2(1f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            root.sizeDelta = new Vector2(0f, RowHeight - 3f);
            var layout = root.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(4, 4, 2, 3);
            layout.spacing = 1f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var frame = KhrDebugTheme.FileRule;
            KhrDebugTheme.AddOutline(root, new Color(frame.r, frame.g, frame.b, 0.45f), 4);
            row.Root = root;

            // Top 18 + bottom 15 + padding and spacing 6 fit the fixed row height.
            var top = KhrDebugPanel.Row(root, "Top", 6f);
            top.GetComponent<LayoutElement>().minHeight = 18f;
            row.Name = OneLine(KhrDebugTheme.Label(top, string.Empty, SemanticDebugStyle.Panel.FontSize, SemanticDebugStyle.TextColor(DebugClass.File)), 18f);
            var kinds = KhrDebugTheme.Chip(top, "-", SemanticDebugStyle.Fill(DebugClass.File), SemanticDebugStyle.TextOnFill(DebugClass.File));
            row.Kinds = kinds.gameObject;
            row.KindChip = kinds;
            row.Marker = SuppressionMarker(top, row);
            if (_live)
            {
                row.Bar = new UvBar(top);
                row.Numbers = KhrDebugTheme.Label(top, string.Empty, KhrDebugTheme.SmallFontSize, KhrDebugTheme.TextSecondary);
                row.Numbers.gameObject.AddComponent<LayoutElement>().minWidth = 92f;
            }

            var bottom = KhrDebugPanel.Row(root, "Bottom", 8f);
            bottom.GetComponent<LayoutElement>().minHeight = 15f;
            row.Time = OneLine(Small(bottom, string.Empty, DebugClass.SpecCalc), 15f);
            row.Channels = OneLine(Small(bottom, string.Empty, DebugClass.File), 15f);
            row.Target = OneLine(Small(bottom, string.Empty, DebugClass.Derived), 15f);
            row.Driver = OneLine(Small(bottom, string.Empty, DebugClass.Policy), 15f);
            return row;
        }

        // A fixed-height single line: long text is cut at the row edge instead of growing the row.
        private static Text OneLine(Text text, float height)
        {
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            var le = text.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = height;
            le.flexibleWidth = 1f;
            return text;
        }

        private void Bind(ExpressionRow row, int position)
        {
            int index = _filtered[position];
            row.Index = index;
            row.Root.gameObject.SetActive(true);
            row.Root.anchoredPosition = new Vector2(0f, -position * RowHeight);
            var fact = _src.File != null && index < _src.File.Expressions.Count ? _src.File.Expressions[index] : null;
            row.Name.text = $"[{index}] {_src.Name(index)}";
            row.Kinds.SetActive(fact != null);
            if (fact != null) KhrDebugTheme.SetChipText(row.KindChip, ExpressionTable.KindLetters(fact.Kinds));
            row.Marker.SetActive(_suppressionRows.Contains(index) && _owner != null &&
                                 _owner.GetAvailability(DebugTool.SuppressionGraph) != ToolAvailability.NotOffered);
            row.Time.text = fact != null
                ? $"anim {fact.Animation?.ToString() ?? "-"} · T {(fact.T.HasValue ? fact.T.Value.ToString("0.###", CultureInfo.InvariantCulture) : "n/a")}"
                : string.Empty;
            row.Channels.text = fact != null ? ChannelText(index, fact) : string.Empty;
            row.Target.text = UnityTarget(index) ?? string.Empty;
            row.Driver.text = _live
                ? "driver: " + ExpressionTable.DriverSource(_src.Name(index), _src.Controller.SelectedInputMappingSet, _src.GazeOutputs())
                : string.Empty;
            Refresh(row);
        }

        private GameObject SuppressionMarker(Transform parent, ExpressionRow row)
        {
            var go = DefaultControls.CreateButton(new DefaultControls.Resources());
            go.transform.SetParent(parent, false);
            go.GetComponentInChildren<Text>(true).text = SemanticDebugStyle.UseUnicodeGlyphs ? "▼" : "[v]";
            var le = go.AddComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = 28f;
            le.minHeight = 18f;
            var button = go.GetComponent<Button>();
            KhrDebugTheme.StyleButton(button);
            button.onClick.AddListener(() =>
            {
                if (_owner == null || row.Index < 0) return;
                _owner.SuppressionFocus = row.Index;
                var panel = _owner.Panel;
                if (panel == null) return;
                panel.SetOpen(DebugTool.SuppressionGraph, false);
                panel.SetOpen(DebugTool.SuppressionGraph, true);
            });
            return go;
        }

        private static Text Small(Transform parent, string text, DebugClass cls)
        {
            var t = KhrDebugTheme.Label(parent, text, KhrDebugTheme.SmallFontSize, SemanticDebugStyle.TextColor(cls),
                SemanticDebugStyle.For(cls).Italic ? FontStyle.Italic : FontStyle.Normal);
            return t;
        }

        private string ChannelText(int index, ExpressionFact fact)
        {
            var entry = _src.Responses != null && index < _src.Responses.Entries.Count ? _src.Responses.Entries[index] : null;
            var channels = entry?.Animation?.Channels;
            if (channels == null) return fact.ChannelCounts.Values.Sum() + " listed";
            int listed = channels.Count(c => c != null && !string.IsNullOrEmpty(c.ListedBy));
            return ExpressionTable.ChannelSummary(listed, channels.Length - listed);
        }

        private string UnityTarget(int index)
        {
            var entry = _src.Responses != null && index < _src.Responses.Entries.Count ? _src.Responses.Entries[index] : null;
            var channel = entry?.Animation?.Channels?.FirstOrDefault(c => c?.Target != null && !string.IsNullOrEmpty(c.ListedBy));
            if (channel == null) return null;
            var identity = channel.Target.Identity;
            string property = identity != null ? identity.CanonicalProperty : channel.Target.Property;
            int more = entry.Animation.Channels.Count(c => c?.Target != null && !string.IsNullOrEmpty(c.ListedBy)) - 1;
            string suffix = more > 0 ? $" +{more}" : string.Empty;
            if (ExpressionTable.TryParseNodeProperty(property, out int node, out string path))
            {
                string nodeName = _src.File?.NodeName(node);
                string label = nodeName != null ? $"node {node} \"{nodeName}\"" : $"node {node}";
                if (path == "weights" && identity != null && identity.ArrayElement >= 0)
                    return $"{label} · blendshape #{identity.ArrayElement}{suffix}";
                return $"{label} · {path}{suffix}";
            }
            return (channel.Target.Kind.ToString().Contains("Texture") ? "material slot " : "") + property + suffix;
        }

        public override void LiveRefresh()
        {
            if (_src == null || !_src.Live || !_live) return;
            foreach (int slot in _window.Assigned.Values) Refresh(_slots[slot]);
        }

        private void Refresh(ExpressionRow row)
        {
            if (!_live || !_src.Live || row.Index < 0) return;
            double u = _src.U(row.Index), v = _src.V(row.Index);
            row.Bar?.Set(u, v);
            if (row.Numbers != null) row.Numbers.text = $"u {SuppressionMath.F2(u)}  v {SuppressionMath.F2(v)}";
            var fact = _src.File != null && row.Index < _src.File.Expressions.Count ? _src.File.Expressions[row.Index] : null;
            if (fact?.T != null)
                row.Time.text = $"anim {fact.Animation} · T {fact.T.Value.ToString("0.###", CultureInfo.InvariantCulture)} · t {SuppressionMath.F2(ExpressionTable.SampleTime(v, fact.T).Value)}";
        }
    }

    /// <summary>U-D3: sources on the left, targets on the right, edge thickness is the live term; one formula per target.</summary>
    public sealed class SuppressionGraphView : KhrDebugView
    {
        public override DebugTool Tool => DebugTool.SuppressionGraph;
        public override string Title => "Suppression graph";
        public override string WhatThisIs =>
            "Shows which entries attenuate which, and by how much now. It applies the spec formula to the current u. It is not an editor.";
        public override DebugClass[] Badges => new[] { DebugClass.File, DebugClass.SpecCalc };

        private const float RowHeight = 24f;
        private const float EdgeLabelHeight = 16f;
        private ExpressionSources _src;
        private List<SuppressionEdge> _edges;
        private RectTransform _graph;
        private readonly Dictionary<int, RectTransform> _sourceBoxes = new Dictionary<int, RectTransform>();
        private readonly Dictionary<int, RectTransform> _targetBoxes = new Dictionary<int, RectTransform>();
        private readonly List<(SuppressionEdge Edge, RectTransform Line, Image Image, RectTransform Label)> _lines =
            new List<(SuppressionEdge, RectTransform, Image, RectTransform)>();
        private readonly Dictionary<int, Text> _formulas = new Dictionary<int, Text>();
        private readonly Dictionary<int, Text> _termTexts = new Dictionary<int, Text>();
        private Text _inputs;

        public override void Build(RectTransform body, GameObject subject, KhrCharacterSemanticDebug owner, string note)
        {
            _src = ExpressionSources.For(subject);
            _edges = _src.Edges();
            if (_edges.Count == 0)
            {
                ClassRow(body, DebugClass.Absent, "No suppressions in this subject");
                return;
            }
            _inputs = ClassRow(body, DebugClass.Policy, string.Empty);

            var sources = _edges.Select(e => e.Source).Distinct().OrderBy(i => i).ToList();
            var targets = _edges.Select(e => e.Target).Distinct().OrderBy(i => i).ToList();
            int rows = Mathf.Max(sources.Count, targets.Count);
            _graph = new GameObject("Graph", typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
            _graph.SetParent(body, false);
            var le = _graph.GetComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = rows * RowHeight + 8f;
            le.flexibleWidth = 1f;
            for (int i = 0; i < sources.Count; i++) _sourceBoxes[sources[i]] = Box(sources[i], 0f, 0.38f, i);
            for (int i = 0; i < targets.Count; i++) _targetBoxes[targets[i]] = Box(targets[i], 0.62f, 1f, i);
            foreach (var edge in _edges) _lines.Add(Edge(edge));

            foreach (var target in targets)
            {
                var block = KhrDebugPanel.Column(body, "Target" + target, 1f);
                if (owner != null && target == owner.SuppressionFocus) KhrDebugTheme.AddOutline(block, KhrDebugTheme.ChromeSelected, 4);
                block.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(4, 4, 2, 2);
                _formulas[target] = ClassRow(block, DebugClass.SpecCalc, string.Empty);
                _termTexts[target] = Note(block, string.Empty);
                foreach (var edge in _edges.Where(e => e.Target == target && SuppressionMath.IgnoredThreshold(e)))
                    ClassRow(block, DebugClass.Absent, $"WARNING {SuppressionMath.IgnoredThresholdCode}: [{edge.Source}] sets a threshold on a blend. The threshold has no effect.");
            }
            Note(body, "Each term reads u, not v (SU:67). A block term counts only when u is strictly above its threshold. " +
                       "The clamp applies once, to the sum. Custom types add 0 (SU:86-108, 116).");
            LiveRefresh();
        }

        private RectTransform Box(int index, float xMin, float xMax, int row)
        {
            var go = new GameObject("Node" + index, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_graph, false);
            rt.anchorMin = new Vector2(xMin, 1f);
            rt.anchorMax = new Vector2(xMax, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, RowHeight - 4f);
            rt.anchoredPosition = new Vector2(0f, -4f - row * RowHeight);
            var image = go.GetComponent<Image>();
            image.sprite = KhrDebugTheme.RoundedSprite(4, true);
            image.type = Image.Type.Sliced;
            image.color = SemanticDebugStyle.Fill(DebugClass.File);
            image.raycastTarget = false;
            var text = KhrDebugTheme.Label(rt, $"[{index}] {_src.Name(index)}", KhrDebugTheme.SmallFontSize, SemanticDebugStyle.TextColor(DebugClass.File));
            var trt = text.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(5f, 0f);
            trt.offsetMax = new Vector2(-5f, 0f);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return rt;
        }

        private (SuppressionEdge, RectTransform, Image, RectTransform) Edge(SuppressionEdge edge)
        {
            var go = new GameObject("Edge", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_graph, false);
            rt.SetAsFirstSibling();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            var image = go.GetComponent<Image>();
            image.raycastTarget = false;
            var label = KhrDebugTheme.Label(_graph, SuppressionMath.Label(edge), KhrDebugTheme.SmallFontSize, KhrDebugTheme.TextSecondary);
            label.alignment = TextAnchor.MiddleCenter;
            var lrt = label.rectTransform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 1f);
            lrt.sizeDelta = new Vector2(90f, EdgeLabelHeight);
            return (edge, rt, image, lrt);
        }

        public override void LiveRefresh()
        {
            if (_src == null || _edges == null || _edges.Count == 0) return;
            var u = _src.UVector();
            var evaluated = SuppressionMath.Evaluate(u, _edges);
            if (_inputs != null)
                _inputs.text = _src.Live
                    ? "u comes from the ExpressionController snapshot (this app's input)"
                    : "u = 0 everywhere. Nothing drives this subject, so the graph is static";
            foreach (var pair in evaluated)
            {
                if (_formulas.TryGetValue(pair.Key, out var formula)) formula.text = pair.Value.Formula();
                if (_termTexts.TryGetValue(pair.Key, out var terms))
                    terms.text = string.Join("   ", pair.Value.Terms.Select(t =>
                        $"[{t.Edge.Source}] u {SuppressionMath.F2(t.SourceU)} -> {SuppressionMath.Label(t.Edge)} = {SuppressionMath.F2(t.Value)}"));
            }
            LayoutEdges(evaluated);
        }

        public override void SlowRefresh() => LayoutEdges(SuppressionMath.Evaluate(_src?.UVector() ?? new double[0], _edges ?? new List<SuppressionEdge>()));

        private float _labelsPlacedAt = -1f;

        private void LayoutEdges(Dictionary<int, SuppressionTarget> evaluated)
        {
            if (_graph == null) return;
            float width = _graph.rect.width;
            if (width <= 0f) return;
            if (width != _labelsPlacedAt) PlaceEdgeLabels(width);
            foreach (var (edge, line, image, label) in _lines)
            {
                if (!_sourceBoxes.TryGetValue(edge.Source, out var s) || !_targetBoxes.TryGetValue(edge.Target, out var t)) continue;
                var a = new Vector2(width * 0.38f, s.anchoredPosition.y - (RowHeight - 4f) * 0.5f);
                var b = new Vector2(width * 0.62f, t.anchoredPosition.y - (RowHeight - 4f) * 0.5f);
                double term = 0d;
                if (evaluated.TryGetValue(edge.Target, out var target))
                    term = target.Terms.Where(x => x.Edge == edge).Select(x => x.Value).FirstOrDefault();
                var delta = b - a;
                line.anchoredPosition = a;
                line.sizeDelta = new Vector2(delta.magnitude, 1.5f + 4f * Mathf.Clamp01((float)term));
                line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                var color = SemanticDebugStyle.Fill(DebugClass.SpecCalc);
                image.color = term > 0d ? Color.Lerp(color, Color.white, 0.25f) : new Color(color.r, color.g, color.b, 0.45f);
            }
        }

        // Each label takes the first free stop along its edge, clear of the other labels and the entry boxes; a label
        // with no free stop is left out, and the target's term row below still names the edge.
        private void PlaceEdgeLabels(float width)
        {
            _labelsPlacedAt = width;
            var lift = new Vector2(0f, 8f);
            var edges = new List<(Vector2, Vector2, Vector2)>();
            var labels = new List<RectTransform>();
            foreach (var (edge, _, _, label) in _lines)
            {
                if (!_sourceBoxes.TryGetValue(edge.Source, out var s) || !_targetBoxes.TryGetValue(edge.Target, out var t)) continue;
                var a = new Vector2(width * 0.38f, s.anchoredPosition.y - (RowHeight - 4f) * 0.5f) + lift;
                var b = new Vector2(width * 0.62f, t.anchoredPosition.y - (RowHeight - 4f) * 0.5f) + lift;
                var text = label.GetComponent<Text>();
                label.sizeDelta = new Vector2(Mathf.Ceil(text.preferredWidth) + 4f, EdgeLabelHeight);
                edges.Add((a, b, label.sizeDelta));
                labels.Add(label);
            }
            var boxes = _sourceBoxes.Values.Concat(_targetBoxes.Values).Select(box => BoxRect(box, width)).ToList();
            // The lift lets a top-row label rise a few pixels above the graph.
            var bounds = new Rect(0f, -_graph.rect.height, width, _graph.rect.height + lift.y);
            var centres = LabelLayout.PlaceAlong(edges, boxes, bounds);
            for (int i = 0; i < labels.Count; i++)
            {
                if (centres[i].HasValue) labels[i].anchoredPosition = centres[i].Value;
                if (labels[i].gameObject.activeSelf != centres[i].HasValue) labels[i].gameObject.SetActive(centres[i].HasValue);
            }
        }

        private static Rect BoxRect(RectTransform box, float width)
        {
            float height = RowHeight - 4f;
            return new Rect(width * box.anchorMin.x, box.anchoredPosition.y - height, width * (box.anchorMax.x - box.anchorMin.x), height);
        }
    }
}
