using System.Collections.Generic;
using KhrCharacterDebug;
using UnityEngine;

namespace Samples.Shared.SemanticDebug
{
    /// <summary>
    /// The sample-hub side of the semantic debug views: it applies this scene's tool table, forwards Tab and the
    /// overlay keys under the samples' shortcut rules (never while typing in a field), follows the <c>H</c> hide-all
    /// state, and turns ordinary panel labels light grey while Debug mode is on. Every frame it solves this scene's
    /// layout (<see cref="PanelLayout"/>) and docks the panels on it: the scene panel and Inspect in the left column,
    /// the Camera panel at the top-right of the free centre, the Debug panel in the right column. The views
    /// themselves are the debug core's <see cref="KhrCharacterSemanticDebug"/>, added only when Debug mode is first
    /// used here.
    /// </summary>
    [DefaultExecutionOrder(190)]
    [DisallowMultipleComponent]
    public class SemanticDebugHost : MonoBehaviour
    {
        public const string ObjectName = "SemanticDebugHost";

        // With additive scenes several hosts exist; the first one alone writes the tint, from all of them.
        private static readonly List<SemanticDebugHost> Hosts = new List<SemanticDebugHost>();

        private KhrCharacterSemanticDebug _core;
        private bool _sceneOn;
        private bool _openedForHubSwitch;
        private AssetVisualizer _visualizer;
        private bool _skeletonHiddenForRoles;
        private KhrDebugPanel _dockedPanel;
        private Rect _dockedRight;
        private AssetInspectionPanel _inspect;
        private CameraControlPanel _camera;
        private bool _panelsSearched;

        /// <summary>The regions the first host solved this frame; the motion credit strip centres on them. Null while
        /// no host has docked.</summary>
        public static PanelRegions? CurrentRegions { get; private set; }

        /// <summary>Debug mode is on in this scene: switched on in the hub, or by the first Tab here.</summary>
        public bool Active => SemanticDebugMode.Enabled || _sceneOn;

        public KhrDebugPanel Panel => _core != null ? _core.Panel : null;
        public KhrCharacterSemanticDebug Core => _core;
        private string SceneName => gameObject.scene.name;

        private void OnEnable()
        {
            Hosts.Add(this);
            // The hub switch is on, so the panel will open here: catch UnityGLTF's import messages from the start.
            if (SemanticDebugMode.Enabled) KhrDebugLog.EnsureInstalled();
        }

        private void OnDisable()
        {
            Hosts.Remove(this);
            if (Hosts.Count == 0) CurrentRegions = null;
            SyncTint();
        }

        private static void SyncTint()
        {
            bool any = false;
            foreach (var host in Hosts) any |= host.Active;
            if (DemoUiBuilder.DebugTint != any) DemoUiBuilder.DebugTint = any;
        }

        private void Update()
        {
            if (Hosts.Count > 0 && Hosts[0] == this) SyncTint();
            // The hub switch opens the panel once per scene; after that Tab decides.
            if (SemanticDebugMode.Enabled && !_openedForHubSwitch && SceneToolTable.HasPanel(SceneName))
            {
                _openedForHubSwitch = true;
                if (_core == null || !_core.Shown) EnsureCore().Show();
            }
            if (DemoShortcuts.IsTypingInField()) return;
            if (KhrDebugInput.KeyDown(KeyCode.Tab)) HandleTab();
            if (_core == null) return;
            if (KhrDebugInput.KeyDown(_core.FrustaKey)) _core.HandleKey(_core.FrustaKey);
            if (KhrDebugInput.KeyDown(_core.GazeKey)) _core.HandleKey(_core.GazeKey);
            if (KhrDebugInput.KeyDown(_core.RolesKey)) _core.HandleKey(_core.RolesKey);
            if (KhrDebugInput.KeyDown(_core.FreezeKey)) _core.HandleKey(_core.FreezeKey);
        }

        private void LateUpdate()
        {
            if (_core != null) _core.HiddenByHost = UiVisibility.IsHidden(UiVisibility.DebugPanel);
            DockPanels();
            SyncSkeletonOverlay();
        }

