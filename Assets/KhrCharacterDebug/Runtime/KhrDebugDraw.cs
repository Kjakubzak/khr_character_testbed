using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace KhrCharacterDebug
{
    /// <summary>
    /// Pooled world lines (solid or dashed, drawn over the scene) and screen-space labels with a declutter limit.
    /// Views call it between <see cref="Begin"/> and <see cref="End"/> each frame; unused pool entries are hidden.
    /// </summary>
    public sealed class KhrDebugDraw : IDisposable
    {
        public const int MaxLabels = 24;
        public const string LineRootName = "KhrSemanticDebugLines";
        private const float DashLength = 0.035f;

        private readonly RectTransform _labelRoot;
        private readonly GameObject _lineRoot;
        private readonly List<LineRenderer> _lines = new List<LineRenderer>();
        private readonly List<(GameObject Go, Text Text)> _labels = new List<(GameObject, Text)>();
        private readonly List<(Vector3 World, string Text, Color Color)> _pendingLabels = new List<(Vector3, string, Color)>();
        private Material _material;
        private int _usedLines;

        public KhrDebugDraw(RectTransform labelRoot)
        {
            _labelRoot = labelRoot;
            _lineRoot = new GameObject(LineRootName);
            if (labelRoot != null) KhrFind.PlaceInSceneOf(_lineRoot, labelRoot.gameObject);
        }

        public bool Visible
        {
            get => _lineRoot != null && _lineRoot.activeSelf;
            set { if (_lineRoot != null && _lineRoot.activeSelf != value) _lineRoot.SetActive(value); }
        }

        public int LinesDrawn => _usedLines;
        public int LabelsRequested => _pendingLabels.Count;

        /// <summary>The texts of the labels requested since the last <see cref="Begin"/>, placed or not.</summary>
        public IEnumerable<string> LabelTexts
        {
            get
            {
                foreach (var label in _pendingLabels) yield return label.Text;
            }
        }

        public void Begin()
        {
            _usedLines = 0;
            _pendingLabels.Clear();
        }

        public void Line(Vector3 a, Vector3 b, Color color, float width = 0.006f, bool dashed = false)
        {
            if (!dashed)
            {
                Segment(a, b, color, width);
                return;
            }
            float length = Vector3.Distance(a, b);
            int dashes = Mathf.Clamp(Mathf.RoundToInt(length / (DashLength * 2f)), 2, 60);
            for (int i = 0; i < dashes; i++)
            {
                float t0 = (float)i / dashes;
                float t1 = t0 + 0.5f / dashes;
                Segment(Vector3.Lerp(a, b, t0), Vector3.Lerp(a, b, t1), color, width);
            }
        }

        public void Polyline(IList<Vector3> points, Color color, float width = 0.006f, bool dashed = false, bool loop = false)
        {
            if (points == null) return;
            for (int i = 0; i + 1 < points.Count; i++) Line(points[i], points[i + 1], color, width, dashed);
            if (loop && points.Count > 2) Line(points[points.Count - 1], points[0], color, width, dashed);
        }

        /// <summary>A circle facing the main camera (the FILE shape; dashed for SPEC-CALC).</summary>
        public void Circle(Vector3 center, float radius, Color color, float width = 0.004f, bool dashed = false)
        {
            var cam = Camera.main;
            var right = cam != null ? cam.transform.right : Vector3.right;
            var up = cam != null ? cam.transform.up : Vector3.up;
            const int steps = 20;
            var previous = center + right * radius;
            for (int i = 1; i <= steps; i++)
            {
                float angle = i * Mathf.PI * 2f / steps;
                var next = center + (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radius;
                if (!dashed || i % 2 == 0) Segment(previous, next, color, width);
                previous = next;
            }
        }

        /// <summary>A square facing the camera (the tool-made shape).</summary>
        public void Square(Vector3 center, float half, Color color, float width = 0.004f)
        {
            var cam = Camera.main;
            var r = (cam != null ? cam.transform.right : Vector3.right) * half;
            var u = (cam != null ? cam.transform.up : Vector3.up) * half;
            Polyline(new[] { center - r - u, center + r - u, center + r + u, center - r + u }, color, width, false, true);
        }

        /// <summary>A triangle facing the camera (the app-choice shape).</summary>
        public void Triangle(Vector3 center, float size, Color color, float width = 0.004f)
        {
            var cam = Camera.main;
            var r = (cam != null ? cam.transform.right : Vector3.right) * size;
            var u = (cam != null ? cam.transform.up : Vector3.up) * size;
            Polyline(new[] { center + u, center - r - u * 0.6f, center + r - u * 0.6f }, color, width, false, true);
        }

        public void Label(Vector3 world, string text, Color color) => _pendingLabels.Add((world, text, color));

        public void End()
        {
            for (int i = _usedLines; i < _lines.Count; i++)
                if (_lines[i] != null && _lines[i].enabled) _lines[i].enabled = false;
            PlaceLabels();
        }

        // The nearest labels win; none overlaps another, an on-screen panel or the screen edge (LabelLayout). A
        // skipped label keeps its marker, so a dense rig stays readable.
        private void PlaceLabels()
        {
            var cam = Camera.main;
            int shown = 0;
            if (cam != null && _labelRoot != null)
            {
                var camPos = cam.transform.position;
                _pendingLabels.Sort((x, y) => (x.World - camPos).sqrMagnitude.CompareTo((y.World - camPos).sqrMagnitude));
                // The label root is a nested canvas; the UI scale is the root canvas's.
                var canvas = _labelRoot.GetComponentInParent<Canvas>();
                if (canvas != null) canvas = canvas.rootCanvas;
                float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
                var measure = LabelAt(0).Item2;
                var rects = new List<Rect>();
                var visible = new List<(string Text, Color Color)>();
                foreach (var label in _pendingLabels)
                {
                    var screen = cam.WorldToScreenPoint(label.World);
                    if (screen.z <= 0f) continue;
                    measure.text = label.Text;
                    var size = new Vector2(measure.preferredWidth + 10f, measure.preferredHeight + 2f);
                    rects.Add(new Rect(new Vector2(screen.x + 6f, screen.y + 6f) / scale, size));
                    visible.Add((label.Text, label.Color));
                }
                var bounds = new Rect(0f, 0f, Screen.width / scale, Screen.height / scale);
                var placed = LabelLayout.Place(rects, MaxLabels, OccupiedRects(scale), bounds);
                for (int i = 0; i < placed.Length; i++)
                {
                    if (!placed[i]) continue;
                    var (go, text) = LabelAt(shown++);
                    text.text = visible[i].Text;
                    text.color = visible[i].Color;
                    ((RectTransform)go.transform).anchoredPosition = rects[i].position;
                    if (!go.activeSelf) go.SetActive(true);
                }
            }
            for (int i = shown; i < _labels.Count; i++)
                if (_labels[i].Go != null && _labels[i].Go.activeSelf) _labels[i].Go.SetActive(false);
        }

        private readonly List<Rect> _occupied = new List<Rect>();
        private readonly Vector3[] _corners = new Vector3[4];

        // The visible screen-space panels, in label-root units; a label that would sit under or over one is skipped.
        private List<Rect> OccupiedRects(float scale)
        {
            _occupied.Clear();
            var panels = KhrDebugTheme.Panels;
            for (int i = 0; i < panels.Count; i++)
            {
                var panel = panels[i];
                if (!panel.gameObject.activeInHierarchy) continue;
                var canvas = panel.GetComponentInParent<Canvas>();
                if (canvas == null || !canvas.enabled || canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                var group = panel.GetComponentInParent<CanvasGroup>();
                if (group != null && group.alpha <= 0f) continue;
                panel.GetWorldCorners(_corners);
                _occupied.Add(Rect.MinMaxRect(_corners[0].x / scale, _corners[0].y / scale, _corners[2].x / scale, _corners[2].y / scale));
            }
            return _occupied;
        }

        private (GameObject, Text) LabelAt(int index)
        {
            while (_labels.Count <= index)
            {
                var go = new GameObject("Label", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
                var rt = (RectTransform)go.transform;
                rt.SetParent(_labelRoot, false);
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0f, 0f);
                var image = go.GetComponent<Image>();
                KhrDebugTheme.Fill(image, KhrDebugTheme.LabelPlate, 4);
                image.raycastTarget = false;
                var layout = go.GetComponent<HorizontalLayoutGroup>();
                layout.padding = new RectOffset(5, 5, 1, 1);
                layout.childControlWidth = layout.childControlHeight = true;
                var fitter = go.GetComponent<ContentSizeFitter>();
                fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                var text = KhrDebugTheme.Label(rt, string.Empty, KhrDebugTheme.SmallFontSize, Color.white);
                _labels.Add((go, text));
            }
            return _labels[index];
        }

        private void Segment(Vector3 a, Vector3 b, Color color, float width)
        {
            if (_lineRoot == null) return;
            LineRenderer line;
            if (_usedLines < _lines.Count) line = _lines[_usedLines];
            else
            {
                var go = new GameObject("Line");
                go.transform.SetParent(_lineRoot.transform, false);
                line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                line.numCapVertices = 0;
                line.alignment = LineAlignment.View;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.sharedMaterial = Material();
                _lines.Add(line);
            }
            _usedLines++;
            line.enabled = true;
            line.SetPosition(0, a);
            line.SetPosition(1, b);
            line.startColor = line.endColor = color;
            line.widthMultiplier = width;
        }

        // Unlit vertex colour, no depth test, overlay queue: the lines stay readable through the body.
        private Material Material()
        {
            if (_material != null) return _material;
            var shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            if (shader != null && shader.name == "Hidden/Internal-Colored")
            {
                _material.SetInt("_ZTest", (int)CompareFunction.Always);
                _material.SetInt("_ZWrite", 0);
                _material.SetInt("_Cull", (int)CullMode.Off);
                _material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                _material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            }
            _material.renderQueue = (int)RenderQueue.Overlay;
            return _material;
        }

        public void Dispose()
        {
            KhrFind.Destroy(_lineRoot);
            KhrFind.Destroy(_material);
        }
    }
}
