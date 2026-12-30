using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KhrCharacterDebug
{
    /// <summary>
    /// Entry point of the KHR_character semantic debug views. Add it to any scene that imports glTF through UnityGLTF:
    /// it finds subjects by component and, when shown, opens a panel that keeps what the file says (FILE, SPEC-CALC),
    /// what Unity built (UNITY) and what the app chose (POLICY) apart. Nothing is created until the first
    /// <see cref="Show"/>; afterwards the panel is hidden with a CanvasGroup, never deactivated.
    /// </summary>
    [DefaultExecutionOrder(200)]
    [DisallowMultipleComponent]
    public class KhrCharacterSemanticDebug : MonoBehaviour
    {
        [Tooltip("Read the keys below. Turn off when the host reads its own input and forwards presses to HandleKey().")]
        public bool HandleKeys = true;
        public KeyCode ToggleKey = KeyCode.Tab;
        public KeyCode FrustaKey = KeyCode.C;
        public KeyCode GazeKey = KeyCode.G;
        public KeyCode RolesKey = KeyCode.L;
        public KeyCode FreezeKey = KeyCode.Z;
        public bool ShowOnStart;

        /// <summary>When it returns true the keys are ignored. Defaults to "a text field has focus".</summary>
        public Func<bool> InputBlocked;

        /// <summary>Set by a host "hide all UI" action; hides the panel and every overlay without forgetting their state.</summary>
        public bool HiddenByHost { get; set; }

        /// <summary>Stops the live readouts (Z).</summary>
        public bool Frozen { get; set; }

        public bool ShowFrusta { get; set; }
        public bool ShowGaze { get; set; }
        public bool ShowRoles { get; set; }

        /// <summary>Adds a legend row of the Unicode glyphs, to check whether the font draws them.</summary>
        public bool ShowGlyphCheck;

        /// <summary>The key hint printed in the title bar.</summary>
        public string ToggleHint = "Tab hides";

        /// <summary>How to get a subject in this app, added to the "No subject loaded" line (for example "click Load character").</summary>
        public string NoSubjectHint;

        public KhrDebugPanel Panel { get; private set; }

        /// <summary>The suppression target the graph highlights; per host, cleared when the subject changes.</summary>
        internal int SuppressionFocus = -1;

        /// <summary>Whether the Camera hints card applied a file lens to Main Camera.</summary>
        public bool AppliedFileProjection
        {
            get => _appliedFileProjection;
            internal set => SetProjection(value, value ? AppliedFileCamera : null);
        }

        /// <summary>The index of the file camera whose lens Main Camera uses, or null.</summary>
        public int? AppliedFileCamera { get; private set; }

        private bool _appliedFileProjection;

        /// <summary>Raised when <see cref="AppliedFileProjection"/> or <see cref="AppliedFileCamera"/> changes.</summary>
        public event Action ProjectionChanged;

        private Camera _savedLensCamera;
        private (bool Orthographic, float Size, float Fov, float Near, float Far)? _savedLens;

        private void SetProjection(bool applied, int? camera)
        {
            if (_appliedFileProjection == applied && AppliedFileCamera == camera) return;
            _appliedFileProjection = applied;
            AppliedFileCamera = camera;
            ProjectionChanged?.Invoke();
        }

        /// <summary>
        /// Gives Main Camera the lens of file camera <paramref name="index"/>. The first apply saves Main Camera's own
        /// lens for <see cref="RestoreLens"/>; a second apply (another file camera) does not save again.
        /// </summary>
        internal void ApplyFileLens(int index, CameraFact camera)
        {
            var cam = Camera.main;
            if (cam == null || camera == null) return;
            if (!_appliedFileProjection || _savedLens == null)
            {
                _savedLensCamera = cam;
                _savedLens = (cam.orthographic, cam.orthographicSize, cam.fieldOfView, cam.nearClipPlane, cam.farClipPlane);
            }
            CameraHintsView.ApplyLens(cam, camera);
            SetProjection(true, index);
        }

        /// <summary>Writes back the lens saved by the first <see cref="ApplyFileLens"/> and clears the applied state.</summary>
        internal void RestoreLens()
        {
            if (_savedLens.HasValue && _savedLensCamera != null)
            {
                var lens = _savedLens.Value;
                _savedLensCamera.orthographic = lens.Orthographic;
                _savedLensCamera.orthographicSize = lens.Size;
                _savedLensCamera.fieldOfView = lens.Fov;
                _savedLensCamera.nearClipPlane = lens.Near;
                _savedLensCamera.farClipPlane = lens.Far;
            }
            _savedLens = null;
            _savedLensCamera = null;
            SetProjection(false, null);
        }

        /// <summary>
        /// A host sentence about how the app moves Main Camera. It shows as a POLICY row on the Camera hints card and,
        /// while the gaze adapter is in Camera mode, on the Look-at card. Empty or null hides the row.
        /// </summary>
        public string HostViewNote { get; set; }

        /// <summary>
        /// Called each frame the panel draws, between the views' 3D overlays and the label layout, so a host can add
        /// its own lines and labels (for example a label at an app-placed target). An exception is logged once.
        /// </summary>
        public Action<KhrDebugDraw> HostDraw { get; set; }

        public bool Shown { get; private set; }

        /// <summary>Raised after Show, Hide or an overlay change.</summary>
        public event Action StateChanged;

        private readonly Dictionary<DebugTool, ToolAvailability> _availability = new Dictionary<DebugTool, ToolAvailability>();
        private readonly Dictionary<DebugTool, string> _notes = new Dictionary<DebugTool, string>();

        public ToolAvailability GetAvailability(DebugTool tool) =>
            _availability.TryGetValue(tool, out var a) ? a
            : tool == DebugTool.Provenance ? ToolAvailability.OnByDefault : ToolAvailability.Offered;

        /// <summary>The tool has a button in this scene (offered or open by default).</summary>
        public bool Offers(DebugTool tool)
        {
            var availability = GetAvailability(tool);
            return availability == ToolAvailability.Offered || availability == ToolAvailability.OnByDefault;
        }

        public string GetNote(DebugTool tool) => _notes.TryGetValue(tool, out var note) ? note : null;

        /// <summary>Which tools this scene offers and which start open; an app sets this per scene.</summary>
        public void SetAvailability(DebugTool tool, ToolAvailability availability, string note = null)
        {
            _availability[tool] = availability;
            if (note == null) _notes.Remove(tool);
            else _notes[tool] = note;
            if (Panel != null) Panel.RebuildToolbar();
        }

        public void Show()
        {
            KhrDebugLog.EnsureInstalled();
            if (Panel == null) Panel = KhrDebugPanel.Create(this);
            if (Panel == null) return;
            Shown = true;
            ApplyVisibility();
            StateChanged?.Invoke();
        }

        public void Hide()
        {
            Shown = false;
            ApplyVisibility();
            StateChanged?.Invoke();
        }

        public void Toggle()
        {
            if (Shown) Hide();
            else Show();
        }

        /// <summary>Whether the 3D overlay of <paramref name="tool"/> draws now: the panel exists with a subject, the
        /// host does not hide it, the scene offers the tool and its switch is on.</summary>
        public bool OverlayDrawn(DebugTool tool)
        {
            if (Panel == null || Panel.Subject == null || HiddenByHost) return false;
            if (GetAvailability(tool) == ToolAvailability.NotOffered) return false;
            switch (tool)
            {
                case DebugTool.CameraHints: return ShowFrusta;
                case DebugTool.Gaze: return ShowGaze;
                case DebugTool.SkeletonRoles: return ShowRoles;
                default: return false;
            }
        }

        /// <summary>
        /// Fills <paramref name="points"/> with the world anchors the overlay of <paramref name="tool"/> draws, so a
        /// host can keep them in view. Look-at: each look-at marker, and the gaze target when it is a scene object (in
        /// Camera mode the target is the camera itself, so it is left out). Empty while the overlay is not drawn.
        /// </summary>
        public void OverlayPoints(DebugTool tool, List<Vector3> points)
        {
            if (points == null) return;
            points.Clear();
            if (!OverlayDrawn(tool)) return;
            if (tool == DebugTool.Gaze) GazeView.CollectPoints(Panel.Subject, GetNote(DebugTool.Gaze) == GazeView.MarkerOnlyNote, points);
        }

        public void ToggleFrusta() { ShowFrusta = !ShowFrusta; StateChanged?.Invoke(); }
        public void ToggleGaze() { ShowGaze = !ShowGaze; StateChanged?.Invoke(); }
        public void ToggleRoles() { ShowRoles = !ShowRoles; StateChanged?.Invoke(); }
        public void ToggleFreeze() { Frozen = !Frozen; StateChanged?.Invoke(); }

        private void Start()
        {
            if (ShowOnStart) Show();
        }

        private void Update()
        {
            if (!HandleKeys || IsBlocked()) return;
            if (KhrDebugInput.KeyDown(ToggleKey)) HandleKey(ToggleKey);
            if (KhrDebugInput.KeyDown(FrustaKey)) HandleKey(FrustaKey);
            if (KhrDebugInput.KeyDown(GazeKey)) HandleKey(GazeKey);
            if (KhrDebugInput.KeyDown(RolesKey)) HandleKey(RolesKey);
            if (KhrDebugInput.KeyDown(FreezeKey)) HandleKey(FreezeKey);
        }

        /// <summary>
        /// One key press, as the built-in keys handle it; hosts that read their own input forward keys here. An overlay
        /// key works only once the panel exists and only where its tool is offered. Returns whether the key did anything.
        /// </summary>
        public bool HandleKey(KeyCode key)
        {
            if (key == ToggleKey)
            {
                Toggle();
                return true;
            }
            if (Panel == null) return false;
            if (key == FrustaKey && Offers(DebugTool.CameraHints)) ToggleFrusta();
            else if (key == GazeKey && Offers(DebugTool.Gaze)) ToggleGaze();
            else if (key == RolesKey && Offers(DebugTool.SkeletonRoles)) ToggleRoles();
            else if (key == FreezeKey) ToggleFreeze();
            else return false;
            return true;
        }

        private void LateUpdate()
        {
            if (Panel == null) return;
            ApplyVisibility();
            Panel.Tick();
        }

        private void OnDestroy()
        {
            if (Panel != null) KhrFind.Destroy(Panel.gameObject);
        }

        private void ApplyVisibility()
        {
            if (Panel != null) Panel.SetVisible(Shown && !HiddenByHost, !HiddenByHost);
        }

        private bool IsBlocked()
        {
            if (InputBlocked != null) return InputBlocked();
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return selected != null && selected.GetComponent<InputField>() != null;
        }
    }
}
