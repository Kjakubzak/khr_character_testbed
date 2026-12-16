using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityGLTF.KhrCharacter;
using Samples.Shared;

namespace Samples.Characters
{
    /// <summary>
    /// GazeAndCamera demo (M3). Loads SC-Face and explicitly installs the optional <see cref="GazeSolver"/> host
    /// adapter so a movable world target can drive look expressions. SC-Body supplies passive camera hints: a button per
    /// recognized role places a preview camera at the hint's authored pose via <see cref="CameraHintSet.Apply"/>, and an
    /// optional host policy then aims it at the hint's subject point.
    /// </summary>
    public class GazeAndCameraController : DemoControllerBase
    {
        public string FaceGlbPath;
        public string BodyGlbPath;

        private Vector3 _targetAnchor = new Vector3(0f, 1.4f, GazeTargetUtil.DefaultDistance);

        private DemoUiBuilder _ui;
        private OrbitCameraRig _rig;
        private GazeSolver _gaze;
        private CameraHintSet _hints;
        private ViewModeController _viewMode;
        private EyeAimConstraint _eyeAim;
        private Transform _gazeTarget;
        private RuntimeMoveWidget _targetWidget;
        private float _targetX;
        private float _targetY;
        private bool _aimAtSubject;

        private async void Start()
        {
            if (string.IsNullOrEmpty(BodyGlbPath)) BodyGlbPath = CharacterLoader.SyntheticPath("SC-Body.glb");
            FaceGlbPath = CharacterPicker.ResolvePath(FaceGlbPath, out string pickNotice);
            bool usingHero = string.IsNullOrEmpty(FaceGlbPath) && CharacterLoader.WouldLoadHeroFor(expressionFeatures: true);
            string sceneName = SceneManager.GetActiveScene().name;
            string faceFallbackFile = DemoCatalog.FallbackFor(sceneName, "SC-Face.glb");
            string faceFallbackDisplay = DemoCatalog.FallbackDisplayFor(sceneName, "SC-Face");

            _rig = Object.FindFirstObjectByType<OrbitCameraRig>();
            var targetGo = new GameObject("GazeTarget");
            targetGo.transform.SetParent(transform, false);
            targetGo.transform.position = _targetAnchor;
            _gazeTarget = targetGo.transform;
            _ui = CreatePanel("Gaze & Camera");
            _ui.AddLabel("Gaze: move the target and the face follows. Camera: pick a camera hint.");
            CharacterPicker.AddReloadingPicker(_ui, FaceGlbPath, pickNotice);
            _ui.AddLabel(CharacterPicker.Blurb(FaceGlbPath, usingHero, faceFallbackDisplay));
            BuildGazeControls();
            // The demo character drives gaze (pubchar, else the hero, else the catalog's face fallback) —
            // routed through LoadDemoCharacterAsync so it makes the SAME default decision as everything
            // else (gating on the glTF magic, not File.Exists) and can't feed an un-smudged LFS pointer to the
            // importer. SC-Body still provides the camera hints below, so the fallback demoes both gaze and hints.
            var faceRoot = new GameObject("FaceRoot");
            faceRoot.transform.SetParent(transform, false);
            var faceLoad = string.IsNullOrEmpty(FaceGlbPath)
                ? CharacterLoader.LoadDemoCharacterAsync(
                    faceRoot.transform,
                    faceFallbackFile,
                    CharacterExpressionHostPolicy.LegacyControllerWithAutoPlaySuppression,
                    expressionFeatures: true)
                : CharacterLoader.LoadAsync(
                    FaceGlbPath,
                    faceRoot.transform,
                    CharacterExpressionHostPolicy.LegacyControllerWithAutoPlaySuppression);
            await WireLoaded(faceLoad, WireGaze);
            if (this == null) return; // scene changed / object destroyed mid-import

            // SC-Body carries the camera hints (placed to the side so both are visible).
            var bodyRoot = new GameObject("BodyRoot");
            bodyRoot.transform.SetParent(transform, false);
            bodyRoot.transform.localPosition = new Vector3(1.5f, 0f, 0f);
            await WireLoaded(CharacterLoader.LoadAsync(BodyGlbPath, bodyRoot.transform), WireCameraHints);
            if (this == null) return; // scene changed / object destroyed mid-import

            Caveats.Render(_ui, Caveats.WithHeroStatusFor(FaceGlbPath, Caveat.Draft, Caveat.CameraProjectionOffWire, Caveat.EyeAimNonSpec));
            // Back-to-Hub is guaranteed by DemoControllerBase (armed in CreatePanel).
        }

        // Await a load Task and, on success, wire the ready character. Takes the Task (not a path) so the caller can
        // route through LoadDemoCharacterAsync (the shared hero-vs-synthetic decision) or LoadAsync (explicit path).
        private static async Task WireLoaded(Task<GameObject> load, System.Action<KhrCharacter> onReady)
        {
            GameObject scene;
            try { scene = await load; }
            catch (System.Exception e) { Debug.LogException(e); return; }
            if (scene == null) return;
            var hub = scene.GetComponent<KhrCharacter>();
            if (hub != null) hub.WhenReady(onReady);
        }

