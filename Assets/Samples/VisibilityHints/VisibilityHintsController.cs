using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using Samples.Shared;
using UnityGLTF.VisibilityHints;

namespace Samples.VisibilityHints
{
    /// <summary>
    /// VisibilityHints demo. Demonstrates passive role-based predicates (KHR_node_visibility_hint +
    /// KHR_mesh_primitive_visibility_hint, spec 314c95c5) evaluated by a <see cref="ViewContextController"/> and
    /// realized by this sample's optional camera-scoped material adapter. It lets you SWAP the shown asset between
    /// the built-in procedural figure and the khr_character example glbs (the per-role variants under
    /// <c>SampleAssets/VRM_KHR_Examples</c>). A role-logic dropdown picks the application logic of the main camera's
    /// view (<see cref="RoleChoices"/>: no logic, a first-person view, a spectator view, or a mirror view) so you can
    /// watch the scoped no-draw material route live. Other cameras, such as the Scene view, are left unmanaged.
    /// <list type="bullet">
    /// <item>Procedural figure — Head: node <c>third_person</c>; Arms: node <c>first_person</c>; Status: node
    /// <c>first_person</c> + <c>ACME_mirror_only</c> (the specification's "SelfStatus" example: drawn for the user's
    /// own eyes and in mirrors, not for spectators); Mask shell: primitive <c>third_person</c> on one sub-mesh (the
    /// strap sub-mesh always stays). With no role logic nothing is hidden.</item>
    /// <item>Example glbs — each variant isolates one role on the real avatar; the sample adapter consumes the same
    /// passive predicates without making materials normative.</item>
    /// </list>
    /// <para>The procedural figure is the default (self-contained + deterministic; the scene smoke test asserts
    /// against it). <see cref="BuildSampleFigure"/> stays public/static so a test builds the same hierarchy.</para>
    /// </summary>
    public class VisibilityHintsController : DemoControllerBase
    {
        private DemoUiBuilder _ui;
        private Text _status;
        private Dropdown _assetDropdown;
        private readonly List<string> _assetPaths = new List<string>(); // parallel to the dropdown; null = procedural
        private Transform _contentRoot;
        private GameObject _current;
        private ViewContextController _view;
        private VisibilityHintsCameraAdapter _renderAdapter;
        private int _roleChoice;
        private int _swapRequestId; // monotonically increasing; a load whose id is stale was superseded

        private void Start()
        {
            // Import plugins (KHR-Character + visibility-hint) are enabled centrally in SamplePluginBootstrap
            // (BeforeSceneLoad) and CharacterLoader.EnableImportPlugin, so this scene no longer enables the hint
            // plugin itself — hint import is now deterministic regardless of which demo scene ran first.
            _ui = CreatePanel("Visibility Hints");
            _ui.AddLabel("KHR_node_visibility_hint + KHR_mesh_primitive_visibility_hint — role-based visibility. " +
                         "Swap between the built-in figure and the khr_character example assets, then pick the " +
                         "application's role logic for the main camera's view.");

            var content = new GameObject("LoadedContent");
            content.transform.SetParent(transform, false);
            _contentRoot = content.transform;

            var assetOptions = BuildAssetOptions();
            string picked = CharacterPicker.ResolvePath(null, out string pickNotice);
            int initial = picked != null ? System.Math.Max(0, _assetPaths.IndexOf(picked)) : 0;
            _assetDropdown = _ui.AddDropdown("Asset", assetOptions, i =>
            {
                if (i >= 0 && i < _assetPaths.Count) CharacterPicker.Selected = _assetPaths[i];
                _ = SwapTo(i);
            }, initial);
            if (pickNotice != null)
            {
                _ui.AddLabel(pickNotice);
                CharacterPicker.Selected = null;
            }
            var roleOptions = new List<string>();
            foreach (var choice in RoleChoices) roleOptions.Add(choice.Label);
            _ui.AddDropdown("Role logic", roleOptions, OnRoleChoiceChosen, 0);
            _status = _ui.AddLabel(string.Empty);

            Caveats.Render(_ui, Caveats.WithHeroStatus(Caveat.Draft));

            // Default = the built-in procedural figure: synchronous + deterministic, and what the scene smoke test
            // asserts against. Swap the dropdown to a khr_character example glb to see the hints on a real avatar.
            if (initial == 0) ShowProceduralFigure();
            else _ = SwapTo(initial);
        }

        // ── Asset list + swapping ────────────────────────────────────────

