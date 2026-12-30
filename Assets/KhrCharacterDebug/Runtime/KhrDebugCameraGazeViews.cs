using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityGLTF.KhrCharacter;

namespace KhrCharacterDebug
{
    internal static class DebugColors
    {
        public static Color File => SemanticDebugStyle.TextColor(DebugClass.File);
        public static Color Unity => SemanticDebugStyle.TextColor(DebugClass.Derived);
        public static Color Policy => SemanticDebugStyle.TextColor(DebugClass.Policy);
        public static Color Absent => SemanticDebugStyle.TextColor(DebugClass.Absent);
    }

    /// <summary>U-D4: each camera hint as the file defines it, at the hint node's initial pose, against the app's camera.</summary>
    public sealed class CameraHintsView : KhrDebugView
    {
        public override DebugTool Tool => DebugTool.CameraHints;
        public override string Title => "Camera hints";
        public override string WhatThisIs =>
            "Shows where each hint puts a camera and the lens from the file, next to the camera this app uses. A hint does not move the camera.";
        public override DebugClass[] Badges => new[] { DebugClass.File, DebugClass.Derived, DebugClass.Policy };

        private KhrCharacterSemanticDebug _owner;
        private FileFacts _file;
        private GameObject _restore;
        private readonly Dictionary<CameraHint, (bool Ok, Matrix4x4 Frame)> _frames = new Dictionary<CameraHint, (bool, Matrix4x4)>();
        private float _framesTakenAt = float.NegativeInfinity;
        private Text _sampleRow;
        private Text _mainLens;
        private Text _viewMatrixRow;
        private Text _hostNote;

        public override void Build(RectTransform body, GameObject subject, KhrCharacterSemanticDebug owner, string note)
        {
            _owner = owner;
            var file = KhrSourceJson.FactsFor(subject);
            _file = file;
            var set = subject.GetComponentInChildren<CameraHintSet>(true);
            var hints = file != null ? file.CameraHints : null;
            if ((hints == null || hints.Count == 0) && (set == null || set.Hints.Count == 0))
            {
                ClassRow(body, DebugClass.Absent, "No camera hints in this subject");
            }
            else if (hints == null)
            {
                ClassRow(body, DebugClass.Absent, "No source JSON: UnityGLTF's hint list only");
                foreach (var hint in set.Hints)
                    ClassRow(body, DebugClass.Derived, $"node {hint.NodeIndex} · role {hint.Role} · " + (hint.Projection != null ? "projection bound" : "no projection bound"));
            }
            else
            {
                CameraHint selected = null;
                if (set != null) set.TrySelectDefaultView(out selected);
                foreach (var fact in hints)
                {
                    var runtime = set?.Hints.FirstOrDefault(h => h.NodeIndex == fact.Node);
                    var block = KhrDebugPanel.Column(body, "Hint" + fact.Node, 2f);
                    ClassRow(block, DebugClass.File, $"{fact.DisplayName} · role {fact.Role} · node {fact.Node}");
                    if (fact.Role == CameraHintRoles.DefaultView)
                        ClassRow(block, DebugClass.Host, "default_view: a SHOULD for automatic choice only (CAM:103-107)");
                    if (selected != null && runtime == selected)
                        ClassRow(block, DebugClass.Derived, "UnityGLTF's automatic pick (TrySelectDefaultView): this hint");
                    foreach (var issue in CameraHintAudit.SpecChecks(fact, file.CameraCount, file.NodeCount))
                        ClassRow(block, issue.Class, issue.Text);
                    bool validCamera = CameraHintAudit.ValidIndex(fact.Camera, file.CameraCount);
                    if (validCamera)
                        ClassRow(block, DebugClass.File, $"camera {fact.Camera.Value}: {CameraHintAudit.Lens(file.Camera(fact.Camera.Value))}");
                    if (validCamera || fact.CameraToken == null)
                    {
                        var audit = CameraHintAudit.Classify(fact.Camera, fact.NodeCamera, runtime?.Projection != null);
                        ClassRow(block, audit.Class, audit.Text);
                    }
                    if (CameraHintAudit.ValidIndex(fact.TargetNode, file.NodeCount) && fact.TargetNode != fact.Node)
                        ClassRow(block, DebugClass.SpecCalc,
                            $"subject point: node {fact.TargetNode} \"{file.NodeName(fact.TargetNode.Value)}\". It does not orient the camera (CAM:68-72).");
                    if (validCamera)
                    {
                        int index = fact.Camera.Value;
                        var camera = file.Camera(index);
                        ActionButton(block, CameraHintAudit.UseLensLabel(index), () => ApplyProjection(index, camera, owner));
                    }
                }
            }
            _sampleRow = ClassRow(body, DebugClass.Policy, string.Empty);
            if (owner != null)
                _restore = ActionButton(body, CameraHintAudit.RestoreLensLabel, () =>
                {
                    owner.RestoreLens();
                    SlowRefresh();
                });
            _mainLens = ClassRow(body, DebugClass.Policy, string.Empty);
            _viewMatrixRow = ClassRow(body, DebugClass.Policy, string.Empty);
            _hostNote = ClassRow(body, DebugClass.Policy, string.Empty);
            SlowRefresh();
        }