        private void BuildGazeControls()
        {
            // Lambdas null-check the gaze solver, which is wired once SC-Face finishes loading.
            _ui.AddSlider("Gaze Weight", v => { if (_gaze != null) _gaze.Weight = v; }, 0f, 1f, 1f);
            _ui.AddSlider("Target X", v => { _targetX = Mathf.Lerp(-2f, 2f, v); UpdateTarget(); }, 0f, 1f, 0.5f);
            _ui.AddSlider("Target Y", v => { _targetY = Mathf.Lerp(-2f, 2f, v); UpdateTarget(); }, 0f, 1f, 0.5f);
            _ui.AddButton("Add movable target", AddMovableTarget);

            // N4: first/third-person view mode (first-person hides the head renderer).
            _ui.AddToggle("First-person (hide head) [N4]", on =>
            {
                if (_viewMode != null)
                    _viewMode.Mode = on ? ViewModeController.ViewMode.FirstPerson : ViewModeController.ViewMode.ThirdPerson;
            }, false);

            // N8: geometric eye-aim (NON-SPEC convenience, not KHR_character) on the named eye bones.
            _ui.AddToggle("Eye-aim at target (non-spec) [N8]", on =>
            {
                if (_eyeAim != null)
                    _eyeAim.Mode = on ? EyeAimConstraint.LookAtMode.CustomTarget : EyeAimConstraint.LookAtMode.None;
            }, false);
            _ui.AddLabel("N8: eye bones are markers (no eye geometry); they rotate toward the gaze target.");
        }

        private void UpdateTarget()
        {
            if (_gazeTarget != null) _gazeTarget.position = _targetAnchor + new Vector3(_targetX, _targetY, 0f);
        }

        // Place the gaze target in front of the head (toward the camera at Yaw 0) and make it draggable via an
        // in-scene handle; the eyes track it as the user drags. Reuses the existing _gazeTarget the gaze points at.
        private void AddMovableTarget()
        {
            if (_gazeTarget == null) return;

            _gazeTarget.position = _targetAnchor;

            if (_targetWidget == null)
                _targetWidget = _gazeTarget.gameObject.AddComponent<RuntimeMoveWidget>();

            if (_gaze != null)
            {
                _gaze.Mode = GazeSolver.LookAtMode.CustomTarget;
                _gaze.Target = _gazeTarget;
                if (_gaze.Weight <= 0f) _gaze.Weight = 1f;
            }
        }

        private const string GazeVocabulary = "vrm1_expressions";

        // The GazeSolver's default look names are this adapter's own. When the character has no native expressions
        // with those names (pubchar's eye looks are rig controls), this host takes them from the file's own
        // vrm1_expressions mapping, provided each look command drives exactly one native expression at full weight.
        private void WireLookNamesFromMapping(KhrCharacter hub)
        {
            var responses = hub.Expressions.Responses;
            if (responses == null) return;
            var native = new HashSet<string>();
            foreach (var entry in responses.Entries)
                if (entry?.Name != null) native.Add(entry.Name);
            if (native.Contains(_gaze.LookLeft) && native.Contains(_gaze.LookRight) &&
                native.Contains(_gaze.LookUp) && native.Contains(_gaze.LookDown))
                return;

            string left = SoleNativeTarget(responses, "lookLeft");
            string right = SoleNativeTarget(responses, "lookRight");
            string up = SoleNativeTarget(responses, "lookUp");
            string down = SoleNativeTarget(responses, "lookDown");
            if (left == null || right == null || up == null || down == null) return;
            _gaze.LookLeft = left;
            _gaze.LookRight = right;
            _gaze.LookUp = up;
            _gaze.LookDown = down;

            // Bone axes in glTF are arbitrary, so measure gaze from a level frame at the head that faces the way the
            // character does (its root's +Z after import) rather than from the head bone itself.
            if (_gaze.ReferenceFrame == null && hub.Skeleton != null &&
                hub.Skeleton.TryGetBone("head", out var head) && head != null)
            {
                var frame = new GameObject("GazeReferenceFrame").transform;
                frame.SetParent(hub.transform, false);
                frame.position = head.position;
                frame.localRotation = Quaternion.identity;
                _gaze.ReferenceFrame = frame;
            }
            _ui.AddLabel($"Gaze names from the file's {GazeVocabulary} mapping: {left}, {right}, {up}, {down}.");
        }

