using System.Collections.Generic;
using KhrCharacterDebug;
using UnityEngine;

namespace Samples.Shared.SemanticDebug
{
    /// <summary>
    /// The sample-hub side of the semantic debug views: it applies this scene's tool table, forwards Tab and the
    /// overlay keys under the samples' shortcut rules (never while typing in a field), follows the <c>H</c> hide-all
    /// state, and turns ordinary panel labels light grey while Debug mode is on. It docks the Debug panel below the
    /// Camera panel and moves the Inspect panel to the bottom-left corner while the Debug panel shows. The views
    /// themselves are the debug core's <see cref="KhrCharacterSemanticDebug"/>, added only when Debug mode is first
    /// used here.
    /// </summary>
    [DefaultExecutionOrder(190)]
    [DisallowMultipleComponent]
    public class SemanticDebugHost : MonoBehaviour
    {
        public const string ObjectName = "SemanticDebugHost";

        /// <summary>Below this height the column under the Camera panel is too short for the Debug panel.</summary>
        public const float MinDebugHeight = 300f;

        // With additive scenes several hosts exist; the first one alone writes the tint, from all of them.
        private static readonly List<SemanticDebugHost> Hosts = new List<SemanticDebugHost>();

        private KhrCharacterSemanticDebug _core;
        private bool _sceneOn;
        private bool _openedForHubSwitch;
        private AssetVisualizer _visualizer;
        private bool _skeletonHiddenForRoles;
        private bool _docked;
        private AssetInspectionPanel _inspect;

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
            if (_core != null) _core.HiddenByHost = DemoShortcuts.AllUiHidden || CameraControlPanel.OtherUiHidden;
            DockPanels();
            SyncSkeletonOverlay();
        }

        private void DockPanels()
        {
            if (Panel != null && !_docked)
            {
                _docked = true;
                var camera = InScene<CameraControlPanel>();
                if (camera != null && camera.Panel != null) DockBelow(Panel, camera.Panel);
            }
            bool left = _core != null && _core.Shown;
            if (_inspect == null && left) _inspect = InScene<AssetInspectionPanel>();
            if (_inspect != null && _inspect.DockLeft != left) _inspect.DockLeft = left;
        }

        private static void DockBelow(KhrDebugPanel panel, RectTransform camera)
        {
            var screen = (RectTransform)camera.GetComponentInParent<Canvas>().rootCanvas.transform;
            var corners = new Vector3[4];
            camera.GetWorldCorners(corners);
            Vector2 bottomLeft = screen.InverseTransformPoint(corners[0]);
            var (top, right) = DebugDock(screen.rect.height, screen.rect.yMax - bottomLeft.y, screen.rect.xMax - bottomLeft.x);
            panel.DockRight(top, KhrDebugPanel.DockMargin, right);
        }

        /// <summary>
        /// The Debug panel's top and right insets for a Camera panel whose bottom-left corner is
        /// <paramref name="cameraBottom"/> below the screen's top and <paramref name="cameraLeft"/> left of its right edge:
        /// the right column below the Camera panel, or on a screen too short for that, the whole height beside it.
        /// </summary>
        public static (float Top, float Right) DebugDock(float screenHeight, float cameraBottom, float cameraLeft)
        {
            const float margin = KhrDebugPanel.DockMargin;
            float below = cameraBottom + margin;
            return screenHeight - below - margin >= MinDebugHeight ? (below, margin) : (margin, cameraLeft + margin);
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
            _core.HiddenByHost = DemoShortcuts.AllUiHidden || CameraControlPanel.OtherUiHidden;
            return _core;
        }
    }
}
