using System.Collections.Generic;
using UnityEngine;
using KhrCharacterDebug;
using UnityEngine.UI;
using UnityGLTF.KhrCharacter;

namespace Samples.Shared
{
    /// <summary>
    /// Self-building asset-inspection panel at the bottom of the left column (see <see cref="InterimRect"/>). Lazily
    /// finds the loaded <see cref="KhrCharacter"/> (controllers load async, so the hub appears after Start) and, on
    /// <see cref="KhrCharacter.WhenReady"/>, lists capability/health, expressions (count + domain breakdown +
    /// vocabularies), skeleton, camera hints, gaze, geometry counts (<see cref="SceneBoundsUtil.Count"/>), and the
    /// source <c>extensionsUsed</c>. Also hosts the Bounds/Skeleton/Wireframe toggles that drive the scene's
    /// <see cref="AssetVisualizer"/>, so the UI and the keyboard share one visualization-state owner. Rebinds on
    /// character swap; builds nothing on the Hub. RP-agnostic overlay uGUI.
    /// </summary>
    [DisallowMultipleComponent]
    public class AssetInspectionPanel : MonoBehaviour
    {
        private const int MaxNamesShown = 12;

        private DemoUiBuilder _ui;
        private AssetVisualizer _viz;
        private KhrCharacter _hub;
        private bool _ready;

        private Toggle _boundsToggle;
        private Toggle _skeletonToggle;
        private Toggle _wireToggle;

        public static readonly Vector2 Size = new Vector2(320f, 420f);

        /// <summary>The docked panel, or null on the Hub (it has no character to inspect).</summary>
        public RectTransform Panel => _ui != null ? _ui.Panel : null;

        /// <summary>Puts the panel at <paramref name="rect"/> (see <see cref="DemoUiBuilder.Dock"/>).</summary>
        public void Dock(Rect rect)
        {
            if (_ui != null) _ui.Dock(rect, fitContent: false);
        }

        /// <summary>Inspect's height in the left column: two fifths of it, between the smallest panel size and
        /// <see cref="Size"/>.</summary>
        public static float InterimHeight(float screenHeight) =>
            Mathf.Clamp(Mathf.Round((screenHeight - 3f * PanelLayout.Margin) * 0.4f), KhrPanelDrag.MinSize.y, Size.y);

        /// <summary>
        /// Where the panel goes until the scene panel's Asset tab replaces it: the bottom of the left column, below the
        /// scene panel; while the left column is a rail, the bottom-left corner of the free centre.
        /// </summary>
        public static Rect InterimRect(PanelRegions regions)
        {
            float height = InterimHeight(regions.Screen.height);
            if (regions.LeftRail)
                return new Rect(regions.FreeCentre.x, regions.Screen.height - PanelLayout.Margin - height, PanelLayout.LeftMinWidth, height);
            return new Rect(regions.Left.x, regions.Left.yMax - height, regions.Left.width, height);
        }

        private void Start()
        {
            if (InHub()) return;
            _ui = DemoUiBuilder.Create("Inspect", Size, this);
            _ui.VisibilityId = UiVisibility.InspectPanel;
            Dock(InterimRect(PanelLayout.Solve(Screen.width / UiScale.Value, Screen.height / UiScale.Value, false)));
            Rebuild();
        }

        private bool InHub()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (root.GetComponentInChildren<SampleHubController>(true) != null) return true;
            return false;
        }

        private void Update()
        {
            if (_ui == null) return;
            // Bind on first appearance / swap; data rows fill in on readiness.
            var hub = InspectedHub.Current;
            if (hub != _hub)
            {
                _hub = hub;
                _ready = hub != null && hub.IsReady;
                if (hub != null) hub.WhenReady(OnReady);
                if (!_ready) Rebuild(); // when already ready, WhenReady -> OnReady rebuilds synchronously
            }

            // Keep the viz toggles in sync if the keyboard flips the same flags.
            if (_viz != null)
            {
                if (_boundsToggle != null) _boundsToggle.SetIsOnWithoutNotify(_viz.ShowBounds);
                if (_skeletonToggle != null) _skeletonToggle.SetIsOnWithoutNotify(_viz.ShowSkeleton);
                if (_wireToggle != null) _wireToggle.SetIsOnWithoutNotify(_viz.Wireframe);
            }
        }