        private static string SoleNativeTarget(ExpressionResponseSet responses, string command)
        {
            double[] drivers;
            try
            {
                drivers = responses.EvaluateInputMapping(
                    GazeVocabulary, new Dictionary<string, double> { [command] = 1.0 });
            }
            catch (System.ArgumentException)
            {
                return null; // no such mapping set, or one the pipeline rejects
            }
            int found = -1;
            for (int i = 0; i < drivers.Length; i++)
            {
                if (drivers[i] <= 0.0) continue;
                if (found >= 0) return null;
                found = i;
            }
            return found >= 0 && found < responses.Entries.Count && drivers[found] >= 0.999
                ? responses.Entries[found]?.Name
                : null;
        }

        private void WireGaze(KhrCharacter hub)
        {
            if (this == null || hub == null) return;

            // Frame + face the gaze character to the camera (once, start-only — mouse-orbit still works after).
            if (_rig != null)
            {
                Bounds bounds = SceneBoundsUtil.TryAggregate(hub.gameObject, out var aggregated)
                    ? aggregated
                    : new Bounds(new Vector3(0f, 1f, 0f), new Vector3(1.5f, 2f, 1f));

                // Gaze is a head shot: zoom onto the gaze character's head (still facing the camera).
                if (OrbitCameraRig.TryGetHeadFocus(hub.gameObject, bounds, out var headCenter, out var headRadius))
                    _rig.FrameAndFaceHead(bounds, hub.transform, headCenter, headRadius);
                else
                    _rig.FrameAndFace(bounds, hub.transform);
            }

            // Anchor the gaze target ~2m in front of the head joint now the character is framed (forward settled).
            _targetAnchor = GazeTargetUtil.InFrontOfHead(hub);
            UpdateTarget();

            if (hub.Expressions == null)
            {
                _ui.AddLabel("Face asset has no expression host adapter.");
                return;
            }

            // KHR_node_lookat_target is passive and never creates behavior. This sample deliberately chooses the
            // Unity expression-based gaze adapter and owns its target, vocabulary, and response policy.
            _gaze = hub.GetComponent<GazeSolver>();
            if (_gaze == null) _gaze = hub.gameObject.AddComponent<GazeSolver>();
            _gaze.Bind(hub.Expressions, hub.Skeleton);
            _gaze.Mode = GazeSolver.LookAtMode.CustomTarget;
            _gaze.Target = _gazeTarget;
            _gaze.Weight = 1f;
            WireLookNamesFromMapping(hub);
            // Runs before SC-Body loads, so LastLoadedSourcePath is still the face's file.
            CharacterClipPicker.Add(_ui, hub.gameObject, CharacterLoader.LastLoadedSourcePath);

            // N4: register the head renderer so first-person hides it. Reuse the importer-attached
            // ViewModeController ([DisallowMultipleComponent]); only add one if the import didn't.
            _viewMode = hub.View;
            if (_viewMode == null) _viewMode = hub.gameObject.GetComponent<ViewModeController>();
            if (_viewMode == null) _viewMode = hub.gameObject.AddComponent<ViewModeController>();
            var headRenderer = hub.GetComponentInChildren<SkinnedMeshRenderer>();
            if (headRenderer != null)
                _viewMode.RegisterRenderer(headRenderer, ViewModeController.RenderView.ThirdPersonOnly);

            // N8: add a (disabled) geometric eye-aim on the named eye bones, aiming at the same gaze target.
            var leftEye = hub.transform.Find("LeftEye");
            var rightEye = hub.transform.Find("RightEye");
            if (leftEye != null || rightEye != null)
            {
                _eyeAim = hub.gameObject.AddComponent<EyeAimConstraint>();
                _eyeAim.SetEyeBones(leftEye, rightEye, hub.transform);
                _eyeAim.Target = _gazeTarget;
                _eyeAim.Mode = EyeAimConstraint.LookAtMode.None;
            }
        }

        private void WireCameraHints(KhrCharacter hub)
        {
            if (this == null) return;
            _hints = hub != null ? hub.CameraHints : null;
            if (_hints == null) { _ui.AddLabel("Body asset has no camera hints."); return; }

            // Default affordances surface only recognized roles; unrecognized custom roles stay imported.
            foreach (var hint in _hints.GetPresentableHints())
            {
                var selected = hint;
                _ui.AddButton($"Camera: {_hints.GetDisplayName(selected)}", () => ApplyHint(selected));
            }
            // Host policy, not hint data: the hint pose comes from the node alone and the target only names a point.
            _ui.AddToggle("Aim at subject point (host policy)", on => _aimAtSubject = on, false);
            _ui.AddButton("Free Look", () => { if (_rig != null) _rig.enabled = true; });
        }

        private void ApplyHint(CameraHint hint)
        {
            if (_hints == null || hint == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (_rig != null) _rig.enabled = false; // stop orbiting so the hint framing holds
            _hints.Apply(hint, cam, true);
            if (_aimAtSubject && CameraHintSet.TryGetSubjectPoint(hint, out var subject))
                cam.transform.LookAt(subject);
        }
    }
}