        /// <summary>Shows <paramref name="note"/> in <paramref name="row"/>, or hides the row while it is empty.</summary>
        internal static void ShowHostNote(Text row, string note)
        {
            if (row == null) return;
            bool show = !string.IsNullOrEmpty(note);
            var go = row.transform.parent.gameObject;
            if (go.activeSelf != show) go.SetActive(show);
            if (show && row.text != note) row.text = note;
        }

        public static GameObject ActionButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            var go = DefaultControls.CreateButton(new DefaultControls.Resources());
            go.transform.SetParent(parent, false);
            go.GetComponentInChildren<Text>(true).text = label;
            go.AddComponent<LayoutElement>().minHeight = KhrDebugTheme.ControlHeight;
            var button = go.GetComponent<Button>();
            KhrDebugTheme.StyleButton(button);
            foreach (var t in go.GetComponentsInChildren<Text>(true)) t.fontSize = KhrDebugTheme.SmallFontSize;
            button.onClick.AddListener(onClick);
            return go;
        }

        private void ApplyProjection(int index, CameraFact camera, KhrCharacterSemanticDebug owner)
        {
            if (owner != null) owner.ApplyFileLens(index, camera);
            else if (Camera.main != null && camera != null) ApplyLens(Camera.main, camera);
            SlowRefresh();
        }

        /// <summary>Writes the file camera's projection, near and far planes to <paramref name="cam"/>.</summary>
        internal static void ApplyLens(Camera cam, CameraFact camera)
        {
            cam.orthographic = camera.Type == "orthographic";
            if (cam.orthographic) cam.orthographicSize = (float)(camera.Ymag ?? cam.orthographicSize);
            else if (camera.Yfov.HasValue) cam.fieldOfView = (float)(camera.Yfov.Value * Mathf.Rad2Deg);
            if (camera.Znear.HasValue) cam.nearClipPlane = (float)camera.Znear.Value;
            if (camera.Zfar.HasValue) cam.farClipPlane = (float)camera.Zfar.Value;
        }

        public override void SlowRefresh()
        {
            if (_sampleRow == null) return;
            int? applied = _owner != null && _owner.AppliedFileProjection ? _owner.AppliedFileCamera : null;
            _sampleRow.text = CameraHintAudit.SampleProjection(applied, applied.HasValue ? CameraHintAudit.CameraName(_file, applied.Value) : null).Text;
            if (_restore != null && _restore.activeSelf != applied.HasValue) _restore.SetActive(applied.HasValue);
            var cam = Camera.main;
            _mainLens.text = cam == null ? "No Main Camera in this scene"
                : (cam.orthographic ? $"Main Camera lens: orthographic, size {cam.orthographicSize.ToString("0.000", CultureInfo.InvariantCulture)}"
                    : $"Main Camera lens: perspective, fov {cam.fieldOfView.ToString("0.0", CultureInfo.InvariantCulture)}°") +
                  (LookingThrough(cam) ? " (the view shows this camera, so its frustum is not drawn)" : string.Empty);
            _viewMatrixRow.text = cam != null && ViewMatrixOverridden(cam)
                ? "Main Camera's view matrix is set directly. Changes to its Transform have no visible effect."
                : "Main Camera follows its Transform";
            ShowHostNote(_hostNote, _owner != null ? _owner.HostViewNote : null);
        }

        private static Camera[] _cameras = new Camera[4];
        private static readonly List<(float, Rect, bool)> OtherCameras = new List<(float, Rect, bool)>();