        // The inspected hub's own source, not the scene's last load; a hub whose source could not be read lists none.
        private List<string> SourceExtensionsUsed()
        {
            var source = _hub != null ? _hub.GetComponent<KhrSourceJson>() : null;
            if (source == null) return CharacterLoader.ReadSourceExtensionsUsed(CharacterLoader.LastLoadedSourcePath);
            var used = source.Facts?.ExtensionsUsed;
            return used != null ? new List<string>(used) : new List<string>();
        }

        private void OnReady(KhrCharacter hub)
        {
            if (hub != _hub) return; // a newer character superseded this one
            _ready = true;
            Rebuild();
        }

        /// <summary>Show/hide the whole inspection panel (keyboard "I").</summary>
        public void ToggleVisible() => UiVisibility.ToggleUserHidden(UiVisibility.InspectPanel);

        private void Rebuild()
        {
            if (_ui == null) return;
            _ui.ClearRows();
            _boundsToggle = _skeletonToggle = _wireToggle = null;

            AddVisualizationToggles();

            if (_hub == null)
            {
                _ui.AddLabel("No KHR Character loaded.");
                return;
            }
            if (!_ready)
            {
                _ui.AddLabel("Loading character ...");
                return;
            }

            AddCapabilitySection();
            AddExpressionSection();
            AddSkeletonSection();
            AddCameraHintSection();
            AddGazeSection();
            AddGeometrySection();
            AddExtensionsSection();
        }

        private void AddVisualizationToggles()
        {
            if (_viz == null) _viz = KhrFind.Any<AssetVisualizer>();

            _ui.AddSection("Visualize");
            if (_viz == null) { _ui.AddLabel("(no visualizer in scene)"); }
            else
            {
                _boundsToggle = _ui.AddToggle("Show Bounds", on => _viz.ShowBounds = on, _viz.ShowBounds);
                _skeletonToggle = _ui.AddToggle("Show Skeleton", on => _viz.ShowSkeleton = on, _viz.ShowSkeleton);
                _wireToggle = _ui.AddToggle("Wireframe", on => _viz.Wireframe = on, _viz.Wireframe);
            }
            _ui.AddButton("Refresh", Rebuild);
        }

        private void AddCapabilitySection()
        {
            _ui.AddSection("Capabilities");
            var report = _hub.GetHealth();
            if (report == null) { _ui.AddLabel("(no health data)"); return; }

            _ui.AddLabel($"Expressions: {report.ExpressionCount}");
            foreach (var capability in report.Capabilities)
                _ui.AddLabel($"  {capability.Capability}: {capability.Status}");
        }

        private void AddExpressionSection()
        {
            var expressions = _hub.Expressions;
            var responses = _hub.ExpressionResponses;
            _ui.AddSection("Expressions");
            AddDerivedExpressionTypes();
            if (responses != null) _ui.AddLabel($"Passive responses: {responses.Count} (array-indexed)");
            if (expressions == null)
            {
                if (responses == null) _ui.AddLabel("(none)");
                else _ui.AddLabel("Unity controller adapter: not selected");
                return;
            }

            var handles = expressions.Expressions;
            int morph = 0, joint = 0, texture = 0, binary = 0;
            if (handles != null)
                foreach (var handle in handles)
                {
                    if ((handle.Domains & ExpressionDomain.Morph) != 0) morph++;
                    if ((handle.Domains & ExpressionDomain.Joint) != 0) joint++;
                    if ((handle.Domains & ExpressionDomain.Texture) != 0) texture++;
                    if (handle.IsBinary) binary++;
                }

            _ui.AddLabel($"Unity controller adapter: {expressions.Count}");
            _ui.AddLabel($"  Morph {morph} \u00b7 Joint {joint} \u00b7 TexTransform {texture}");
            _ui.AddLabel($"  Binary: {binary}");
            AddVocabularies("External expression mapping sets", expressions.InputVocabularySets);
            AddExpressionNames(handles);
        }

        // The expression types the source declares in extensionsUsed, and whether this importer animates their channels.
        private void AddDerivedExpressionTypes()
        {
            var used = SourceExtensionsUsed();
            var types = new List<string>();
            foreach (var extension in used)
            {
                bool registered = ExpressionDerivedExtensionRegistry.Default.TryGet(extension, out var derived);
                if (registered && !derived.ListsChannels) continue;
                if (!registered && !extension.StartsWith("KHR_character_expression_", System.StringComparison.Ordinal)) continue;
                if (extension == "KHR_character_expression_mapping") continue;
                types.Add($"{ShortExpressionType(extension)} ({(registered && derived.IsSupported ? "supported" : "unsupported")})");
            }
            if (types.Count > 0) _ui.AddLabel($"Types: {string.Join(", ", types)}");
        }

