using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityGLTF.KhrCharacter;
using Samples.Shared;

namespace Samples.GlbViewer
{
    /// <summary>
    /// M1 — runtime "load + inspect a GLB". Loads a GLB by absolute path (default: the local hero if
    /// present and its expression data imports, else the first non-hero entry in the preset dropdown), frames it
    /// with the orbit camera, and lists discovered capabilities from <see cref="KhrCharacter.GetHealth"/>. A plain
    /// glTF with no character hub shows "no KHR Character data". Everything is null-checked.
    ///
    /// The preset dropdown enumerates the <see cref="CharacterLoader.AssetSourceCatalog"/>: every
    /// registered directory contributes its ``.glb`` / ``.gltf`` files, prefixed by the source's
    /// label (see <see cref="CharacterPicker.Entries"/>). The default sources auto-register (Synthetic,
    /// FromBlender, Characters); users can add ad-hoc directories at runtime via the "Add source folder"
    /// panel — persisted per-user in PlayerPrefs so the folder survives session restart. No hardcoded
    /// preset list here. The shared <see cref="CharacterPicker.Selected"/> choice, when loadable, is the
    /// initial preset, and picking a preset updates it.
    /// </summary>
    public class GlbViewerController : DemoControllerBase
    {
        [Tooltip("Absolute path to the GLB/glTF to load. Defaults to the local hero if its expressions import, else the first catalog preset.")]
        public string GlbPath;

        private DemoUiBuilder _ui;
        private InputField _pathField;
        private Dropdown _presetDropdown;
        private InputField _newSourceLabelField;
        private InputField _newSourceDirField;
        private Text _sourceStatus;
        private Text _status;
        private Text _capabilities;
        private Transform _contentRoot;
        private GameObject _current;
        private bool _loading;

        // Parallel arrays: dropdown index → path. Rebuilt when the catalog changes.
        private readonly List<string> _presetPaths = new List<string>();

        private async void Start()
        {
            var content = new GameObject("LoadedContent");
            content.transform.SetParent(transform, false);
            _contentRoot = content.transform;

            _ui = CreatePanel("GLB Viewer");
            _ui.AddLabel("Load a glTF/GLB and inspect its KHR Character capabilities.");

            // Preset dropdown — populated from the AssetSourceCatalog. The initial options list
            // determines the default selection: prefer the hero if present, else the first entry.
            _presetDropdown = _ui.AddDropdown("Preset", BuildPresetOptions(), OnPresetChanged, 0);
            string picked = CharacterPicker.ResolvePath(null, out string pickNotice);
            if (pickNotice != null)
            {
                _ui.AddLabel(pickNotice);
                CharacterPicker.Selected = null;
            }

            _pathField = _ui.AddInputField("Path", string.Empty, value => GlbPath = value);
            _ui.AddButton("Load", () => { _ = LoadAndShow(GlbPath); });
            _status = _ui.AddLabel(string.Empty);
            _capabilities = _ui.AddLabel(string.Empty);
            Caveats.Render(_ui, Caveats.WithHeroStatus(Caveat.Draft));

            // Windows-only: drag a .glb/.gltf from Explorer onto the window to load it (inert on other platforms).
            gameObject.AddComponent<WindowsFileDrop>().FilesDropped += OnFilesDropped;
            _ui.AddLabel("Tip: on Windows, drag a .glb/.gltf onto the window to load it.");

            // ── Add-source panel: any generalized folder can be added at runtime ─────
            _ui.AddLabel("── Asset sources ──");
            _ui.AddButton("Refresh preset list", RefreshPresetDropdown);
            _newSourceLabelField = _ui.AddInputField("New label", string.Empty, _ => { });
            _newSourceDirField = _ui.AddInputField("New directory", string.Empty, _ => { });
            _ui.AddButton("Add source folder", OnAddSource);
            _sourceStatus = _ui.AddLabel(string.Empty);

            // Initial load: the picked character, else GlbPath if the user pre-set one, else the default preset,
            // selected in the dropdown.
            if (picked != null)
            {
                GlbPath = picked;
                int preset = _presetPaths.IndexOf(picked);
                if (preset >= 0 && _presetDropdown != null) _presetDropdown.SetValueWithoutNotify(preset);
            }
            else if (string.IsNullOrEmpty(GlbPath))
            {
                int preset = DefaultPresetIndex();
                GlbPath = preset >= 0 ? _presetPaths[preset] : string.Empty;
                if (preset >= 0 && _presetDropdown != null) _presetDropdown.SetValueWithoutNotify(preset);
            }
            if (_pathField != null) _pathField.text = GlbPath;

            if (!string.IsNullOrEmpty(GlbPath) && File.Exists(GlbPath))
                await LoadAndShow(GlbPath);
            else if (_status != null)
                _status.text = "No preset asset found. Add a source folder to point at your .glb files.";
        }

        // The hero when it would load for expression features, else the first preset outside the hero family (whose
        // expression data is rejected while it is pending re-export), else the first preset.
        private int DefaultPresetIndex()
        {
            if (_presetPaths.Count == 0) return -1;
            if (CharacterLoader.WouldLoadHeroFor(expressionFeatures: true))
            {
                int hero = _presetPaths.IndexOf(CharacterLoader.HeroAbsolutePath);
                if (hero >= 0) return hero;
            }
            for (int i = 0; i < _presetPaths.Count; i++)
                if (!IsHeroFile(_presetPaths[i])) return i;
            return 0;
        }

