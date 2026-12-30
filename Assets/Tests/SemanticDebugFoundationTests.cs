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
        private HashSet<UnityEngine.EventSystems.EventSystem> _eventSystemsBefore;

        [SetUp]
        public void SetUp()
        {
            SemanticDebugMode.ResetForPlaySession();
            DemoShortcuts.ResetHiddenState();
            _eventSystemsBefore = new HashSet<UnityEngine.EventSystems.EventSystem>(KhrFind.All<UnityEngine.EventSystems.EventSystem>(true));
        }

        // Runs even when the test failed: the Debug canvas, its lines and any EventSystem the test added are root
        // objects of the shared test scene, so they would leak into the next test.
        [TearDown]
        public void DestroyDebugObjects()
        {
            CameraControlPanel.OtherUiHidden = false;
            LoadedSourceTag.FailAttachForTests = false;
            foreach (var panel in KhrFind.All<KhrDebugPanel>(true)) Object.Destroy(panel.gameObject);
            var lines = GameObject.Find(KhrDebugDraw.LineRootName);
            if (lines != null) Object.Destroy(lines);
            foreach (var es in KhrFind.All<UnityEngine.EventSystems.EventSystem>(true))
                if (!_eventSystemsBefore.Contains(es)) Object.Destroy(es.gameObject);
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
            Assert.AreEqual(0f, demo.Group.alpha);
            Assert.IsFalse(demo.Group.blocksRaycasts);
            Assert.IsTrue(demo.gameObject.activeSelf, "a sample panel hides with its CanvasGroup, never SetActive");
            Assert.IsTrue(host.Panel.gameObject.activeSelf);

            shortcuts.ToggleHideAllUi();
            yield return null;
            Assert.AreEqual(1f, host.Panel.Group.alpha);
            Assert.AreEqual(1f, demo.Group.alpha);
            Assert.IsTrue(demo.Group.blocksRaycasts);
        }

        [UnityTest]
        public IEnumerator HideOtherUiThenHTwiceKeepsTheOtherPanelsHidden()
        {
            var host = Host();
            var shortcuts = new GameObject("Shortcuts").AddComponent<DemoShortcuts>();
            _created.Add(shortcuts.gameObject);
            var demo = DemoUiBuilder.Create("Demo panel");
            _created.Add(demo.gameObject);
            var camera = new GameObject("CameraPanel").AddComponent<CameraControlPanel>();
            _created.Add(camera.gameObject);
            var cameraUi = DemoUiBuilder.Create("Camera", new Vector2(300f, 300f));
            _created.Add(cameraUi.gameObject);
            cameraUi.VisibilityId = UiVisibility.CameraPanel;
            host.HandleTab();
            yield return null;

            camera.HideOtherUi(true);
            shortcuts.ToggleHideAllUi();
            yield return null;
            Assert.AreEqual(0f, cameraUi.Group.alpha, "H hides the Camera panel too");
            shortcuts.ToggleHideAllUi();
            yield return null;
            Assert.AreEqual(1f, cameraUi.Group.alpha);
            Assert.AreEqual(0f, demo.Group.alpha, "H, H gives back the state before H: the other panels stay hidden");
            Assert.AreEqual(0f, host.Panel.Group.alpha);

            camera.HideOtherUi(false);
            yield return null;
            Assert.AreEqual(1f, demo.Group.alpha);
            Assert.AreEqual(1f, host.Panel.Group.alpha);
        }

        [UnityTest]
        public IEnumerator TabWhileHHidesAllTakesEffectWhenHShowsTheUiAgain()
        {
            var host = Host();
            var shortcuts = new GameObject("Shortcuts").AddComponent<DemoShortcuts>();
            _created.Add(shortcuts.gameObject);
            host.HandleTab();
            yield return null;
            Assert.AreEqual(1f, host.Panel.Group.alpha);

            shortcuts.ToggleHideAllUi();
            yield return null;
            host.HandleTab();
            yield return null;
            Assert.AreEqual(0f, host.Panel.Group.alpha, "still hidden with the rest of the UI");
            Assert.IsFalse(host.Core.Shown, "Tab closed the panel");

            shortcuts.ToggleHideAllUi();
            yield return null;
            Assert.AreEqual(0f, host.Panel.Group.alpha, "H shows the UI again, and the panel stays closed");

            shortcuts.ToggleHideAllUi();
            yield return null;
            host.HandleTab();
            yield return null;
            Assert.AreEqual(0f, host.Panel.Group.alpha, "Tab opened it while H hides all");
            shortcuts.ToggleHideAllUi();
            yield return null;
            Assert.AreEqual(1f, host.Panel.Group.alpha, "H shows it open");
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
            load.Current.GetComponent<LoadedSourceTag>().Credit = "Character: test credit, CC0";
            var host = Host();
            host.HandleTab();
            host.Panel.SelectSubject(load.Current);
            yield return new WaitForSecondsRealtime(1.1f);
            var texts = host.Panel.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList();
            Assert.IsTrue(texts.Any(t => t.Contains("listing-only designation")), "U-D1 is on by default");
            Assert.IsTrue(texts.Any(t => t.Contains("SC-Body.glb")), "the subject is named by its file name");
            Assert.IsFalse(texts.Any(t => t.Contains(Path.DirectorySeparatorChar + "Synthetic")), "no paths on screen");
            var footer = host.Panel.transform.Find("Panel/Footer");
            Assert.IsNotNull(footer);
            Assert.IsTrue(footer.GetComponentsInChildren<Text>(true).Any(t => t.text == "Character: test credit, CC0"),
                "the footer carries the subject's credit");
        }

        [Test]
        public void WithDebugModeOnTheHostCollectsImportMessagesBeforeTheFirstShow()
        {
            KhrDebugLog.Uninstall();
            Host();
            Assert.IsFalse(KhrDebugLog.Installed, "Debug mode off: no log hook");
            Object.DestroyImmediate(KhrFind.All<SemanticDebugHost>(includeInactive: true).Single().gameObject);
            SemanticDebugMode.Enabled = true;
            Host();
            Assert.IsTrue(KhrDebugLog.Installed, "installed when the host starts, before scene code imports");
        }

        [Test]
        public void AttachReusesASourceComponentTheAppAlreadyAdded()
        {
            var root = new GameObject("Root");
            _created.Add(root);
            var existing = root.AddComponent<KhrSourceJson>();
            var policy = new PolicyFacts { HostPolicy = "Passive" };
            var source = LoadedSourceTag.Attach(root, System.IO.Path.Combine("x", "SC-Body.glb"), null, CharacterExpressionHostPolicy.Passive, policy);
            Assert.AreSame(existing, source, "DisallowMultipleComponent forbids a second source component");
            Assert.AreEqual(1, root.GetComponents<KhrSourceJson>().Length);
            Assert.AreEqual("SC-Body.glb", existing.FileName);
            Assert.AreSame(policy, existing.Policy);
        }

        [UnityTest]
        public IEnumerator CameraPanelHideOtherUiAlsoHidesTheDebugCanvasAndOverlays()
        {
            var host = Host();
            host.HandleTab();
            yield return null;
            var camera = new GameObject("CameraPanel").AddComponent<CameraControlPanel>();
            _created.Add(camera.gameObject);
            camera.HideOtherUi(true);
            yield return null;
            Assert.AreEqual(0f, host.Panel.Group.alpha);
            Assert.IsFalse(host.Panel.Draw.Visible, "the 3D overlays hide too");
            camera.HideOtherUi(false);
            yield return null;
            Assert.AreEqual(1f, host.Panel.Group.alpha);
            Assert.IsTrue(host.Panel.Draw.Visible);
        }

        [UnityTest]
        public IEnumerator WithTwoScenesOnlyOneHostDrivesTheTint()
        {
            var first = Host();
            var other = SceneManager.CreateScene("SemanticDebugOther" + System.Guid.NewGuid().ToString("N"));
            var second = SemanticDebugInstaller.EnsureHost(other);
            first.HandleTab();
            for (int i = 0; i < 3; i++)
            {
                yield return null;
                Assert.IsTrue(DemoUiBuilder.DebugTint, "the inactive host must not switch the tint back off");
            }
            Assert.IsFalse(second.Active);
            yield return SceneManager.UnloadSceneAsync(other);
            yield return null;
            Assert.IsTrue(DemoUiBuilder.DebugTint);
        }

        [UnityTest]
        public IEnumerator ASourceTagFailureDoesNotFailTheLoad()
        {
            LoadedSourceTag.FailAttachForTests = true;
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("source tag"));
            var bytes = File.ReadAllBytes(CharacterLoader.SyntheticPath("SC-Body.glb"));
            var task = CharacterLoader.LoadFromBytesAsync(bytes, null);
            yield return SandboxTestUtil.WaitFor(task, 30f);
            var root = SandboxTestUtil.ResolveScene(task, _created);
            Assert.IsNotNull(root, "the character still loads");
            Assert.IsNull(root.GetComponent<LoadedSourceTag>());
        }

        [UnityTest]
        public IEnumerator RestyledDemoPanelKeepsItsNamesAndResizes()
        {
            var demo = DemoUiBuilder.Create("Demo panel", new Vector2(300f, 300f));
            _created.Add(demo.gameObject);
            yield return null;
            Assert.AreEqual("DemoUI", demo.gameObject.name);
            Assert.AreSame(demo.Panel, demo.transform.Find("Panel"));
            Assert.IsNotNull(demo.Panel.Find("ScrollView"));
            var grip = demo.Panel.Find("ResizeGrip");
            Assert.IsNotNull(grip);
            var drag = grip.GetComponent<DemoPanelDrag>();
            Assert.IsNotNull(drag, "the grip keeps the sample's drag component");

            var before = demo.Panel.sizeDelta;
            var p = demo.Panel.pivot;
            var delta = new Vector2(p.x < 0.5f ? 40f : -40f, p.y < 0.5f ? 30f : -30f);
            drag.OnDrag(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { delta = delta });
            Assert.Greater(demo.Panel.sizeDelta.x, before.x);
            Assert.Greater(demo.Panel.sizeDelta.y, before.y);
        }
    }
}
