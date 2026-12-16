using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Samples.Shared;
using KhrCharacterDebug;
using Samples.Shared.SemanticDebug;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// The sample-hub adapter in Play mode: one host per scene, no Debug object until Debug mode is first used, the
    /// Debug canvas hidden by a CanvasGroup (never SetActive) and outside the <c>H</c> loops, the label tint, and the
    /// loader's <see cref="LoadedSourceTag"/> feeding the U-D1 card.
    /// </summary>
    public class SemanticDebugFoundationTests
    {
        private readonly List<Object> _created = new List<Object>();
        private Scene _loaded;

        [SetUp]
        public void SetUp()
        {
            SemanticDebugMode.ResetForPlaySession();
            DemoShortcuts.ResetHiddenState();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var o in _created)
                if (o != null) Object.Destroy(o);
            _created.Clear();
            foreach (var host in KhrFind.All<SemanticDebugHost>(includeInactive: true))
                Object.Destroy(host.gameObject);
            SemanticDebugMode.ResetForPlaySession();
            DemoShortcuts.ResetHiddenState();
            DemoUiBuilder.DebugTint = false;
            CharacterLoader.ForceSyntheticForTests = false;
            if (_loaded.IsValid() && _loaded.isLoaded) yield return SceneManager.UnloadSceneAsync(_loaded);
            _loaded = default;
            yield return null;
        }

        private SemanticDebugHost Host()
        {
            var host = SemanticDebugInstaller.EnsureHost(SceneManager.GetActiveScene());
            _created.Add(host.gameObject);
            return host;
        }

        private static int HostsIn(Scene scene) =>
            KhrFind.All<SemanticDebugHost>(includeInactive: true)
                .Count(h => h.gameObject.scene == scene);

        private static int DebugPanels() =>
            KhrFind.All<KhrDebugPanel>(includeInactive: true).Length;

        [UnityTest]
        public IEnumerator InstallerAddsExactlyOneHostPerScene()
        {
            var scene = SceneManager.GetActiveScene();
            var first = Host();
            var second = SemanticDebugInstaller.EnsureHost(scene);
            yield return null;
            Assert.AreSame(first, second);
            Assert.AreEqual(1, HostsIn(scene));
        }

        [UnityTest]
        public IEnumerator InstallerAddsOneHostToALoadedDemoScene()
        {
            CharacterLoader.ForceSyntheticForTests = true;
            yield return SceneManager.LoadSceneAsync("Expressions", LoadSceneMode.Additive);
            _loaded = SceneManager.GetSceneByName("Expressions");
            Assert.IsTrue(_loaded.IsValid() && _loaded.isLoaded, "the Expressions scene should be in Build Settings");
            yield return null;
            Assert.AreEqual(1, HostsIn(_loaded));
            Assert.AreEqual(0, DebugPanels(), "Debug mode is off, so no Debug canvas exists");
        }

        [UnityTest]
        public IEnumerator ExpressionsSceneOpensTheCardAndTheTableByDefault()
        {
            CharacterLoader.ForceSyntheticForTests = true;
            SemanticDebugMode.Enabled = true;
            yield return SceneManager.LoadSceneAsync("Expressions", LoadSceneMode.Additive);
            _loaded = SceneManager.GetSceneByName("Expressions");
            yield return null;
            yield return null;
            var host = SemanticDebugInstaller.EnsureHost(_loaded);
            Assert.IsNotNull(host.Panel, "the hub switch opens the panel in the next scene");
            Assert.IsTrue(host.Panel.IsOpen(DebugTool.Provenance));
            Assert.IsTrue(host.Panel.IsOpen(DebugTool.ExpressionTable), "D2 is the Expressions scene's primary tool");
            Assert.IsFalse(host.Panel.IsOpen(DebugTool.SuppressionGraph), "D3 is one click away");
            Assert.AreEqual(ToolAvailability.NotOffered, host.Core.GetAvailability(DebugTool.CameraHints));
        }

        [UnityTest]
        public IEnumerator ShowcaseOpensTheCameraHintsWithTheirFrusta()
        {
            CharacterLoader.ForceSyntheticForTests = true;
            SemanticDebugMode.Enabled = true;
            yield return SceneManager.LoadSceneAsync("CharacterShowcase", LoadSceneMode.Additive);
            _loaded = SceneManager.GetSceneByName("CharacterShowcase");
            yield return null;
            yield return null;
            var host = SemanticDebugInstaller.EnsureHost(_loaded);
            Assert.IsNotNull(host.Panel);
            Assert.IsTrue(host.Panel.IsOpen(DebugTool.CameraHints), "D4 is the Showcase's primary tool");
            Assert.IsTrue(host.Core.ShowFrusta);
            Assert.IsFalse(host.Panel.IsOpen(DebugTool.Gaze), "D5 is one click away");
            Assert.IsFalse(host.Core.ShowGaze);
        }

        [UnityTest]
        public IEnumerator RigAndPoseShowsRoleLabelsInPlaceOfTheSkeletonOverlay()
        {
            CharacterLoader.ForceSyntheticForTests = true;
            SemanticDebugMode.Enabled = true;
            yield return SceneManager.LoadSceneAsync("RigAndPose", LoadSceneMode.Additive);
            _loaded = SceneManager.GetSceneByName("RigAndPose");
            yield return null;
            yield return null;
            var host = SemanticDebugInstaller.EnsureHost(_loaded);
            Assert.IsNotNull(host.Panel);
            Assert.IsTrue(host.Panel.IsOpen(DebugTool.SkeletonRoles), "D6 is the Rig & Pose scene's primary tool");
            Assert.IsTrue(host.Core.ShowRoles);
            var viz = _loaded.GetRootGameObjects().Select(r => r.GetComponentInChildren<AssetVisualizer>()).FirstOrDefault(v => v != null);
            Assert.IsNotNull(viz, "the demo scenes carry an AssetVisualizer");
            viz.ShowSkeleton = true;
            yield return null;
            Assert.IsFalse(viz.ShowSkeleton, "the role labels replace the K skeleton while they show");
            host.Core.ToggleRoles();
            yield return null;
            Assert.IsTrue(viz.ShowSkeleton, "the skeleton comes back when the role labels go");
        }

        [UnityTest]
        public IEnumerator DebugOff_HideTwice_NoDebugObjectExists()
        {
            var host = Host();
            var shortcuts = new GameObject("Shortcuts").AddComponent<DemoShortcuts>();
            _created.Add(shortcuts.gameObject);
            yield return null;

            shortcuts.ToggleHideAllUi();
            yield return null;
            shortcuts.ToggleHideAllUi();
            yield return null;

            Assert.IsNull(host.Panel);
            Assert.AreEqual(0, DebugPanels());
            Assert.IsNull(GameObject.Find(KhrDebugPanel.CanvasName));
        }

        [UnityTest]
        public IEnumerator FirstTabCreatesTheCanvasAndTabHidesItWithTheCanvasGroup()
        {
            var host = Host();
            yield return null;
            Assert.IsNull(host.Panel);

            host.HandleTab();
            yield return null;
            Assert.IsNotNull(host.Panel, "the first Tab creates the Debug canvas");
            Assert.IsTrue(host.Active, "the first Tab turns Debug mode on for this scene");
            Assert.AreEqual(1f, host.Panel.Group.alpha);
            Assert.IsTrue(host.Panel.Group.blocksRaycasts);

            host.HandleTab();
            yield return null;
            Assert.AreEqual(0f, host.Panel.Group.alpha);
            Assert.IsFalse(host.Panel.Group.blocksRaycasts);
            Assert.IsTrue(host.Panel.gameObject.activeSelf, "hidden with the CanvasGroup, never SetActive");
            Assert.AreEqual(1, DebugPanels());
        }

        [UnityTest]
        public IEnumerator HideAllHidesTheDebugCanvasAndBringsItBack()
        {
            var host = Host();
            var shortcuts = new GameObject("Shortcuts").AddComponent<DemoShortcuts>();
            _created.Add(shortcuts.gameObject);
            var demo = DemoUiBuilder.Create("Demo panel");
            _created.Add(demo.gameObject);
            host.HandleTab();
            yield return null;

            Assert.IsNull(host.Panel.GetComponentInParent<DemoUiBuilder>(), "the Debug canvas is not a DemoUiBuilder child");
            shortcuts.ToggleHideAllUi();
            yield return null;
            Assert.AreEqual(0f, host.Panel.Group.alpha);
            Assert.IsFalse(demo.gameObject.activeSelf);
            Assert.IsTrue(host.Panel.gameObject.activeSelf);

            shortcuts.ToggleHideAllUi();
            yield return null;
            Assert.AreEqual(1f, host.Panel.Group.alpha);
            Assert.IsTrue(demo.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator HubSwitchOpensThePanelInTheNextScene()
        {
            SemanticDebugMode.Enabled = true;
            var host = Host();
            yield return null;
            yield return null;
            Assert.IsNotNull(host.Panel);
            Assert.AreEqual(1f, host.Panel.Group.alpha);
        }

        [Test]
        public void DebugModeResetsEveryPlaySession()
        {
            SemanticDebugMode.Enabled = true;
            SemanticDebugMode.ResetForPlaySession();
            Assert.IsFalse(SemanticDebugMode.Enabled);
        }

        [UnityTest]
        public IEnumerator DebugModeTurnsOrdinaryLabelsLightGrey()
        {
            var demo = DemoUiBuilder.Create("Demo panel");
            _created.Add(demo.gameObject);
            var plain = demo.AddLabel("plain label");
            var custom = demo.AddLabel("custom label");
            custom.color = Color.green;
            var normal = plain.color;
            var host = Host();
            host.HandleTab();
            yield return null;

            Assert.AreEqual(SemanticDebugStyle.ToColor("#C8C8C8"), plain.color);
            Assert.AreEqual(Color.green, custom.color);
            var later = demo.AddLabel("added while Debug mode is on");
            Assert.AreEqual(SemanticDebugStyle.ToColor("#C8C8C8"), later.color);

            DemoUiBuilder.DebugTint = false;
            Assert.AreEqual(normal, plain.color);
        }

        [UnityTest]
        public IEnumerator DiskLoadTagsTheRootWithItsFileAndPolicy()
        {
            var load = SandboxTestUtil.LoadSynthetic("SC-Body.glb", _created);
            yield return load;
            var tag = load.Current.GetComponent<LoadedSourceTag>();
            Assert.IsNotNull(tag);
            Assert.AreEqual("SC-Body.glb", tag.FileName);
            Assert.IsFalse(tag.FromMemory);
            Assert.AreEqual(CharacterExpressionHostPolicy.LegacyControllerWithAutoPlaySuppression, tag.HostPolicy);
            Assert.AreEqual("LegacyControllerWithAutoPlaySuppression", tag.Policy.HostPolicy);
            Assert.AreEqual(true, tag.Policy.SuppressAutoPlay);
            Assert.IsNotNull(tag.Facts);
            Assert.IsTrue(tag.Facts.Designated);
            Assert.AreEqual("SC-Body.glb", tag.Facts.FileName);
        }

        [UnityTest]
        public IEnumerator ByteLoadTagsTheRootWithItsJson()
        {
            var bytes = File.ReadAllBytes(CharacterLoader.SyntheticPath("SC-Body.glb"));
            var task = CharacterLoader.LoadFromBytesAsync(bytes, null);
            yield return SandboxTestUtil.WaitFor(task, 30f);
            var root = SandboxTestUtil.ResolveScene(task, _created);
            var tag = root.GetComponent<LoadedSourceTag>();
            Assert.IsNotNull(tag);
            Assert.IsTrue(tag.FromMemory);
            Assert.IsNull(tag.FileName);
            Assert.IsNotNull(tag.Facts);
            Assert.AreEqual(1, tag.Facts.SkeletonSets.Count);
        }

        [UnityTest]
        public IEnumerator ProvenanceForSCBodyIsActiveWithoutWarnings()
        {
            var load = SandboxTestUtil.LoadSynthetic("SC-Body.glb", _created);
            yield return load;
            var rows = ProvenanceCard.Build(load.Current);
            Assert.IsTrue(rows.Any(r => r.Text == "SkeletonMapping: Active"));
            Assert.IsFalse(rows.Any(r => r.Class == DebugClass.Violation || r.Class == DebugClass.Warning),
                string.Join("\n", rows.Select(r => r.Text)));
        }

        [UnityTest]
        public IEnumerator ProvenanceForSCDegradedNamesTheMissingRole()
        {
            var load = SandboxTestUtil.LoadSynthetic("SC-Degraded.glb", _created);
            yield return load;
            var rows = ProvenanceCard.Build(load.Current);
            Assert.IsTrue(rows.Any(r => r.Text.StartsWith("SkeletonMapping: Degraded")));
            var warning = rows.Single(r => r.Class == DebugClass.Warning);
            StringAssert.Contains("leftFoot", warning.Text);
            StringAssert.Contains("SK:68", warning.Text);
            Assert.IsFalse(rows.Any(r => r.Class == DebugClass.Violation));
        }

        [UnityTest]
        public IEnumerator ProvenanceForSCPartialHasNoSkeletonRowAndNoRed()
        {
            var load = SandboxTestUtil.LoadSynthetic("SC-Partial.glb", _created);
            yield return load;
            var rows = ProvenanceCard.Build(load.Current);
            Assert.IsFalse(rows.Any(r => r.Text.StartsWith("SkeletonMapping:")));
            Assert.IsTrue(rows.Any(r => r.Text == "Expression: Active"));
            Assert.IsFalse(rows.Any(r => r.Class == DebugClass.Violation));
        }

        [UnityTest]
        public IEnumerator SubjectsAreFoundByComponentIncludingHintOnlyFiles()
        {
            var body = SandboxTestUtil.LoadSynthetic("SC-Body.glb", _created);
            yield return body;
            var hints = SandboxTestUtil.LoadSynthetic("VH-Primitive.glb", _created);
            yield return hints;
            var subjects = KhrDebugSubjects.Find();
            Assert.Contains(body.Current, subjects);
            Assert.Contains(hints.Current, subjects);
            Assert.AreEqual("VH-Primitive.glb", KhrDebugSubjects.Label(hints.Current));
        }

        [UnityTest]
        public IEnumerator PanelShowsTheCardAndTheCredit()
        {
            var load = SandboxTestUtil.LoadSynthetic("SC-Body.glb", _created);
            yield return load;
            var host = Host();
            host.HandleTab();
            yield return null;
            yield return null;
            var texts = host.Panel.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList();
            Assert.IsTrue(texts.Any(t => t.Contains("listing-only designation")), "U-D1 is on by default");
            Assert.IsTrue(texts.Any(t => t.Contains("SC-Body.glb")), "the subject is named by its file name");
            Assert.IsFalse(texts.Any(t => t.Contains(Path.DirectorySeparatorChar + "Synthetic")), "no paths on screen");
        }
    }
}