        private List<string> BuildAssetOptions()
        {
            var options = new List<string> { "Procedural figure (built-in)" };
            _assetPaths.Clear();
            _assetPaths.Add(null); // sentinel: the procedural figure

            foreach (var rel in CharacterLoader.HeroVariantRelativePaths)
            {
                string abs = Path.Combine(Application.dataPath, rel);
                // IsRealGlb (not File.Exists): keep un-smudged Git-LFS pointers out of the picker so selecting one
                // can't feed a ~130-byte text file to the importer.
                if (!CharacterLoader.IsRealGlb(abs)) continue;
                options.Add($"Example: {RoleFromFileName(abs)}");
                _assetPaths.Add(abs);
            }
            foreach (var (label, path) in CharacterPicker.Entries())
            {
                if (_assetPaths.Contains(path)) continue;
                options.Add(label);
                _assetPaths.Add(path);
            }
            return options;
        }

        private static string RoleFromFileName(string path)
        {
            const string prefix = "khr-character-example-";
            string n = Path.GetFileNameWithoutExtension(path);
            return n.StartsWith(prefix) ? n.Substring(prefix.Length) : n; // e.g. "third-person"
        }

        private async System.Threading.Tasks.Task SwapTo(int index)
        {
            if (index < 0 || index >= _assetPaths.Count) return;
            int request = ++_swapRequestId; // supersede any in-flight swap so its result is dropped, not shown
            string path = _assetPaths[index];
            if (path == null) { ShowProceduralFigure(); return; }
            string problem = CharacterLoader.DescribeUnloadable(path);
            if (problem != null) { SetStatus(problem); return; }

            ClearCurrent();
            SetStatus($"Loading {Path.GetFileName(path)} …");
            GameObject go;
            try { go = await CharacterLoader.LoadAsync(path, _contentRoot); }
            catch (System.Exception e) { Debug.LogException(e); SetStatus("Load failed: " + e.Message); return; }

            // A newer swap (or a scene change) started while this load was in flight: drop this result so we don't
            // leak an orphaned figure under _contentRoot or desync the dropdown from what's shown.
            if (this == null || request != _swapRequestId)
            {
                if (go != null) Destroy(go);
                return;
            }
            if (go == null) { SetStatus("Load failed (no scene)."); return; }

            _current = go;
            _view = go.GetComponentInChildren<ViewContextController>(true);
            ConfigureRenderAdapter();
            ApplyViewMode();
            FrameScene(go, new Bounds(new Vector3(0f, 1f, 0f), new Vector3(1.5f, 2f, 1f)));
            SetStatus(_view != null
                ? $"Loaded {Path.GetFileName(path)}. Change the role logic to see the hint applied."
                : $"Loaded {Path.GetFileName(path)} — this asset carries no visibility hints.");
        }

        private void ShowProceduralFigure()
        {
            ClearCurrent();
            _current = BuildSampleFigure(_contentRoot);
            _view = _current.GetComponent<ViewContextController>();
            ConfigureRenderAdapter();
            ApplyViewMode();
            FrameScene(_current, new Bounds(new Vector3(0f, 1f, 0f), new Vector3(1.5f, 2f, 1f)));
            SetStatus("Built-in figure — Head: node third_person; Arms: node first_person; Status: node first_person + " +
                      "ACME_mirror_only; Mask shell: primitive third_person (the strap stays). With no role logic " +
                      "nothing is hidden; pick a first-person, spectator or mirror view to see the roles apply.");
        }

        private void ClearCurrent()
        {
            if (_current != null) Destroy(_current);
            _current = null;
            _view = null;
            _renderAdapter = null;
        }

        // ── Role logic ───────────────────────────────────────────────────

        /// <summary>The custom role this demo's application profile defines and applies in its mirror views.</summary>
        public const string MirrorRole = "ACME_mirror_only";

        /// <summary>
        /// The application role logic offered for the main camera's view. No logic hides nothing. The other three
        /// follow <see cref="FirstPersonRolePolicy"/>: first_person in the user's own view, third_person in every
        /// other view; this application also recognizes <see cref="MirrorRole"/> and applies it in its mirror view.
        /// </summary>
        public static readonly (string Label, VisibilityRoleContext Roles)[] RoleChoices =
        {
            ("No logic (inspector: nothing hidden)", VisibilityRoleContext.NoLogic),
            ("First-person view (user's own eyes)", FirstPersonRolePolicy.ForView(true, null, new[] { MirrorRole })),
            ("Spectator view (third person)", FirstPersonRolePolicy.ForView(false, null, new[] { MirrorRole })),
            ("Mirror view (third person + " + MirrorRole + ")", FirstPersonRolePolicy.ForView(false, new[] { MirrorRole })),
        };