        /// <summary>Whether the Game view shows this camera's image (no other screen camera draws over it).</summary>
        public static bool LookingThrough(Camera cam)
        {
            if (_cameras.Length < Camera.allCamerasCount) _cameras = new Camera[Camera.allCamerasCount];
            int count = Camera.GetAllCameras(_cameras);
            OtherCameras.Clear();
            for (int i = 0; i < count; i++)
            {
                var other = _cameras[i];
                if (other == null || other == cam || !other.isActiveAndEnabled || other.targetTexture != null) continue;
                bool clears = other.clearFlags != CameraClearFlags.Depth && other.clearFlags != CameraClearFlags.Nothing;
                OtherCameras.Add((other.depth, other.rect, clears));
            }
            return FrustumMath.IsViewCamera(cam.depth, OtherCameras);
        }

        public static bool ViewMatrixOverridden(Camera cam)
        {
            var fromTransform = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * cam.transform.worldToLocalMatrix;
            var actual = cam.worldToCameraMatrix;
            for (int i = 0; i < 16; i++)
                if (Mathf.Abs(fromTransform[i] - actual[i]) > 1e-3f) return true;
            return false;
        }

        public override void DrawWorld(KhrDebugDraw draw, GameObject subject, KhrCharacterSemanticDebug owner)
        {
            if (owner == null || !owner.ShowFrusta) return;
            var set = subject.GetComponentInChildren<CameraHintSet>(true);
            var file = KhrSourceJson.FactsFor(subject);
            float aspect = Camera.main != null ? Camera.main.aspect : 16f / 9f;
            // UnityGLTF allocates per TryGetInitialCameraFrame call, so frames are re-read once a second.
            if (Time.unscaledTime >= _framesTakenAt + 1f)
            {
                _frames.Clear();
                _framesTakenAt = Time.unscaledTime;
            }
            if (set != null)
                foreach (var hint in set.Hints)
                {
                    if (hint?.Node == null) continue;
                    var root = hint.Node != set.transform && hint.Node.IsChildOf(set.transform) ? set.transform : null;
                    if (!_frames.TryGetValue(hint, out var cached))
                        _frames[hint] = cached = (set.TryGetInitialCameraFrame(hint, root, out var taken), taken);
                    if (!cached.Ok) continue;
                    var frame = cached.Frame;
                    var placed = root != null ? root.localToWorldMatrix * frame : frame;
                    Vector3 origin = placed.GetColumn(3);
                    Vector3 forward = -(Vector3)placed.GetColumn(2);
                    Vector3 up = placed.GetColumn(1);
                    var fact = file?.CameraHints.FirstOrDefault(h => h.Node == hint.NodeIndex);
                    string name = fact != null ? fact.DisplayName : DisplayNames.CameraHint(hint.Label, null, hint.Role);
                    var camera = fact?.Camera != null ? file.Camera(fact.Camera.Value) : null;
                    if (camera != null)
                    {
                        bool ortho = camera.Type == "orthographic";
                        float a = camera.AspectRatio.HasValue ? (float)camera.AspectRatio.Value : aspect;
                        var corners = FrustumMath.Corners(origin, forward, up, ortho, camera.Yfov ?? 0.8, camera.Ymag ?? 1, camera.Xmag ?? 0, a, 0.35f);
                        Frustum(draw, origin, corners, DebugColors.File, ortho, forward);
                        draw.Label(origin, $"{name} ({CameraHintAudit.Lens(camera)})", DebugColors.File);
                    }
                    else
                    {
                        draw.Line(origin, origin + forward * 0.25f, DebugColors.File, 0.006f);
                        draw.Label(origin, $"{name}: no projection in file", DebugColors.File);
                    }
                    draw.Circle(origin, 0.025f, DebugColors.File);
                    if (CameraHintSet.TryGetSubjectPoint(hint, out var point))
                    {
                        draw.Circle(point, 0.04f, DebugColors.File, 0.004f, dashed: true);
                        draw.Line(origin, point, DebugColors.File, 0.003f, dashed: true);
                        draw.Label(point, "subject point (does not orient the camera)", DebugColors.File);
                    }
                }
            var main = Camera.main;
            if (main != null && !LookingThrough(main))
            {
                var inverse = main.worldToCameraMatrix.inverse;
                Vector3 origin = inverse.MultiplyPoint(Vector3.zero);
                Vector3 forward = inverse.MultiplyVector(Vector3.back);
                Vector3 up = inverse.MultiplyVector(Vector3.up);
                var corners = FrustumMath.Corners(origin, forward, up, main.orthographic, main.fieldOfView * Mathf.Deg2Rad,
                    main.orthographicSize, main.orthographicSize * main.aspect, main.aspect, 0.5f);
                Frustum(draw, origin, corners, DebugColors.Policy, main.orthographic, forward);
            }
        }

