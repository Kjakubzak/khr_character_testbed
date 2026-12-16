using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityGLTF.KhrCharacter;
using Samples.Shared;

namespace Samples.Characters
{
    /// <summary>
    /// RigAndPose demo (M4). Loads SC-Body and lets the user switch the rig between Generic and Humanoid
    /// (<see cref="SkeletonMap.SwitchRigMode"/>) and apply the reference pose, which sets every node to its resolved
    /// value (the sampled value where the tagged animation targets it, else the authored local transform). The
    /// humanoid build is best-effort: if Unity rejects the bone layout, <c>SwitchRigMode(Humanoid)</c> returns false
    /// and the character gracefully stays Generic (see the shared <see cref="Caveats"/> registry) — never throws. Any
    /// Animation component state shown here is ordinary Unity host behavior, not a KHR_character runtime requirement.
    /// </summary>
    public class RigAndPoseController : DemoControllerBase
    {
        public string BodyGlbPath;

        private DemoUiBuilder _ui;
        private Text _status;
        private SkeletonMap _skeleton;
        private Animation _animation;

        private async void Start()
        {
            BodyGlbPath = CharacterPicker.ResolvePath(BodyGlbPath, out string pickNotice);
            bool usingHero = string.IsNullOrEmpty(BodyGlbPath) && CharacterLoader.WouldLoadHero;
            string sceneName = SceneManager.GetActiveScene().name;
            string fallbackFile = DemoCatalog.FallbackFor(sceneName, "SC-Body.glb");
            string fallbackDisplay = DemoCatalog.FallbackDisplayFor(sceneName, "SC-Body");

            _ui = CreatePanel("Rig & Pose");
            _ui.AddLabel("Switch Generic/Humanoid and apply the reference pose. Humanoid is best-effort.");
            CharacterPicker.AddReloadingPicker(_ui, BodyGlbPath, pickNotice);
            _ui.AddLabel(CharacterPicker.Blurb(BodyGlbPath, usingHero, fallbackDisplay));
            _status = _ui.AddLabel("Loading ...");
            Caveats.Render(_ui, Caveats.WithHeroStatusFor(BodyGlbPath, Caveat.Draft, Caveat.SkeletonGracefulDegrade));

            var bodyRoot = new GameObject("BodyRoot");
            bodyRoot.transform.SetParent(transform, false);

            GameObject scene;
            try
            {
                scene = string.IsNullOrEmpty(BodyGlbPath)
                    ? await CharacterLoader.LoadDemoCharacterAsync(bodyRoot.transform, fallbackFile)
                    : await CharacterLoader.LoadAsync(BodyGlbPath, bodyRoot.transform);
            }
            catch (System.Exception e) { Debug.LogException(e); _status.text = "Load failed: " + e.Message; return; }
            if (this == null) return; // scene changed / object destroyed mid-import
            if (scene == null) { _status.text = "Load failed."; return; }

            var hub = scene.GetComponent<KhrCharacter>();
            _skeleton = hub != null ? hub.Skeleton : null;
            FrameBody(scene);

            if (_skeleton == null)
            {
                _status.text = "This asset has no skeleton mapping.";
            }
            else
            {
                _ui.AddButton("Rig: Humanoid", () => SwitchRig(RigImportMode.Humanoid));
                _ui.AddButton("Rig: Generic", () => SwitchRig(RigImportMode.Generic));
                _ui.AddButton("Apply Reference Pose", () => { if (_skeleton != null) _skeleton.ApplyReferencePose(); });
                foreach (var pose in _skeleton.ReferencePoses)
                    if (pose != null)
                        _ui.AddLabel($"Reference pose: animation {pose.AnimationIndex}, poseType '{pose.PoseType}'" +
                                     (pose.IsValid ? string.Empty : " (invalid)"));
                if (_skeleton.ReferencePoses.Count == 0) _ui.AddLabel("Reference pose: none tagged.");
                Refresh();
            }

            _animation = scene.GetComponent<Animation>();
            _ui.AddLabel(_animation == null
                ? "Unity animation host on load: none."
                : $"Unity animation host is playing on load: {_animation.isPlaying} (host behavior).");
            CharacterClipPicker.Add(_ui, scene, CharacterLoader.LastLoadedSourcePath);
            // Core clip playback moves only the channels the clip targets, so every other node keeps its live value; it
            // previews the clip rather than applying the reference pose.
            if (_animation != null)
                _ui.AddButton("Preview ReferencePose clip (core playback)", PlayReferencePose);

            if (hub != null)
            {
                var healthText = _ui.AddLabel(string.Empty);
                gameObject.AddComponent<HealthPanel>().Bind(hub, healthText);
            }
        }

        private void SwitchRig(RigImportMode mode)
        {
            if (_skeleton == null) return;
            bool ok = _skeleton.SwitchRigMode(mode);
            if (mode == RigImportMode.Humanoid && !ok)
                _status.text = "Humanoid rejected (bones invalid) - stays Generic.";
            else
                Refresh();
        }

        private void Refresh()
        {
            if (_skeleton == null || _status == null) return;
            _status.text = $"HumanoidAvailable: {_skeleton.HumanoidAvailable}";
        }

        private void PlayReferencePose()
        {
            if (_animation == null) return;
            string state = FindReferencePoseState(_animation);
            if (!string.IsNullOrEmpty(state)) _animation.Play(state);
        }

        // The reference-pose clip is exported as "ReferencePose_<PoseType>"; find its Animation state by name.
        private static string FindReferencePoseState(Animation animation)
        {
            foreach (AnimationState state in animation)
                if (state != null && state.clip != null &&
                    state.clip.name.IndexOf("ReferencePose", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return state.name;
            return null;
        }

        private void FrameBody(GameObject body)
        {
            var rig = Object.FindFirstObjectByType<OrbitCameraRig>();
            if (rig == null || body == null) return;

            if (!SceneBoundsUtil.TryAggregate(body, out var bounds))
            {
                // SC-Body is bones-only (no mesh); frame a default human-sized volume around the skeleton.
                rig.FrameAndFace(new Bounds(new Vector3(0f, 1f, 0f), new Vector3(1.5f, 2f, 1f)), body.transform);
                return;
            }
            rig.FrameAndFace(bounds, body.transform);
        }
    }
}