        private void OnRoleChoiceChosen(int choice)
        {
            if (choice < 0 || choice >= RoleChoices.Length) return;
            _roleChoice = choice;
            ApplyViewMode();
        }

        private void ApplyViewMode()
        {
            if (_view != null) _view.SetDefaultRoles(RoleChoices[_roleChoice].Roles);
        }

        private void ConfigureRenderAdapter()
        {
            if (_view == null) return;
            _renderAdapter = _view.GetComponent<VisibilityHintsCameraAdapter>();
            if (_renderAdapter == null)
                _renderAdapter = _view.gameObject.AddComponent<VisibilityHintsCameraAdapter>();
            _renderAdapter.Configure(Camera.main);
        }

        private void SetStatus(string s) { if (_status != null) _status.text = s; }

        /// <summary>
        /// Builds the hinted figure (parts + <see cref="NodeVisibilityHintSet"/> + <see cref="PrimitiveVisibilityHintSet"/>
        /// + <see cref="ViewContextController"/>) under <paramref name="parent"/> and returns its root. Public/static so
        /// a test can build and assert the same hierarchy the demo shows. The passive evaluator does not alter the
        /// hierarchy; a host must explicitly open a render scope to realize its predicates.
        /// </summary>
        public static GameObject BuildSampleFigure(Transform parent)
        {
            var root = new GameObject("VisibilityHintsFigure");
            if (parent != null) root.transform.SetParent(parent, false);

            // Track the runtime materials + mesh this figure creates so ProceduralFigureResources.OnDestroy frees
            // them when the figure is destroyed (Destroy(gameObject) frees the GameObjects but not the runtime
            // new Material()/new Mesh() they reference).
            var owned = root.AddComponent<ProceduralFigureResources>();

            // The controller starts with no role logic (nothing hidden); the demo applies its role choice.
            root.AddComponent<ViewContextController>();
            var materials = root.AddComponent<ScopedMaterialVisibilityAdapter>();
            materials.NoDrawMaterial = InvisibleMaterialInstaller.GetNoDrawMaterial();

            // Torso: no hint authored, so the controller leaves it unmanaged — always visible.
            MakePart(root.transform, "Torso", PrimitiveType.Capsule,
                new Vector3(0f, 1.0f, 0f), new Vector3(0.6f, 0.7f, 0.6f), new Color(0.30f, 0.55f, 0.85f), owned);

            var head = MakePart(root.transform, "Head", PrimitiveType.Sphere,
                new Vector3(0f, 1.75f, 0f), Vector3.one * 0.45f, new Color(0.90f, 0.75f, 0.60f), owned);

            var arms = MakePart(root.transform, "Arms", PrimitiveType.Cube,
                new Vector3(0f, 1.15f, 0.5f), new Vector3(0.7f, 0.18f, 0.18f), new Color(0.85f, 0.55f, 0.30f), owned);

            // Status: the specification's "SelfStatus" example, meant for the user's own eyes and mirrors.
            var status = MakePart(root.transform, "Status", PrimitiveType.Cube,
                new Vector3(0.35f, 1.45f, 0.42f), Vector3.one * 0.15f, new Color(0.25f, 0.80f, 0.45f), owned);

            // Mask: a 2-sub-mesh renderer (one shared mesh) so a per-primitive hint can target ONE sub-mesh.
            // sub-mesh 0 = a strap that stays visible; sub-mesh 1 = the faceplate shell, hinted third_person, so
            // it hides in first person (the classic "don't render the inside of your own head/mask" case).
            var maskMesh = MakeMaskMesh();
            owned.Track(maskMesh);
            var mask = new GameObject("Mask", typeof(MeshFilter), typeof(MeshRenderer));
            mask.transform.SetParent(root.transform, false);
            mask.transform.localPosition = new Vector3(0f, 1.75f, 0f);
            mask.transform.localScale = Vector3.one * 0.5f;
            mask.GetComponent<MeshFilter>().sharedMesh = maskMesh;
            mask.GetComponent<MeshRenderer>().sharedMaterials = new[]
            {
                NewMaterial("MaskStrap", new Color(0.20f, 0.20f, 0.22f), owned),
                NewMaterial("MaskShell", new Color(0.85f, 0.20f, 0.25f), owned),
            };

            root.AddComponent<NodeVisibilityHintSet>().Bind(new List<NodeVisibilityHintSet.NodeVisibilityEntry>
            {
                new NodeVisibilityHintSet.NodeVisibilityEntry
                    { Node = head.transform, Roles = new[] { VisibilityHintExtensionNames.RoleThirdPerson }, Label = "Head" },
                new NodeVisibilityHintSet.NodeVisibilityEntry
                    { Node = arms.transform, Roles = new[] { VisibilityHintExtensionNames.RoleFirstPerson }, Label = "Arms" },
                new NodeVisibilityHintSet.NodeVisibilityEntry
                {
                    Node = status.transform,
                    Roles = new[] { VisibilityHintExtensionNames.RoleFirstPerson, MirrorRole },
                    Label = "Self status",
                },
            });

            root.AddComponent<PrimitiveVisibilityHintSet>().Bind(new List<PrimitiveVisibilityHintSet.PrimitiveVisibilityEntry>
            {
                new PrimitiveVisibilityHintSet.PrimitiveVisibilityEntry
                    { Mesh = maskMesh, SubMesh = 1, Roles = new[] { VisibilityHintExtensionNames.RoleThirdPerson }, Label = "Mask Shell" },
            });

            return root;
        }

