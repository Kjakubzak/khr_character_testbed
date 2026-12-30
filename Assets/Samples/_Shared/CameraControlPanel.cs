using KhrCharacterDebug;
using UnityEngine;
using UnityEngine.UI;

namespace Samples.Shared
{
    /// <summary>
    /// Self-building runtime camera-control + QoL panel. Finds the scene's <see cref="OrbitCameraRig"/> via
    /// <c>Camera.main</c> and, if present, builds a docked uGUI panel: orbit/pitch/zoom + pan + FOV sliders (all
    /// two-way synced), Reset View / Reset Pan-FOV, view presets (Front/3-4/Side/Back/Top), Auto-rotate, Head/Full
    /// framing, Hide-other-UI, and a keyboard legend. No-ops gracefully on scenes without an orbit camera (e.g. the
    /// hub). RP-agnostic Screen-Space-Overlay uGUI.
    /// </summary>
    [DisallowMultipleComponent]
    public class CameraControlPanel : MonoBehaviour
    {
        // World-space ± range (metres) of the Pan X/Y sliders, measured from the framed pivot.
        private const float PanRange = 2f;

        private OrbitCameraRig _rig;
        private DemoUiBuilder _ui;
        private Slider _yaw;
        private Slider _pitch;
        private Slider _zoom;
        private Slider _panX;
        private Slider _panY;
        private Slider _fov;
        private bool _headFraming;

        /// <summary>True while this scene's "Hide other UI" is on: every other panel, the Semantic debug panel included,
        /// is user-hidden in <see cref="UiVisibility"/>.</summary>
        public static bool OtherUiHidden
        {
            get => UiVisibility.OthersHidden(UiVisibility.CameraPanel);
            set => UiVisibility.SetOthersHidden(UiVisibility.CameraPanel, value);
        }

        /// <summary>The docked panel, or null in a scene without an orbit camera.</summary>
        public RectTransform Panel => _ui != null ? _ui.Panel : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlaySession() => OtherUiHidden = false;

        private void OnDestroy() => OtherUiHidden = false;

        private void Start()
        {
            var cam = Camera.main;
            _rig = cam != null ? cam.GetComponent<OrbitCameraRig>() : null;
            if (_rig == null) return; // no orbit camera in this scene -> nothing to control

            _ui = DemoUiBuilder.Create("Camera", Size, this);
            _ui.VisibilityId = UiVisibility.CameraPanel;
            _ui.Dock(InterimRect(PanelLayout.Solve(Screen.width / UiScale.Value, Screen.height / UiScale.Value, false)));

            _yaw = _ui.AddSlider("Orbit (Yaw)", v => { _rig.Yaw = v; _rig.Apply(); }, -180f, 180f, WrapYaw(_rig.Yaw));
            _pitch = _ui.AddSlider("Pitch", v => { _rig.Pitch = v; _rig.Apply(); }, _rig.MinPitch, _rig.MaxPitch, _rig.Pitch);
            _zoom = _ui.AddSlider("Zoom (Distance)", v => { _rig.Distance = v; _rig.Apply(); }, _rig.MinDistance, _rig.MaxDistance, _rig.Distance);

            // Pan X/Y drive a world-space offset from the framed pivot; FOV drives the camera lens (clamped by the rig).
            _panX = _ui.AddSlider("Pan X", v => _rig.SetPivotOffsetXY(v, _panY != null ? _panY.value : 0f), -PanRange, PanRange, 0f);
            _panY = _ui.AddSlider("Pan Y", v => _rig.SetPivotOffsetXY(_panX != null ? _panX.value : 0f, v), -PanRange, PanRange, 0f);
            _fov = _ui.AddSlider("FOV", v => _rig.Fov = v, _rig.MinFov, _rig.MaxFov, _rig.Fov);

            _ui.AddButton("Reset View", () => { _rig.ResetView(); SyncPanSliders(); });
            _ui.AddButton("Reset Pan/FOV", () => { _rig.PanReset(); _rig.ResetFov(); SyncPanSliders(); });

            _ui.AddButton("Front", () => _rig.ApplyPreset(CameraPreset.Front));
            _ui.AddButton("3/4 View", () => _rig.ApplyPreset(CameraPreset.ThreeQuarter));
            _ui.AddButton("Side", () => _rig.ApplyPreset(CameraPreset.Side));
            _ui.AddButton("Back", () => _rig.ApplyPreset(CameraPreset.Back));
            _ui.AddButton("Top", () => _rig.ApplyPreset(CameraPreset.Top));

            _ui.AddToggle("Auto-rotate", on => _rig.AutoRotate = on, _rig.AutoRotate);
            _ui.AddToggle("Head framing", on => { _headFraming = on; _rig.SetFraming(on); }, _headFraming);
            _ui.AddToggle("Hide other UI", HideOtherUi, false);

            _ui.AddLabel("LMB drag: orbit \u00b7 Scroll: zoom");
            _ui.AddLabel("Keys: Arrows orbit \u00b7 WASD pan \u00b7 Q/E dolly");
            _ui.AddLabel("1-5 views \u00b7 F frame \u00b7 R reset \u00b7 H help");
        }