        private static bool IsHeroFile(string path)
        {
            foreach (var (_, heroPath) in CharacterLoader.EnumerateHeroFiles())
                if (string.Equals(heroPath, path, System.StringComparison.Ordinal)) return true;
            return false;
        }

        // Build the dropdown option list from the catalog. Populates ``_presetPaths`` in parallel so
        // OnPresetChanged can look up the path by dropdown index.
        private List<string> BuildPresetOptions()
        {
            var options = new List<string>();
            _presetPaths.Clear();

            // The hero family as single-file entries, then one entry per file of every catalog source.
            foreach (var (label, path) in CharacterPicker.Entries())
            {
                options.Add(label);
                _presetPaths.Add(path);
            }

            if (options.Count == 0)
                options.Add("(no assets discovered — add a source folder)");

            return options;
        }

        private void OnPresetChanged(int index)
        {
            if (index < 0 || index >= _presetPaths.Count) return;
            if (_loading) { if (_status != null) _status.text = "Still loading - wait for the current load to finish."; return; }
            var path = _presetPaths[index];
            CharacterPicker.Selected = path;
            GlbPath = path;
            if (_pathField != null) _pathField.text = path;
            _ = LoadAndShow(path);
        }

        // Load the first dropped glTF (raised by WindowsFileDrop on an OS file drop; Windows only).
        private void OnFilesDropped(string[] paths)
        {
            if (paths == null) return;
            if (_loading) { if (_status != null) _status.text = "Still loading - drop again once it finishes."; return; }
            foreach (var p in paths)
            {
                var ext = Path.GetExtension(p);
                if (ext != null && (ext.Equals(".glb", System.StringComparison.OrdinalIgnoreCase) ||
                                    ext.Equals(".gltf", System.StringComparison.OrdinalIgnoreCase)))
                {
                    GlbPath = p;
                    if (_pathField != null) _pathField.text = p;
                    _ = LoadAndShow(p);
                    return;
                }
            }
            if (_status != null) _status.text = "Dropped file isn't a .glb/.gltf.";
        }

        private void OnAddSource()
        {
            if (_newSourceLabelField == null || _newSourceDirField == null) return;
            string label = _newSourceLabelField.text?.Trim();
            string dir = _newSourceDirField.text?.Trim();

            if (string.IsNullOrEmpty(label) || string.IsNullOrEmpty(dir))
            {
                if (_sourceStatus != null) _sourceStatus.text = "Add: label and directory both required.";
                return;
            }
            if (!Directory.Exists(dir))
            {
                if (_sourceStatus != null) _sourceStatus.text = $"Add: '{dir}' does not exist.";
                return;
            }

            bool added = CharacterLoader.AssetSourceCatalog.TryRegister(label, dir, autoDetected: false);
            if (!added)
            {
                if (_sourceStatus != null) _sourceStatus.text = $"Add: '{dir}' already registered.";
                return;
            }

            // Refresh the dropdown so the new source's contents appear.
            RefreshPresetDropdown();
            if (_sourceStatus != null)
                _sourceStatus.text = $"Added '{label}' → {dir} (persisted to PlayerPrefs).";
            _newSourceLabelField.text = string.Empty;
            _newSourceDirField.text = string.Empty;
        }

        private void RefreshPresetDropdown()
        {
            if (_presetDropdown == null) return;
            _presetDropdown.ClearOptions();
            _presetDropdown.AddOptions(BuildPresetOptions());
        }

        private async Task LoadAndShow(string path)
        {
            if (_loading) return;
            _loading = true;
            try
            {
                // Fresh-clone guard: never feed a missing file or an un-smudged Git-LFS pointer to the importer —
                // show an actionable hint instead of a raw parse exception, and keep the current view intact.
                string problem = CharacterLoader.DescribeUnloadable(path);
                if (problem != null)
                {
                    if (_status != null) _status.text = problem;
                    return;
                }

                if (_current != null) Destroy(_current);
                if (_capabilities != null) _capabilities.text = string.Empty;
                if (_status != null) _status.text = $"Loading {System.IO.Path.GetFileName(path)} ...";

                GameObject scene;
                try
                {
                    scene = await CharacterLoader.LoadAsync(path, _contentRoot);
                }
                catch (System.Exception e)
                {
                    if (_status != null) _status.text = "Load failed: " + e.Message;
                    Debug.LogException(e);
                    return;
                }

                if (this == null) return; // scene changed / object destroyed mid-import

                if (scene == null)
                {
                    if (_status != null) _status.text = "Load failed (no scene produced).";
                    return;
                }

                _current = scene;
                FrameScene(scene);

                var hub = scene.GetComponent<KhrCharacter>();
                if (hub == null)
                {
                    if (_status != null) _status.text = "Loaded. No KHR Character data.";
                    return;
                }

                if (_status != null)
                    _status.text = CharacterLoader.HeroNeedsReexport && IsHeroFile(path)
                        ? $"Loaded a KHR Character. Its expression data is pending re-export and did not import [{Caveats.Id(Caveat.HeroPendingReexport)}]."
                        : "Loaded a KHR Character.";
                hub.WhenReady(PopulateCapabilities);
            }
            finally
            {
                _loading = false;
            }
        }

        private void PopulateCapabilities(KhrCharacter hub)
        {
            if (hub == null || _capabilities == null) return;
            var report = hub.GetHealth();
            if (report == null) { _capabilities.text = string.Empty; return; }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Expressions: {report.ExpressionCount}");
            foreach (var capability in report.Capabilities)
                sb.AppendLine($"  {capability.Capability}: {capability.Status}");
            _capabilities.text = sb.ToString();
        }
    }
}
