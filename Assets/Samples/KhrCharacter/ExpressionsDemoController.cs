using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityGLTF.KhrCharacter;
using Samples.Shared;

namespace Samples.Characters
{
    /// <summary>
    /// Expressions demo (M1 + M2). Loads SC-FacePlus via the shared loader and, once the character is ready, wires
    /// the <see cref="ExpressionControlPanel"/> so its auto-generated sliders drive <see cref="ExpressionController.SetWeight(int, float)"/>.
    /// Because SC-FacePlus carries morph, a jaw JOINT, and a texture-transform expression, the
    /// auto-built rows surface all three domains (M2) alongside the morph sliders (M1).
    ///
    /// Note: the C# namespace is intentionally <c>Samples.Characters</c> (not <c>Samples.KhrCharacter</c>) so the
    /// bare type name <c>KhrCharacter</c> still resolves to the plugin type rather than a same-named namespace.
    /// </summary>
    public class ExpressionsDemoController : DemoControllerBase
    {
        [Tooltip("Absolute path to the character GLB to load. Defaults to the committed synthetic SC-FacePlus.")]
        public string GlbPath;

        private Transform _contentRoot;
        private string _pickNotice;

        private async void Start()
        {
            GlbPath = CharacterPicker.ResolvePath(GlbPath, out _pickNotice);
            bool usingHero = string.IsNullOrEmpty(GlbPath) && CharacterLoader.WouldLoadHeroFor(expressionFeatures: true);
            string sceneName = SceneManager.GetActiveScene().name;
            string fallbackFile = DemoCatalog.FallbackFor(sceneName, "SC-FacePlus.glb");
            string fallbackDisplay = DemoCatalog.FallbackDisplayFor(sceneName, "SC-FacePlus");

            var content = new GameObject("LoadedContent");
            content.transform.SetParent(transform, false);
            _contentRoot = content.transform;

            var back = gameObject.AddComponent<BackToHubButton>();

            GameObject scene;
            try
            {
                scene = string.IsNullOrEmpty(GlbPath)
                    ? await CharacterLoader.LoadDemoCharacterAsync(
                        _contentRoot,
                        fallbackFile,
                        CharacterExpressionHostPolicy.LegacyControllerWithAutoPlaySuppression,
                        expressionFeatures: true)
                    : await CharacterLoader.LoadAsync(
                        GlbPath,
                        _contentRoot,
                        CharacterExpressionHostPolicy.LegacyControllerWithAutoPlaySuppression);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                if (this != null) ShowFailure("Load failed: " + e.Message, back);
                return;
            }
            if (this == null) return; // scene changed / object destroyed mid-import
            if (scene == null) { ShowFailure("Load failed.", back); return; }

            FrameLoaded(scene);

            var hub = scene.GetComponent<KhrCharacter>();
            if (hub == null) { ShowFailure("Loaded, but no KHR Character data.", back); return; }

            // ExpressionControlPanel.Bind builds rows on WhenReady; the character is already ready post-load, so
            // Ui exists synchronously afterwards and we can append the N2 controls + a Back-to-Hub button.
            var panel = gameObject.AddComponent<ExpressionControlPanel>();
            panel.Bind(hub);
            if (panel.Ui != null)
            {
                CharacterPicker.AddReloadingPicker(panel.Ui, GlbPath, _pickNotice);
                panel.Ui.AddLabel(CharacterPicker.Blurb(GlbPath, usingHero, fallbackDisplay));
                CharacterClipPicker.Add(panel.Ui, scene, CharacterLoader.LastLoadedSourcePath);
            }
            Caveats.Render(panel.Ui, Caveats.WithHeroStatusFor(GlbPath, Caveat.Draft, Caveat.HostDefinedWriterMix));

            // Guarantee a way back even when the character has no expression controller (A18):
            if (panel.Ui != null) panel.Ui.AddButton("Back to Hub", back.GoToHub);

            var controller = hub.Expressions;
            if (panel.Ui != null && controller != null)
                BuildNSeriesControls(panel.Ui, controller);
        }

        // N2 (suppression + vocabulary) controls, appended below the auto-built expression rows.
        private static void BuildNSeriesControls(DemoUiBuilder ui, ExpressionController controller)
        {
            // N2: 'happy' blend-suppresses 'aa' (raise both 'happy' and 'aa' above to watch aa attenuate); plus an
            // input-vocabulary slider per command (SetWeightByVocabulary distributes to native expressions).
            ui.AddLabel("N2: 'happy' blend-suppresses 'aa'. Endpoint input commands distribute to native expressions:");
            foreach (var setName in controller.InputVocabularySets)
            {
                string vocab = setName;
                foreach (var target in controller.VocabularyExpressions(vocab))
                {
                    string targetName = target;
                    ui.AddSlider($"Input {vocab}/{targetName}", v =>
                    {
                        if (controller.SelectVocabularyInputSet(vocab))
                            controller.SetWeightByVocabulary(vocab, targetName, v);
                    }, 0f, 1f, 0f);
                }
            }
        }

        // The panel is otherwise only built by ExpressionControlPanel on success; on any failure path build a
        // minimal panel so the user is never stranded without a Back-to-Hub button (A18).
        private void ShowFailure(string message, BackToHubButton back)
        {
            var ui = DemoUiBuilder.Create("Expressions", default, this);
            ui.AddLabel(message);
            CharacterPicker.AddReloadingPicker(ui, GlbPath, _pickNotice);
            ui.AddButton("Back to Hub", back.GoToHub);
        }

        private void FrameLoaded(GameObject scene)
        {
            var rig = Object.FindFirstObjectByType<OrbitCameraRig>();
            if (rig == null || scene == null) return;
            if (!SceneBoundsUtil.TryAggregate(scene, out var bounds)) return;

            // Expressions is a head shot: zoom onto the character's head (still facing the camera).
            if (OrbitCameraRig.TryGetHeadFocus(scene, bounds, out var headCenter, out var headRadius))
                rig.FrameAndFaceHead(bounds, scene.transform, headCenter, headRadius);
            else
                rig.FrameAndFace(bounds, scene.transform);
        }
    }
}