        private static void Frustum(KhrDebugDraw draw, Vector3 origin, Vector3[] corners, Color color, bool ortho, Vector3 forward)
        {
            draw.Polyline(corners, color, 0.004f, false, true);
            for (int i = 0; i < 4; i++)
                draw.Line(ortho ? corners[i] - forward.normalized * 0.35f : origin, corners[i], color, 0.003f);
        }
    }

    /// <summary>U-D5: the file's passive look-at markers next to the Unity gaze adapter the app configured.</summary>
    public sealed class GazeView : KhrDebugView
    {
        public override DebugTool Tool => DebugTool.Gaze;
        public override string Title => "Look-at markers and gaze";
        public override string WhatThisIs =>
            "Shows the points of interest that the file marks, and what the Unity gaze adapter does. The spec does not link the two.";
        public override DebugClass[] Badges => new[] { DebugClass.File, DebugClass.Derived, DebugClass.Policy };

        /// <summary>A scene note: show the file's markers only, without the gaze adapter.</summary>
        public const string MarkerOnlyNote = "marker";

        private GameObject _subject;
        private KhrCharacterSemanticDebug _owner;
        private Text _hostNote;
        private GazeSolver _gaze;
        private GameObject _gazeSubject;
        private ExpressionController _controller;
        private Text _angles;
        private Text _levelWarning;
        private readonly List<(GazeWire Wire, Text Row)> _wires = new List<(GazeWire, Text)>();

        public override void Build(RectTransform body, GameObject subject, KhrCharacterSemanticDebug owner, string note)
        {
            _subject = subject;
            _owner = owner;
            var file = KhrSourceJson.FactsFor(subject);
            var markers = file != null ? file.LookAtMarkers : null;
            var set = subject.GetComponentInChildren<LookAtTargetSet>(true);
            if (markers != null && markers.Count > 0)
            {
                foreach (var marker in markers)
                    ClassRow(body, DebugClass.File, $"marker node {marker.Node} \"{marker.NodeName}\"" + (marker.Hint != null ? $" · hint {marker.Hint}" : string.Empty));
                Note(body, "A marker is a passive position with no side effects (LA:23). Its rotation and scale have no meaning (LA:47-53). It does not move the eyes or the head (LA:25).");
            }
            else if (set != null && set.Targets.Count > 0)
            {
                foreach (var target in set.Targets)
                    ClassRow(body, DebugClass.Derived, $"UnityGLTF marker \"{(target.Node != null ? target.Node.name : "?")}\"" + (target.Hint != null ? $" · hint {target.Hint}" : string.Empty));
            }
            else
            {
                ClassRow(body, DebugClass.Absent, "No look-at markers in this subject");
            }

            if (note == MarkerOnlyNote) return;
            _gaze = subject.GetComponentInChildren<GazeSolver>(true);
            _gazeSubject = subject;
            _controller = subject.GetComponentInChildren<ExpressionController>(true);
            if (_gaze == null)
            {
                ClassRow(body, DebugClass.Absent, "No gaze adapter on this subject (the spec requires none)");
                _rigRows = KhrDebugPanel.Column(body, "RigConstraints", 2f);
                SlowRefresh();
                return;
            }
            var chips = KhrDebugPanel.Row(body, "GazeBadges", 4f);
            KhrDebugTheme.Chip(chips, DebugClass.Derived);
            KhrDebugTheme.Chip(chips, DebugClass.Policy);
            KhrDebugTheme.WrappingLabel(chips, "UNITY adapter (GazeSolver), configured by this app, not spec", SemanticDebugStyle.Panel.FontSize, DebugColors.Unity);
            ClassRow(body, DebugClass.Policy, $"mode {_gaze.Mode}, weight {_gaze.Weight.ToString("0.00", CultureInfo.InvariantCulture)}, 90° saturation");
            _hostNote = ClassRow(body, DebugClass.Policy, string.Empty);
            RefreshHostNote();
            _levelWarning = ClassRow(body, DebugClass.Warning, string.Empty);
            _levelWarning.transform.parent.gameObject.SetActive(false);
            _angles = ClassRow(body, DebugClass.Derived, string.Empty);
            var names = new List<string>();
            if (file != null) names.AddRange(file.Expressions.Select(e => e.Name));
            else if (_controller != null) names.AddRange(_controller.Expressions.Select(h => h.Name));
            foreach (var wire in GazeMath.Wiring(new[] { _gaze.LookLeft, _gaze.LookRight, _gaze.LookUp, _gaze.LookDown }, names))
                _wires.Add((wire, ClassRow(body, wire.Index >= 0 ? DebugClass.Derived : DebugClass.Warning, wire.Text)));
            Note(body, "The adapter silently skips a name with no matching expression, so this list shows it.");
            LiveRefresh();
        }

        private bool TryFrame(out Transform frame, out Vector3 target)
        {
            frame = null;
            target = default;
            if (_gaze == null) return false;
            Transform head = null;
            var skeleton = _subject.GetComponent<SkeletonMap>();
            if (skeleton != null) skeleton.TryGetBone("head", out head);
            frame = _gaze.ReferenceFrame != null ? _gaze.ReferenceFrame : head != null ? head : _gaze.transform;
            switch (_gaze.Mode)
            {
                case GazeSolver.LookAtMode.Camera:
                    var cam = _gaze.TargetCamera != null ? _gaze.TargetCamera : Camera.main;
                    if (cam == null) return false;
                    target = cam.transform.position;
                    return true;
                case GazeSolver.LookAtMode.CustomTarget:
                    if (_gaze.Target == null) return false;
                    target = _gaze.Target.position;
                    return true;
                default:
                    return false;
            }
        }

        public override void LiveRefresh()
        {
            if (_gaze == null || _angles == null) return;
            bool hasTarget = TryFrame(out var frame, out var target);
            ShowLevelWarning(frame);
            if (!hasTarget)
            {
                _angles.text = $"no target in mode {_gaze.Mode}: the adapter writes nothing";
                return;
            }
            var (yaw, pitch) = GazeMath.YawPitch(frame.InverseTransformDirection(target - frame.position));
            var o = GazeMath.Outputs(yaw, pitch, _gaze.Weight);
            _angles.text = $"yaw {(yaw * Mathf.Rad2Deg).ToString("0.0", CultureInfo.InvariantCulture)}°  pitch {(pitch * Mathf.Rad2Deg).ToString("0.0", CultureInfo.InvariantCulture)}°  (GazeSolver locals, recomputed)";
            var outputs = new[] { o.LookLeft, o.LookRight, o.LookUp, o.LookDown };
            for (int i = 0; i < _wires.Count && i < 4; i++)
            {
                var (wire, row) = _wires[i];
                string u = wire.Index >= 0 && _controller?.Snapshot != null && wire.Index < _controller.Snapshot.U.Count
                    ? "  u " + SuppressionMath.F2(_controller.Snapshot.U[wire.Index]) : string.Empty;
                row.text = $"{wire.Text}  output {SuppressionMath.F2(outputs[i])}{u}";
            }
        }

        // The app may add or remove its rig constraints after the panel is built.
        public override void SlowRefresh()
        {
            RefreshHostNote();
            if (_rigRows == null || _subject == null) return;
            _rigLines.Clear();
            WritersView.ReadRigConstraints(_subject, _rigLines);
            string key = string.Join("\n", _rigLines);
            if (key == _rigKey) return;
            _rigKey = key;
            Clear(_rigRows);
            foreach (var line in _rigLines) ClassRow(_rigRows, DebugClass.Policy, line);
        }

        // The host note is about Main Camera, so it belongs here only while the camera is the gaze target.
        private void RefreshHostNote()
        {
            if (_hostNote == null) return;
            bool cameraMode = _gaze != null && _gaze.Mode == GazeSolver.LookAtMode.Camera;
            CameraHintsView.ShowHostNote(_hostNote, cameraMode && _owner != null ? _owner.HostViewNote : null);
        }

        /// <summary>
        /// The world anchors <see cref="DrawWorld"/> draws: each look-at marker, then the gaze target when it is a
        /// scene object. In Camera mode the target is the camera, which is left out.
        /// </summary>
        internal static void CollectPoints(GameObject subject, bool markerOnly, List<Vector3> points)
        {
            if (subject == null) return;
            var set = subject.GetComponentInChildren<LookAtTargetSet>(true);
            if (set != null)
                for (int i = 0; i < set.Targets.Count; i++)
                    if (LookAtTargetSet.TryGetTargetPoint(set.Targets[i], out var point)) points.Add(point);
            if (markerOnly) return;
            var gaze = subject.GetComponentInChildren<GazeSolver>(true);
            if (gaze != null && gaze.Mode == GazeSolver.LookAtMode.CustomTarget && gaze.Target != null)
                points.Add(gaze.Target.position);
        }

        private RectTransform _rigRows;
        private readonly List<string> _rigLines = new List<string>();
        private string _rigKey;

        // Only the raw head bone is checked, once, as first seen (the bind pose): a dedicated reference frame is the
        // app's choice, and a clip that turns the head would otherwise raise the warning. Refreshed with the readouts,
        // since a sample may set the reference frame after the panel is built.
        private void ShowLevelWarning(Transform frame)
        {
            if (_levelWarning == null || _subject == null) return;
            bool rawHead = frame != null && _gaze.ReferenceFrame == null && frame != _gaze.transform;
            if (rawHead && _checkedHead != frame)
            {
                _checkedHead = frame;
                _headLevelAtBind = GazeMath.FrameIsLevel(frame.rotation, _subject.transform.rotation);
            }
            bool warn = rawHead && !_headLevelAtBind;
            var row = _levelWarning.transform.parent.gameObject;
            if (row.activeSelf != warn) row.SetActive(warn);
            if (!warn) return;
            string text = $"The gaze frame is the head bone \"{frame.name}\". It is not level with the character. GazeSolver measures yaw and pitch on its axes, so the look outputs do not follow the target direction.";
            if (_levelWarning.text != text) _levelWarning.text = text;
        }

        private Transform _checkedHead;
        private bool _headLevelAtBind = true;

        public override void DrawWorld(KhrDebugDraw draw, GameObject subject, KhrCharacterSemanticDebug owner)
        {
            if (owner == null || !owner.ShowGaze) return;
            _subject = subject;
            var set = subject.GetComponentInChildren<LookAtTargetSet>(true);
            var file = KhrSourceJson.FactsFor(subject);
            Vector3? marker = null;
            if (set != null)
                for (int i = 0; i < set.Targets.Count; i++)
                {
                    if (!LookAtTargetSet.TryGetTargetPoint(set.Targets[i], out var point)) continue;
                    marker = marker ?? point;
                    draw.Circle(point, 0.035f, DebugColors.File, 0.004f);
                    // UnityGLTF keeps the markers in node order, which is the file's order.
                    string name = file != null && i < file.LookAtMarkers.Count ? file.LookAtMarkers[i].NodeName : null;
                    draw.Label(point, "look-at marker (passive point)" + (name != null ? $" \"{name}\"" : string.Empty), DebugColors.File);
                }
            if (owner.GetNote(DebugTool.Gaze) == MarkerOnlyNote) return;
            if (_gaze == null || _gazeSubject != subject)
            {
                _gaze = subject.GetComponentInChildren<GazeSolver>(true);
                _gazeSubject = subject;
            }
            if (!TryFrame(out var frame, out var gazeTarget)) return;
            draw.Triangle(gazeTarget, 0.04f, DebugColors.Policy);
            draw.Label(gazeTarget, "gaze target (this app)", DebugColors.Policy);
            float axis = 0.08f;
            draw.Line(frame.position, frame.position + frame.right * axis, DebugColors.Unity, 0.003f);
            draw.Line(frame.position, frame.position + frame.up * axis, DebugColors.Unity, 0.003f);
            draw.Line(frame.position, frame.position + frame.forward * axis * 1.5f, DebugColors.Unity, 0.004f);
            draw.Line(frame.position, gazeTarget, DebugColors.Unity, 0.002f, dashed: true);
            if (marker.HasValue)
            {
                draw.Line(marker.Value, gazeTarget, DebugColors.Absent, 0.002f, dashed: true);
                draw.Label((marker.Value + gazeTarget) * 0.5f, "not linked", DebugColors.Absent);
            }
        }
    }
}