        private static GameObject MakePart(Transform parent, string name, PrimitiveType prim, Vector3 pos, Vector3 scale, Color color, ProceduralFigureResources owned)
        {
            var go = GameObject.CreatePrimitive(prim);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = NewMaterial(name + "Mat", color, owned);
            return go;
        }

        // A single mesh with two sub-meshes built from two offset boxes, so a per-primitive hint can target one
        // of them: sub-mesh 0 = a thin strap that stays visible; sub-mesh 1 = the faceplate shell in front of the
        // face. Copies Unity's built-in cube geometry (correct winding/UVs) transformed into each box.
        private static Mesh MakeMaskMesh()
        {
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var src = temp.GetComponent<MeshFilter>().sharedMesh;
            var baseVerts = src.vertices;
            var baseUv = src.uv;
            var baseTris = src.triangles;
            Object.DestroyImmediate(temp);

            // Box 0 (strap): a low, thin bar near the neck/collar — remains visible (no hint).
            var strap = TransformBox(baseVerts, new Vector3(0f, -0.55f, 0.15f), new Vector3(0.75f, 0.18f, 0.55f));
            // Box 1 (shell): a wide faceplate covering the front of the face — hinted third_person.
            var shell = TransformBox(baseVerts, new Vector3(0f, 0.10f, 0.55f), new Vector3(1.0f, 0.95f, 0.14f));

            var verts = new Vector3[strap.Length + shell.Length];
            strap.CopyTo(verts, 0);
            shell.CopyTo(verts, strap.Length);

            var uv = new Vector2[baseUv.Length * 2];
            baseUv.CopyTo(uv, 0);
            baseUv.CopyTo(uv, baseUv.Length);

            var sub1 = new int[baseTris.Length];
            for (int i = 0; i < baseTris.Length; i++) sub1[i] = baseTris[i] + strap.Length;

            var mesh = new Mesh { name = "MaskTwoSubMesh", vertices = verts, uv = uv };
            mesh.subMeshCount = 2;
            mesh.SetTriangles(baseTris, 0); // sub-mesh 0 = strap (indexes into the first vertex block)
            mesh.SetTriangles(sub1, 1);     // sub-mesh 1 = shell  (offset into the second block)
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Scale + translate a copy of the unit cube's vertices (Unity's cube spans -0.5..0.5) into a box.
        private static Vector3[] TransformBox(Vector3[] src, Vector3 offset, Vector3 size)
        {
            var r = new Vector3[src.Length];
            for (int i = 0; i < src.Length; i++)
                r[i] = new Vector3(src[i].x * size.x, src[i].y * size.y, src[i].z * size.z) + offset;
            return r;
        }

        // A lit material for the active render pipeline (URP/Built-in), tinted so parts are visually distinct and
        // never fall back to the magenta error shader.
        private static Material NewMaterial(string name, Color color, ProceduralFigureResources owned = null)
        {
            var mat = new Material(RenderPipelineUtil.LitShader()) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color); // URP Lit
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);         // Built-in Standard
            owned?.Track(mat);
            return mat;
        }
    }
}