        private void DockPanels()
        {
            if (!_panelsSearched)
            {
                _panelsSearched = true;
                _inspect = InScene<AssetInspectionPanel>();
                _camera = InScene<CameraControlPanel>();
            }
            if (!TryLogicalScreen(out var screen)) return;
            var panel = Panel;
            var regions = PanelLayout.Solve(screen.x, screen.y, panel != null && _core.Shown);
            if (Hosts.Count > 0 && Hosts[0] == this) CurrentRegions = regions;

            if (panel != null && regions.HasRight && (panel != _dockedPanel || regions.Right != _dockedRight))
            {
                panel.DockRect(regions.Right);
                _dockedPanel = panel;
                _dockedRight = regions.Right;
            }

            bool inspectInColumn = _inspect != null && _inspect.Panel != null && !UiVisibility.IsUserHidden(UiVisibility.InspectPanel);
            var column = SceneColumn(regions, inspectInColumn ? AssetInspectionPanel.InterimHeight(screen.y) : 0f);
            var scene = gameObject.scene;
            foreach (var builder in DemoUiBuilder.Live)
            {
                if (!builder.IsScenePanel || builder.gameObject.scene != scene) continue;
                builder.Rail = regions.LeftRail;
                if (!builder.Rail) builder.Dock(column);
                else if (builder.RailExpanded) builder.Dock(new Rect(column.x, column.y, PanelLayout.LeftMinWidth, column.height));
                else builder.Dock(new Rect(column.x, column.y, PanelLayout.RailWidth, column.height));
            }
            if (_inspect != null) _inspect.Dock(AssetInspectionPanel.InterimRect(regions));
            if (_camera != null) _camera.Dock(CameraControlPanel.InterimRect(regions));
        }

        // The logical screen is a sample canvas's size: the Screen size divided by the UI scale.
        private bool TryLogicalScreen(out Vector2 size)
        {
            RectTransform canvas = Panel != null ? (RectTransform)Panel.transform : null;
            if (canvas == null)
                foreach (var builder in DemoUiBuilder.Live)
                    if (builder.gameObject.scene == gameObject.scene) { canvas = (RectTransform)builder.transform; break; }
            size = canvas != null ? canvas.rect.size : Vector2.zero;
            return size.x > 0f && size.y > 0f;
        }

        /// <summary>
        /// The part of the left column the scene panel may fill: all of it, less Inspect's
        /// <paramref name="inspectHeight"/> and a margin when Inspect shares it. The rail keeps the whole column.
        /// </summary>
        public static Rect SceneColumn(PanelRegions regions, float inspectHeight)
        {
            var left = regions.Left;
            if (regions.LeftRail || inspectHeight <= 0f) return left;
            return new Rect(left.x, left.y, left.width, Mathf.Max(0f, left.height - inspectHeight - PanelLayout.Margin));
        }

        private T InScene<T>() where T : Component
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>();
                if (found != null) return found;
            }
            return null;
        }

        // The role labels (L) replace the Inspect skeleton (K) while they show, and give it back afterwards.
        private void SyncSkeletonOverlay()
        {
            bool roles = _core != null && _core.ShowRoles;
            if (!roles && !_skeletonHiddenForRoles) return;
            if (_visualizer == null) _visualizer = InScene<AssetVisualizer>();
            if (_visualizer == null) return;
            if (roles && _visualizer.ShowSkeleton)
            {
                _visualizer.ShowSkeleton = false;
                _skeletonHiddenForRoles = true;
            }
            else if (!roles && _skeletonHiddenForRoles)
            {
                _visualizer.ShowSkeleton = true;
                _skeletonHiddenForRoles = false;
            }
        }

        /// <summary>Tab: the first press turns Debug mode on for this scene and opens the panel; later presses show or hide it.</summary>
        public void HandleTab()
        {
            if (!SceneToolTable.HasPanel(SceneName)) return;
            _sceneOn = true;
            _openedForHubSwitch = true;
            SyncTint();
            var core = EnsureCore();
            if (core.Panel == null) core.Show();
            else core.Toggle();
        }

        private KhrCharacterSemanticDebug EnsureCore()
        {
            if (_core != null) return _core;
            _core = gameObject.AddComponent<KhrCharacterSemanticDebug>();
            _core.HandleKeys = false;
            _core.ToggleHint = "Tab hides  ·  H hides all";
            _core.NoSubjectHint = SceneToolTable.NoSubjectHint(SceneName);
            foreach (DebugTool tool in System.Enum.GetValues(typeof(DebugTool)))
                _core.SetAvailability(tool, SceneToolTable.Get(SceneName, tool), SceneToolTable.Note(SceneName, tool));
            _core.HiddenByHost = UiVisibility.IsHidden(UiVisibility.DebugPanel);
            return _core;
        }
    }
}