        // Keep the sliders in sync with the rig (mouse-orbit, auto-rotate, keyboard pan/dolly/FOV) without
        // re-triggering their callbacks.
        private void Update()
        {
            if (_rig == null) return;
            if (_yaw != null) _yaw.SetValueWithoutNotify(WrapYaw(_rig.Yaw));
            if (_pitch != null) _pitch.SetValueWithoutNotify(Mathf.Clamp(_rig.Pitch, _rig.MinPitch, _rig.MaxPitch));
            if (_zoom != null) _zoom.SetValueWithoutNotify(Mathf.Clamp(_rig.Distance, _rig.MinDistance, _rig.MaxDistance));
            if (_fov != null) _fov.SetValueWithoutNotify(Mathf.Clamp(_rig.Fov, _rig.MinFov, _rig.MaxFov));
            SyncPanSliders();
        }

        // Reflect the live pivot offset (framed baseline -> current pivot) on the pan sliders.
        private void SyncPanSliders()
        {
            if (_rig == null) return;
            var offset = _rig.Pivot - _rig.ShotPivot;
            if (_panX != null) _panX.SetValueWithoutNotify(Mathf.Clamp(offset.x, -PanRange, PanRange));
            if (_panY != null) _panY.SetValueWithoutNotify(Mathf.Clamp(offset.y, -PanRange, PanRange));
        }

        // Hides every OTHER panel (the scene's panel, Inspect, the Semantic debug panel) for a clean view, keeping this
        // camera panel visible.
        public void HideOtherUi(bool hide) => OtherUiHidden = hide;

        private static float WrapYaw(float yaw) => Mathf.Repeat(yaw + 180f, 360f) - 180f;

        /// <summary>The panel's size; it fits its rows up to this height.</summary>
        public static readonly Vector2 Size = new Vector2(300f, 470f);

        /// <summary>Puts the panel at <paramref name="rect"/>, fitted to its rows (see <see cref="DemoUiBuilder.Dock"/>).</summary>
        public void Dock(Rect rect)
        {
            if (_ui != null) _ui.Dock(rect);
        }

        /// <summary>
        /// Where the panel goes until the View bar replaces it: the top-right corner of the free centre, beside the
        /// Debug column while that shows. It may cover a corner of the View bar region, which nothing else uses yet.
        /// </summary>
        public static Rect InterimRect(PanelRegions regions)
        {
            const float margin = PanelLayout.Margin;
            float right = regions.HasRight ? regions.Right.xMin - margin : regions.Screen.width - margin;
            float height = Mathf.Min(Size.y, Mathf.Max(0f, regions.Screen.height - 2f * margin));
            return new Rect(right - Size.x, margin, Size.x, height);
        }
    }
}
