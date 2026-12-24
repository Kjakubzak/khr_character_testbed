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

        /// <summary>Whether this host's camera view applied a file projection to the Main Camera.</summary>
        internal bool AppliedFileProjection;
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
