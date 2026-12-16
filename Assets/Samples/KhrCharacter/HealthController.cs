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
    /// Health demo. Shows a character's live capability health (Active / Degraded / Inert) and expression count via
    /// <see cref="HealthPanel"/> (driven by <see cref="KhrCharacter.GetHealth"/>). A picker switches between the
    /// default demo character and shipped fixtures chosen to make the tri-state observable: SC-Body (a full skeleton
    /// mapping → SkeletonMapping Active), SC-Partial (a minimal character → most capabilities simply absent), and
    /// SC-Degraded (a mapping missing a Unity Humanoid adapter-required role → SkeletonMapping Degraded), followed by
    /// every <see cref="CharacterPicker.Entries"/> character.
    /// </summary>
    public class HealthController : DemoControllerBase
    {
        public string GlbPath;

        // (dropdown label, synthetic fixture file — null means "the default demo character": pubchar, else the hero).
        private static readonly (string Label, string File)[] Choices =
        {
            (CharacterPicker.DefaultLabel, null),
            ("SC-Body (skeleton mapping: Active)", "SC-Body.glb"),
            ("SC-Partial (minimal: capabilities absent)", "SC-Partial.glb"),
            ("SC-Degraded (skeleton mapping: Degraded)", "SC-Degraded.glb"),
        };

        // Parallel to the dropdown: Choices (fixture files resolved to paths), then CharacterPicker.Entries().
        private readonly List<(string Label, string Path)> _choices = new List<(string Label, string Path)>();

        private DemoUiBuilder _ui;
        private Text _healthText;
        private Transform _root;
        private HealthPanel _panel;
        private bool _loading;

        private async void Start()
        {
            _ui = CreatePanel("Health");
            _ui.AddLabel("Capability health for the loaded character (Active / Degraded / Inert).");
            _ui.AddLabel("Pick a character to see the tri-state vary: SC-Partial omits capabilities; " +
                         "SC-Degraded's mapping is missing a Unity Humanoid adapter-required role.");

            // "Demo default", then the pinned characters, then this demo's capability fixtures, then the rest.
            _choices.Clear();
            var entries = CharacterPicker.Entries();
            _choices.Add((Choices[0].Label, null));
            foreach (var entry in entries)
                if (CharacterPicker.IsPinned(entry.Path)) _choices.Add(entry);
            for (int i = 1; i < Choices.Length; i++)
                _choices.Add((Choices[i].Label, Choices[i].File == null ? null : CharacterLoader.SyntheticPath(Choices[i].File)));
            foreach (var entry in entries)
                if (!_choices.Exists(c => string.Equals(c.Path, entry.Path, System.StringComparison.Ordinal)))
                    _choices.Add(entry);

            string picked = CharacterPicker.ResolvePath(null, out string pickNotice);
            int initial = 0;
            var options = new List<string>();
            for (int i = 0; i < _choices.Count; i++)
            {
                options.Add(_choices[i].Label);
                if (initial == 0 && picked != null && string.Equals(_choices[i].Path, picked, System.StringComparison.Ordinal))
                    initial = i;
            }
            _ui.AddDropdown("Character", options, i => { _ = LoadChoice(i); }, initial);
            if (pickNotice != null) _ui.AddLabel(pickNotice);
            _healthText = _ui.AddLabel("Loading ...");

            Caveats.Render(_ui, Caveats.WithHeroStatus(Caveat.Draft, Caveat.SkeletonGracefulDegrade, Caveat.HeroNonCommercial));

            await LoadChoice(initial);
        }

        private async Task LoadChoice(int index)
        {
            if (_loading || index < 0 || index >= _choices.Count) return;
            _loading = true;
            CharacterPicker.Selected = _choices[index].Path;
            try
            {
                // Tear down the previously-inspected character + its panel before loading the next.
                if (_panel != null) { Destroy(_panel); _panel = null; }
                if (_root != null) { Destroy(_root.gameObject); _root = null; }

                var rootGo = new GameObject("CharacterRoot");
                rootGo.transform.SetParent(transform, false);
                _root = rootGo.transform;

                string sceneName = SceneManager.GetActiveScene().name;
                string fallbackFile = DemoCatalog.FallbackFor(sceneName, "SC-Face.glb");

                GameObject scene;
                try
                {
                    if (index == 0)
                    {
                        // Health reports expression capabilities, so a hero pending re-export is not the default.
                        scene = string.IsNullOrEmpty(GlbPath)
                            ? await CharacterLoader.LoadDemoCharacterAsync(
                                _root, fallbackFile, expressionFeatures: true)
                            : await CharacterLoader.LoadAsync(GlbPath, _root);
                    }
                    else
                    {
                        string path = _choices[index].Path;
                        string problem = CharacterLoader.DescribeUnloadable(path);
                        if (problem != null) { _healthText.text = problem; return; }
                        scene = await CharacterLoader.LoadAsync(path, _root);
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogException(e);
                    if (this != null && _healthText != null) _healthText.text = "Load failed: " + e.Message;
                    return;
                }
                if (this == null) return; // scene changed / object destroyed mid-import
                if (scene == null) { _healthText.text = "Load failed."; return; }

                FrameScene(scene, new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(2f, 2f, 2f)));

                var hub = scene.GetComponent<KhrCharacter>();
                if (hub != null) { _panel = gameObject.AddComponent<HealthPanel>(); _panel.Bind(hub, _healthText); }
                else _healthText.text = "No KHR Character data on this asset.";
            }
            finally { _loading = false; }
        }
    }
}