        private static string ShortExpressionType(string extension)
        {
            switch (extension)
            {
                case "KHR_character_expression_morphtarget": return "Morph";
                case "KHR_character_expression_joint": return "Joint";
                case "KHR_character_expression_texture_transform": return "TexTransform";
                default: return extension;
            }
        }

        private void AddVocabularies(string label, IReadOnlyList<string> vocabularies)
        {
            if (vocabularies == null || vocabularies.Count == 0) return;
            _ui.AddLabel($"{label}: {string.Join(", ", vocabularies)}");
        }

        private void AddExpressionNames(IReadOnlyList<ExpressionController.ExpressionHandle> handles)
        {
            if (handles == null || handles.Count == 0) return;
            var names = new List<string>();
            for (int i = 0; i < handles.Count && names.Count < MaxNamesShown; i++)
                if (!string.IsNullOrEmpty(handles[i].Name)) names.Add(handles[i].Name);
            if (names.Count == 0) return;
            string suffix = handles.Count > names.Count ? $" (+{handles.Count - names.Count} more)" : string.Empty;
            _ui.AddLabel($"  {string.Join(", ", names)}{suffix}");
        }

        private void AddSkeletonSection()
        {
            var skeleton = _hub.Skeleton;
            _ui.AddSection("Skeleton");
            if (skeleton == null) { _ui.AddLabel("(none)"); return; }

            int bones = skeleton.Result != null && skeleton.Result.Bones != null ? skeleton.Result.Bones.Count : 0;
            _ui.AddLabel($"Bones: {bones}");
            _ui.AddLabel($"Humanoid: {skeleton.HumanoidAvailable}");
            if (skeleton.RigVocabularies != null && skeleton.RigVocabularies.Count > 0)
                _ui.AddLabel($"Rig: {string.Join(", ", skeleton.RigVocabularies)}");
            foreach (var pose in skeleton.ReferencePoses)
                if (pose != null)
                    _ui.AddLabel($"Reference pose (animation {pose.AnimationIndex}): {pose.PoseType}" +
                                 (pose.IsValid ? string.Empty : " (invalid)"));
        }

        private void AddCameraHintSection()
        {
            var hints = _hub.CameraHints;
            _ui.AddSection("Camera hints");
            if (hints == null || hints.Hints == null || hints.Hints.Count == 0) { _ui.AddLabel("(none)"); return; }

            // A diagnostic view lists every hint, including unrecognized custom roles that menus leave out.
            _ui.AddLabel($"Count: {hints.Hints.Count}");
            foreach (var hint in hints.Hints)
            {
                if (hint == null) continue;
                string role = string.IsNullOrEmpty(hint.Role) ? "(role?)" : hint.Role;
                string custom = hints.IsRecognizedRole(hint.Role) ? string.Empty : ", custom";
                _ui.AddLabel($"  {hints.GetDisplayName(hint)} ({role}{custom})");
            }
        }

        private void AddGazeSection()
        {
            var targets = _hub.LookAtTargets;
            _ui.AddSection("Look-at target metadata");
            int count = targets?.Targets != null ? targets.Targets.Count : 0;
            _ui.AddLabel($"Authored targets: {count}");
        }

        private void AddGeometrySection()
        {
            _ui.AddSection("Geometry");
            var counts = SceneBoundsUtil.Count(_hub.gameObject);
            _ui.AddLabel($"Meshes {counts.Meshes} \u00b7 Tris {counts.Triangles}");
            _ui.AddLabel($"Materials {counts.Materials} \u00b7 Textures {counts.Textures}");
            _ui.AddLabel($"Renderers {counts.Renderers} \u00b7 Nodes {counts.Nodes}");
        }

        private void AddExtensionsSection()
        {
            _ui.AddSection("Extensions (source)");
            var used = SourceExtensionsUsed();
            _ui.AddLabel(used != null && used.Count > 0 ? $"used: {string.Join(", ", used)}" : "used: -");
        }

    }
}
