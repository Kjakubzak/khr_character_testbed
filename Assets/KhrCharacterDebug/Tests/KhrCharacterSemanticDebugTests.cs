using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityGLTF;
using UnityGLTF.KhrCharacter;
using KhrCharacterDebug;

namespace KhrCharacterDebug.Tests
{
    /// <summary>
    /// The debug core used on its own: a bare scene, a character imported straight through UnityGLTF (no sample code),
    /// and <see cref="KhrCharacterSemanticDebug"/> added by hand.
    /// </summary>
    public class KhrCharacterSemanticDebugTests
    {
        private Scene _scene;
        private Scene _previous;
        private readonly Dictionary<KhrCharacterImportPlugin, bool> _pluginState = new Dictionary<KhrCharacterImportPlugin, bool>();
        private HashSet<UnityEngine.EventSystems.EventSystem> _eventSystemsBefore;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _eventSystemsBefore = SemanticDebugTestCleanup.EventSystems();
            _previous = SceneManager.GetActiveScene();
            _scene = SceneManager.CreateScene("KhrDebugBare" + System.Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(_scene);
            var settings = GLTFSettings.GetOrCreateSettings();
            foreach (var plugin in settings.ImportPlugins)
                if (plugin is KhrCharacterImportPlugin character)
                {
                    _pluginState[character] = character.Enabled;
                    character.Enabled = true;
                }
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnloadScene()
        {
            if (_previous.IsValid()) SceneManager.SetActiveScene(_previous);
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
        }

        // Runs even when the test fails, and before UnityTearDown unloads the scene.
        [TearDown]
        public void RestoreSettings()
        {
            KhrDebugPanel.FailBuildForTests = false;
            foreach (var entry in _pluginState) entry.Key.Enabled = entry.Value;
            _pluginState.Clear();
            SemanticDebugTestCleanup.DestroyDebugObjects(_eventSystemsBefore);
        }

        private static byte[] FixtureBytes(string name)
        {
            string path = SemanticDebugTestData.FixturePath(name);
            if (!File.Exists(path)) Assert.Ignore($"{name}.glb is not in this checkout.");
            return File.ReadAllBytes(path);
        }

        private static IEnumerator Import(byte[] glb, List<GameObject> result)
        {
            var host = new GameObject("ImportHost");
            var options = new ImportOptions { AsyncCoroutineHelper = host.AddComponent<AsyncCoroutineHelper>() };
            var importer = new GLTFSceneImporter(new MemoryStream(glb), options);
            var task = importer.LoadSceneAsync();
            float deadline = Time.realtimeSinceStartup + 30f;
            while (!task.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(task.IsCompleted, "the UnityGLTF import did not finish");
            if (task.Exception != null) throw task.Exception;
            result.Add(importer.LastLoadedScene);
            importer.Dispose();
            Object.Destroy(host);
        }

        private static List<string> Texts(KhrCharacterSemanticDebug debug) =>
            debug.Panel.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList();

        [UnityTest]
        public IEnumerator ShowsTheCardForADirectUnityGltfImport()
        {
            var bytes = FixtureBytes("SC-Body");
            var imported = new List<GameObject>();
            yield return Import(bytes, imported);
            var root = imported[0];
            Assert.IsNotNull(root.GetComponent<KhrCharacter>(), "UnityGLTF should add the hub for a designated file");
            root.AddComponent<KhrSourceJson>().SetSourceBytes(bytes, "SC-Body.glb");

            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            yield return null;
            Assert.IsNull(debug.Panel, "nothing is built before the first Show");

            debug.Show();
            debug.Panel.SelectSubject(root);
            yield return null;
            yield return null;
            var texts = Texts(debug);
            Assert.IsTrue(texts.Any(t => t.Contains("listing-only designation")));
            Assert.IsTrue(texts.Any(t => t == "SC-Body.glb" || t.Contains("File: SC-Body.glb")));
            Assert.IsTrue(texts.Any(t => t == "SkeletonMapping: Active"));
            Assert.AreEqual(1f, debug.Panel.Group.alpha);
            Assert.AreEqual(_scene, debug.Panel.gameObject.scene);

            debug.Hide();
            yield return null;
            Assert.AreEqual(0f, debug.Panel.Group.alpha);
            Assert.IsFalse(debug.Panel.Group.blocksRaycasts);
            Assert.IsTrue(debug.Panel.gameObject.activeSelf);

            debug.Show();
            debug.HiddenByHost = true;
            yield return null;
            Assert.AreEqual(0f, debug.Panel.Group.alpha, "a host hide-all wins over Show");
            debug.HiddenByHost = false;
            yield return null;
            Assert.AreEqual(1f, debug.Panel.Group.alpha);
        }

        [UnityTest]
        public IEnumerator TheOpenedToolIsScrolledIntoViewBelowTheCard()
        {
            var bytes = FixtureBytes("SC-Body");
            var imported = new List<GameObject>();
            yield return Import(bytes, imported);
            imported[0].AddComponent<KhrSourceJson>().SetSourceBytes(bytes, "SC-Body.glb");
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.SetAvailability(DebugTool.SkeletonRoles, ToolAvailability.OnByDefault);
            debug.Show();
            debug.Panel.SelectSubject(imported[0]);
            yield return null;
            yield return null;
            Assert.IsTrue(debug.Panel.IsSectionTopInView(DebugTool.SkeletonRoles), "the scene's primary tool is in view on open");

            debug.Panel.SetOpen(DebugTool.Writers, true);
            yield return null;
            yield return null;
            Assert.IsTrue(debug.Panel.IsSectionTopInView(DebugTool.Writers), "a tool opened from the toolbar is in view");
            float offset = debug.Panel.SectionOffsetFromViewportTop(DebugTool.Writers);
            Assert.That(offset, Is.InRange(0f, PanelScroll.Margin + 2f),
                "the last section, shorter than the viewport, still reaches the top: no tail of the section above shows");
        }

        [UnityTest]
        public IEnumerator WithoutSourceJsonTheFileColumnSaysSo()
        {
            var imported = new List<GameObject>();
            yield return Import(FixtureBytes("SC-Body"), imported);
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(imported[0]);
            yield return null;
            yield return null;
            var texts = Texts(debug);
            Assert.IsTrue(texts.Any(t => t.StartsWith("No source JSON supplied")));
            Assert.IsTrue(texts.Any(t => t.StartsWith("SkeletonMapping:")), "the UNITY column still works");
            Assert.IsTrue(texts.Any(t => t.Contains("not reported by the importing app")));
        }

        [UnityTest]
        public IEnumerator DestroyingTheComponentRemovesTheCanvas()
        {
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            yield return null;
            var canvas = debug.Panel.gameObject;
            Object.Destroy(debug.gameObject);
            yield return null;
            Assert.IsTrue(canvas == null);
        }

        [UnityTest]
        public IEnumerator RepeatedTogglesKeepOneCanvas()
        {
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            for (int i = 0; i < 4; i++)
            {
                debug.Toggle();
                yield return null;
            }
            Assert.IsNotNull(debug.Panel);
            Assert.IsNotNull(debug.Panel.transform.Find("Panel/Tools").GetComponent<GridLayoutGroup>());
            Assert.AreEqual(1, KhrFind.All<KhrDebugPanel>(true).Length);
            Assert.AreEqual(1, KhrFind.All<Canvas>(true).Count(c => c.name == KhrDebugPanel.CanvasName));
        }

        [UnityTest]
        public IEnumerator AFailedBuildLeavesNoCanvasAndLogsOnce()
        {
            KhrDebugPanel.FailBuildForTests = true;
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("^The semantic Debug panel could not be built"));
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            for (int i = 0; i < 3; i++)
            {
                debug.Toggle();
                yield return null;
            }
            Assert.IsNull(debug.Panel);
            Assert.IsFalse(debug.Shown);
            Assert.AreEqual(0, KhrFind.All<KhrDebugPanel>(true).Length);
            Assert.IsNull(GameObject.Find(KhrDebugPanel.CanvasName));
            Assert.IsNull(GameObject.Find(KhrDebugDraw.LineRootName));
            LogAssert.NoUnexpectedReceived();

            KhrDebugPanel.FailBuildForTests = false;
            debug.Show();
            yield return null;
            Assert.IsNotNull(debug.Panel, "a later Show builds once the cause is gone");
        }

        [UnityTest]
        public IEnumerator CameraSectionListsInvalidHintIndicesAsSpecRows()
        {
            var subject = new GameObject("Subject");
            subject.AddComponent<KhrCharacter>();
            subject.AddComponent<KhrSourceJson>().SetSourceJson(
                "{\"asset\":{\"version\":\"2.0\"},\"extensionsUsed\":[\"KHR_node_camera_hint\"],\"cameras\":[]," +
                "\"nodes\":[{\"name\":\"cam\",\"extensions\":{\"KHR_node_camera_hint\":{\"role\":\"portrait\",\"camera\":4,\"targetNode\":0}}}]}",
                "hints.gltf");
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(subject);
            debug.Panel.SetOpen(DebugTool.CameraHints, true);
            yield return null;
            var texts = Texts(debug);
            Assert.IsTrue(texts.Any(t => t == "hint camera 4 is not a valid index into cameras (0) (CAM:60)"));
            Assert.IsTrue(texts.Any(t => t == "targetNode 0 is the hint's own node. No subject point (CAM:68)"));
            Assert.IsFalse(texts.Any(t => t.StartsWith("Use the file lens")), "no lens to apply");
        }

        [UnityTest]
        public IEnumerator AnInactiveEventSystemIsReusedNotDuplicated()
        {
            int before = KhrFind.All<UnityEngine.EventSystems.EventSystem>(true).Length;
            var existing = new GameObject("AppEventSystem", typeof(UnityEngine.EventSystems.EventSystem));
            existing.SetActive(false);
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            yield return null;
            Assert.AreEqual(before + 1, KhrFind.All<UnityEngine.EventSystems.EventSystem>(true).Length, "only the test's own EventSystem was added");
        }

        [UnityTest]
        public IEnumerator AHiddenPanelDoesNoSectionOrStatusWork()
        {
            var subject = new GameObject("Subject");
            subject.AddComponent<KhrCharacter>();
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(subject);
            yield return null;
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.Greater(debug.Panel.Refreshes, 0, "a shown panel refreshes its sections");
            int builds = debug.Panel.StatusBuilds;
            yield return null;
            yield return null;
            Assert.AreEqual(builds, debug.Panel.StatusBuilds, "the status line is rebuilt only on change");
            debug.ToggleFreeze();
            yield return null;
            Assert.AreEqual(builds + 1, debug.Panel.StatusBuilds);

            debug.ShowFrusta = debug.ShowGaze = debug.ShowRoles = false;
            debug.Hide();
            yield return null;
            int refreshes = debug.Panel.Refreshes;
            builds = debug.Panel.StatusBuilds;
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.AreEqual(refreshes, debug.Panel.Refreshes, "hidden with no overlay: no section refresh");
            Assert.AreEqual(builds, debug.Panel.StatusBuilds);
            Assert.AreEqual(0, debug.Panel.Draw.LinesDrawn);
        }

        [UnityTest]
        public IEnumerator TheLogHookWaitsForTheFirstShow()
        {
            KhrDebugLog.Uninstall();
            Debug.Log("[KHR_character] before");
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            yield return null;
            Assert.IsFalse(KhrDebugLog.Installed);
            debug.Show();
            Assert.IsTrue(KhrDebugLog.Installed);
            Debug.Log("[KHR_character] after");
            Debug.Log("[khr_character] other case");
            Assert.IsFalse(KhrDebugLog.Recent.Contains("[KHR_character] before"));
            Assert.IsTrue(KhrDebugLog.Recent.Contains("[KHR_character] after"));
            Assert.IsFalse(KhrDebugLog.Recent.Contains("[khr_character] other case"), "ordinal prefix match");
        }

        [UnityTest]
        public IEnumerator ChangingSubjectDropsPerSubjectState()
        {
            var a = new GameObject("A");
            a.AddComponent<KhrCharacter>();
            var b = new GameObject("B");
            b.AddComponent<KhrCharacter>();
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(a);
            debug.ShowGaze = debug.ShowFrusta = true;
            yield return null;
            Assert.Greater(debug.Panel.OverlayViewCount, 0, "overlays drew for A");
            debug.SuppressionFocus = 5;
            debug.Panel.SelectSubject(b);
            Assert.AreEqual(0, debug.Panel.OverlayViewCount, "A's overlay views (and their cached GazeSolver) are gone");
            Assert.AreEqual(-1, debug.SuppressionFocus);

            int changes = 0;
            debug.ProjectionChanged += () => changes++;
            debug.AppliedFileProjection = true;
            debug.AppliedFileProjection = true;
            Assert.AreEqual(1, changes, "ProjectionChanged fires once per change");
            var other = new GameObject("SemanticDebug2").AddComponent<KhrCharacterSemanticDebug>();
            Assert.IsFalse(other.AppliedFileProjection, "the applied-projection note belongs to one host");
            Assert.AreEqual(-1, other.SuppressionFocus);
        }

        private static Button ActiveButton(KhrCharacterSemanticDebug debug, string caption) =>
            debug.Panel.GetComponentsInChildren<Button>(false).SingleOrDefault(b => b.GetComponentInChildren<Text>(true).text == caption);

        [UnityTest]
        public IEnumerator TheLensButtonsApplyAFileCameraAndRestoreGivesBackTheOriginalLens()
        {
            var cam = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>();
            cam.orthographic = false;
            cam.fieldOfView = 50f;
            cam.orthographicSize = 3f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 500f;
            var subject = InlineSubject(
                "\"extensionsUsed\":[\"KHR_node_camera_hint\"]," +
                "\"cameras\":[{\"name\":\"cam_portrait\",\"type\":\"perspective\",\"perspective\":{\"yfov\":0.5,\"znear\":0.05,\"zfar\":100}}," +
                "{\"type\":\"orthographic\",\"orthographic\":{\"xmag\":1,\"ymag\":0.97,\"znear\":0.01,\"zfar\":50}}]," +
                "\"nodes\":[{\"name\":\"a\",\"extensions\":{\"KHR_node_camera_hint\":{\"role\":\"portrait\",\"camera\":0}}}," +
                "{\"name\":\"b\",\"extensions\":{\"KHR_node_camera_hint\":{\"role\":\"full_body\",\"camera\":1}}}]");
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            int changes = 0;
            debug.ProjectionChanged += () => changes++;
            debug.Show();
            debug.Panel.SelectSubject(subject);
            debug.Panel.SetOpen(DebugTool.CameraHints, true);
            yield return null;
            Assert.IsNull(ActiveButton(debug, CameraHintAudit.RestoreLensLabel), "nothing to restore yet");
            Assert.IsNull(debug.AppliedFileCamera);

            ActiveButton(debug, "Use the file lens of camera 0 on Main Camera (app action)").onClick.Invoke();
            Assert.IsFalse(cam.orthographic);
            Assert.AreEqual(0.5f * Mathf.Rad2Deg, cam.fieldOfView, 1e-3f);
            Assert.AreEqual(0.05f, cam.nearClipPlane, 1e-5f);
            Assert.AreEqual(100f, cam.farClipPlane, 1e-3f);
            Assert.IsTrue(debug.AppliedFileProjection);
            Assert.AreEqual(0, debug.AppliedFileCamera);
            Assert.AreEqual(1, changes, "one change per apply");
            Assert.IsTrue(Texts(debug).Contains("Main Camera uses the file lens of camera 0 (cam_portrait). This app applied it. " +
                                                "The spec allows this adaptation (CAM:123-132)."));

            ActiveButton(debug, "Use the file lens of camera 1 on Main Camera (app action)").onClick.Invoke();
            Assert.IsTrue(cam.orthographic, "the file lens can switch Main Camera to orthographic");
            Assert.AreEqual(0.97f, cam.orthographicSize, 1e-5f);
            Assert.AreEqual(0.01f, cam.nearClipPlane, 1e-5f);
            Assert.AreEqual(50f, cam.farClipPlane, 1e-3f);
            Assert.AreEqual(1, debug.AppliedFileCamera);
            Assert.AreEqual(2, changes);
            Assert.IsTrue(Texts(debug).Contains("Main Camera uses the file lens of camera 1. This app applied it. " +
                                                "The spec allows this adaptation (CAM:123-132)."));

            var restore = ActiveButton(debug, CameraHintAudit.RestoreLensLabel);
            Assert.IsNotNull(restore, "Restore shows while a file lens is applied");
            restore.onClick.Invoke();
            Assert.IsFalse(cam.orthographic, "the lens saved before the first apply comes back");
            Assert.AreEqual(50f, cam.fieldOfView, 1e-4f);
            Assert.AreEqual(3f, cam.orthographicSize, 1e-5f);
            Assert.AreEqual(0.2f, cam.nearClipPlane, 1e-5f);
            Assert.AreEqual(500f, cam.farClipPlane, 1e-3f);
            Assert.IsFalse(debug.AppliedFileProjection);
            Assert.IsNull(debug.AppliedFileCamera);
            Assert.AreEqual(3, changes);
            Assert.IsTrue(Texts(debug).Any(t => t.Contains("kept its own projection")));
            Assert.IsFalse(restore.gameObject.activeInHierarchy, "nothing left to restore");

            ActiveButton(debug, "Use the file lens of camera 1 on Main Camera (app action)").onClick.Invoke();
            cam.fieldOfView = 70f;
            ActiveButton(debug, CameraHintAudit.RestoreLensLabel).onClick.Invoke();
            Assert.AreEqual(50f, cam.fieldOfView, 1e-4f, "a later apply saves the lens again");
        }

        private static GameObject InlineSubject(string members)
        {
            var subject = new GameObject("Subject");
            subject.AddComponent<KhrCharacter>();
            subject.AddComponent<KhrSourceJson>().SetSourceJson("{\"asset\":{\"version\":\"2.0\"}," + members + "}", "notes.gltf");
            return subject;
        }

        [UnityTest]
        public IEnumerator LookRowsNoteFiltersTheTableToLookEntries()
        {
            var subject = InlineSubject(
                "\"extensions\":{\"KHR_character_expression\":{\"expressions\":[{\"name\":\"lookLeftQQ\"},{\"name\":\"jawOpenZZ\"}]}}");
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.SetAvailability(DebugTool.ExpressionTable, ToolAvailability.Offered, "look rows");
            debug.Show();
            debug.Panel.SelectSubject(subject);
            debug.Panel.SetOpen(DebugTool.ExpressionTable, true);
            yield return null;
            var texts = Texts(debug);
            Assert.IsTrue(texts.Any(t => t.Contains("lookLeftQQ")));
            Assert.IsFalse(texts.Any(t => t.Contains("jawOpenZZ")), "the note starts the filter at 'look'");
        }

        [UnityTest]
        public IEnumerator MarkerNoteShowsTheMarkersWithoutTheGazeAdapter()
        {
            var subject = InlineSubject(
                "\"nodes\":[{\"name\":\"eye_target\",\"extensions\":{\"KHR_node_lookat_target\":{}}}]");
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(subject);
            debug.Panel.SetOpen(DebugTool.Gaze, true);
            yield return null;
            Assert.IsTrue(Texts(debug).Any(t => t.StartsWith("No gaze adapter")), "without the note the adapter part shows");

            debug.SetAvailability(DebugTool.Gaze, ToolAvailability.Offered, "marker");
            debug.Panel.SetOpen(DebugTool.Gaze, false);
            debug.Panel.SetOpen(DebugTool.Gaze, true);
            yield return null;
            var texts = Texts(debug);
            Assert.IsTrue(texts.Any(t => t.Contains("eye_target")));
            Assert.IsFalse(texts.Any(t => t.StartsWith("No gaze adapter")));
        }

        [UnityTest]
        public IEnumerator GlyphCheckRowNeedsTheDebugFlag()
        {
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            yield return null;
            Assert.IsFalse(Texts(debug).Any(t => t.StartsWith("glyph check")));

            var flagged = new GameObject("SemanticDebug2").AddComponent<KhrCharacterSemanticDebug>();
            flagged.ShowGlyphCheck = true;
            flagged.Show();
            yield return null;
            Assert.IsTrue(Texts(flagged).Any(t => t.StartsWith("glyph check")));
        }

        private static string ManyExpressions(int n) =>
            "{\"asset\":{\"version\":\"2.0\"},\"extensionsUsed\":[\"KHR_character\",\"KHR_character_expression\"]," +
            "\"extensions\":{\"KHR_character_expression\":{\"expressions\":[" +
            string.Join(",", Enumerable.Range(0, n).Select(i => $"{{\"name\":\"e{i}\"}}")) + "]}}}";

        private static IEnumerator TableScrollsWithAFixedPool(GameObject subject, int count, string lastName)
        {
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(subject);
            debug.Panel.SetOpen(DebugTool.ExpressionTable, true);
            yield return null;
            var table = debug.Panel.GetComponentsInChildren<ScrollRect>(true).Single(r => r.name == "ExpressionRows");
            var rows = table.content.Cast<Transform>().ToList();
            Assert.LessOrEqual(rows.Count, 40, "at most 40 row objects for any list length");
            Assert.IsTrue(Texts(debug).Any(t => t.StartsWith("[0] ")));
            Assert.IsTrue(Texts(debug).Any(t => t == $"{count} of {count}"));

            table.verticalNormalizedPosition = 0f;
            yield return null;
            yield return null;
            var after = table.content.Cast<Transform>().ToList();
            CollectionAssert.AreEquivalent(rows, after, "scrolling recycles the same row objects");
            var shown = after.Where(t => t.gameObject.activeSelf).SelectMany(t => t.GetComponentsInChildren<Text>()).Select(t => t.text).ToList();
            Assert.IsTrue(shown.Any(t => t == $"[{count - 1}] {lastName}"), "the last entry is reachable");
            Assert.IsFalse(shown.Any(t => t.StartsWith("[0] ")), "the first entry's object was reused");
        }

        [UnityTest]
        public IEnumerator ALongTableScrollsWithPooledRowsAndKeepsItsFilter()
        {
            var subject = new GameObject("Subject");
            subject.AddComponent<KhrCharacter>();
            subject.AddComponent<KhrSourceJson>().SetSourceJson(ManyExpressions(188), "many.gltf");
            yield return TableScrollsWithAFixedPool(subject, 188, "e187");

            var debug = KhrFind.All<KhrCharacterSemanticDebug>().Single();
            var input = debug.Panel.GetComponentsInChildren<InputField>(true).Single(f => f.name == "ExpressionFilter");
            input.text = "e18";
            yield return null;
            var table = debug.Panel.GetComponentsInChildren<ScrollRect>(true).Single(r => r.name == "ExpressionRows");
            Assert.AreEqual(1f, table.verticalNormalizedPosition, 1e-3, "a new filter starts at the top");
            var shown = table.content.Cast<Transform>().Where(t => t.gameObject.activeSelf)
                .SelectMany(t => t.GetComponentsInChildren<Text>()).Select(t => t.text).Where(t => t.StartsWith("[")).ToList();
            var expected = new[] { 18, 180, 181, 182, 183, 184, 185, 186, 187 }.Select(i => $"[{i}] e{i}").ToArray();
            CollectionAssert.AreEquivalent(expected, shown, "the pooled rows show exactly the filtered entries");
            Assert.IsTrue(Texts(debug).Any(t => t == "9 of 188"));
        }

        [UnityTest]
        public IEnumerator PubcharsExpressionsScrollWithAtMostFortyRowObjects()
        {
            string path = SemanticDebugTestData.FixturePath("pubchar");
            if (!File.Exists(path)) Assert.Ignore("pubchar.glb is not in this checkout.");
            var subject = new GameObject("Subject");
            subject.AddComponent<KhrCharacter>();
            var source = subject.AddComponent<KhrSourceJson>();
            source.SetSourceBytes(File.ReadAllBytes(path), "pubchar.glb");
            Assert.AreEqual(188, source.Facts.Expressions.Count);
            yield return TableScrollsWithAFixedPool(subject, 188, source.Facts.Expressions[187].Name);
        }

        [UnityTest]
        public IEnumerator EveryKeyTheStatusLineNamesWorksAndNoOtherIsListed()
        {
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.SetAvailability(DebugTool.SkeletonRoles, ToolAvailability.NotOffered);
            debug.Show();
            yield return null;
            string status = debug.Panel.StatusText;
            StringAssert.DoesNotContain("roles", status, "D6 is not offered here, so L is not listed");
            Assert.IsFalse(debug.HandleKey(debug.RolesKey));
            Assert.IsFalse(debug.ShowRoles);

            var keys = status.Split(new[] { "  ·  " }, System.StringSplitOptions.RemoveEmptyEntries)
                .Select(part => (KeyCode)System.Enum.Parse(typeof(KeyCode), part.Split(' ')[0])).ToList();
            CollectionAssert.AreEquivalent(new[] { debug.FrustaKey, debug.GazeKey, debug.FreezeKey }, keys);
            foreach (var key in keys)
            {
                string before = debug.Panel.StatusText;
                Assert.IsTrue(debug.HandleKey(key), key.ToString());
                yield return null;
                Assert.AreNotEqual(before, debug.Panel.StatusText, key + " changes what the status line says");
            }

            StringAssert.StartsWith(debug.ToggleKey.ToString(), debug.ToggleHint);
            Assert.IsTrue(debug.HandleKey(debug.ToggleKey));
            Assert.IsFalse(debug.Shown, "the title bar's key hides the panel");
        }

        [UnityTest]
        public IEnumerator RebuildingTheToolbarRemovesTheOldButtonsAtOnce()
        {
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            yield return null;
            var tools = debug.Panel.transform.Find("Panel/Tools");
            int offered = tools.childCount;
            debug.SetAvailability(DebugTool.Writers, ToolAvailability.NotOffered);
            Assert.AreEqual(offered - 1, tools.childCount, "the old buttons leave the layout in the same frame");
            Assert.IsTrue(tools.Cast<Transform>().All(t => t.gameObject.activeSelf));
        }

        [UnityTest]
        public IEnumerator AHostAndSubjectInDontDestroyOnLoadWork()
        {
            var subject = new GameObject("DdolSubject");
            subject.AddComponent<KhrCharacter>();
            Object.DontDestroyOnLoad(subject);
            var host = new GameObject("DdolHost");
            Object.DontDestroyOnLoad(host);
            try
            {
                var debug = host.AddComponent<KhrCharacterSemanticDebug>();
                debug.ShowFrusta = true;
                debug.Show();
                Assert.IsNotNull(debug.Panel, "building next to a DontDestroyOnLoad host must not throw");
                Assert.AreEqual(host.scene, debug.Panel.gameObject.scene);
                debug.Panel.SelectSubject(subject);
                yield return null;
                var lines = GameObject.Find(KhrDebugDraw.LineRootName);
                Assert.IsNotNull(lines);
                Assert.AreEqual(host.scene, lines.scene);
            }
            finally
            {
                Object.Destroy(host);
                Object.Destroy(subject);
            }
        }

        [UnityTest]
        public IEnumerator FileStringsRenderAsPlainText()
        {
            var subject = new GameObject("Subject");
            subject.AddComponent<KhrCharacter>();
            subject.AddComponent<KhrSourceJson>().SetSourceJson(
                "{\"asset\":{\"version\":\"2.0\"},\"extensionsUsed\":[\"KHR_character\",\"KHR_character_expression\"]," +
                "\"extensions\":{\"KHR_character_expression\":{\"expressions\":[{\"name\":\"<color=red>evil</color>\",\"animation\":0}]}}}",
                "styled.gltf");
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(subject);
            debug.Panel.SetOpen(DebugTool.ExpressionTable, true);
            yield return null;
            var styled = debug.Panel.GetComponentsInChildren<Text>(true).Where(t => t.text.Contains("<color=red>")).ToList();
            Assert.IsNotEmpty(styled, "the expression name is listed");
            Assert.IsTrue(styled.All(t => !t.supportRichText), "file strings must not be parsed as rich text");
        }

        [Test]
        public void SourceJsonKeepsOnlyTheFileName()
        {
            var go = new GameObject("Subject");
            try
            {
                var source = go.AddComponent<KhrSourceJson>();
                source.SetSourceJson("{\"asset\":{\"version\":\"2.0\"},\"extensionsUsed\":[\"KHR_character\"]}",
                    Path.Combine("some", "folder", "x.gltf"));
                Assert.AreEqual("x.gltf", source.FileName);
                Assert.IsTrue(source.Facts.Designated);
                Assert.AreEqual("x.gltf", source.Facts.FileName);

                source.SetSourceBytes(System.Text.Encoding.ASCII.GetBytes("version https://git-lfs.github.com/spec/v1\n"), "pointer.glb");
                Assert.IsNull(source.Facts, "an LFS pointer is not glTF");

                StringAssert.Contains("no glTF JSON", source.ParseError);

                source.SetSourcePath(Path.Combine(Path.GetTempPath(), "missing-" + System.Guid.NewGuid().ToString("N") + ".glb"));
                Assert.IsNull(source.Facts);
                Assert.AreEqual("the source file is missing", source.ParseError);
                Assert.IsFalse(source.FromMemory);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SourceBytesAreNotHashedDuringLoad()
        {
            var go = new GameObject("Subject");
            try
            {
                var source = go.AddComponent<KhrSourceJson>();
                int before = FileFacts.HashesComputed;
                source.SetSourceBytes(System.Text.Encoding.UTF8.GetBytes("{\"asset\":{\"version\":\"2.0\"}}"), "x.gltf");
                Assert.IsNotNull(source.Facts);
                Assert.AreEqual(before, FileFacts.HashesComputed, "neither the load nor the card hashes the bytes");
                Assert.AreEqual(64, source.Facts.Sha256.Length);
                Assert.AreSame(source.Facts, source.Facts, "cached per subject");
                Assert.AreEqual(before + 1, FileFacts.HashesComputed);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SourcePathIsNeverSerialized()
        {
            var field = typeof(KhrSourceJson).GetField("_path",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            Assert.IsTrue(field.IsNotSerialized);
        }

        [Test]
        public void ReadFailuresShowAReasonRowWithoutThePath()
        {
            var go = new GameObject("Subject");
            var open = FileFacts.OpenRead;
            try
            {
                go.AddComponent<KhrCharacter>();
                var source = go.AddComponent<KhrSourceJson>();
                FileFacts.OpenRead = p => throw new IOException("Access denied: " + p);
                source.SetSourcePath(Path.Combine("private", "folder", "x.glb"));
                var rows = ProvenanceCard.Build(go);
                var file = rows.Where(r => r.Column == CardColumn.File).ToList();
                Assert.AreEqual(1, file.Count);
                Assert.AreEqual(DebugClass.Warning, file[0].Class);
                Assert.AreEqual("source JSON did not parse: the source file could not be read (IOException)", file[0].Text);
                Assert.IsFalse(rows.Any(r => r.Text.Contains("private")));
            }
            finally
            {
                FileFacts.OpenRead = open;
                Object.DestroyImmediate(go);
            }
        }
    }
}
