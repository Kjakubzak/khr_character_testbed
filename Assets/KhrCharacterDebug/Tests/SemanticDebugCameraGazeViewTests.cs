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
    /// <summary>U-D4 and U-D5 views on characters imported straight through UnityGLTF in a bare scene.</summary>
    public class SemanticDebugCameraGazeViewTests
    {
        private Scene _scene;
        private Scene _previous;
        private HashSet<UnityEngine.EventSystems.EventSystem> _eventSystemsBefore;
        private readonly List<(KhrCharacterImportPlugin Plugin, bool Enabled, bool Controller)> _saved =
            new List<(KhrCharacterImportPlugin, bool, bool)>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _eventSystemsBefore = SemanticDebugTestCleanup.EventSystems();
            _previous = SceneManager.GetActiveScene();
            _scene = SceneManager.CreateScene("KhrDebugCam" + System.Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(_scene);
            foreach (var plugin in GLTFSettings.GetOrCreateSettings().ImportPlugins)
                if (plugin is KhrCharacterImportPlugin character)
                {
                    _saved.Add((character, character.Enabled, character.CreateExpressionController));
                    character.Enabled = true;
                    character.CreateExpressionController = true;
                }
            var cam = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" };
            cam.transform.position = new Vector3(0f, 1.2f, 3f);
            cam.transform.LookAt(new Vector3(0f, 1f, 0f));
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
            foreach (var (plugin, enabled, controller) in _saved)
            {
                plugin.Enabled = enabled;
                plugin.CreateExpressionController = controller;
            }
            _saved.Clear();
            SemanticDebugTestCleanup.DestroyDebugObjects(_eventSystemsBefore);
        }

        private static IEnumerator Import(string name, List<GameObject> result)
        {
            string path = SemanticDebugTestData.FixturePath(name);
            if (!File.Exists(path)) Assert.Ignore($"{name}.glb is not in this checkout.");
            var bytes = File.ReadAllBytes(path);
            var host = new GameObject("ImportHost");
            var importer = new GLTFSceneImporter(new MemoryStream(bytes), new ImportOptions { AsyncCoroutineHelper = host.AddComponent<AsyncCoroutineHelper>() });
            var task = importer.LoadSceneAsync();
            float deadline = Time.realtimeSinceStartup + 30f;
            while (!task.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            if (task.Exception != null) throw task.Exception;
            var root = importer.LastLoadedScene;
            root.AddComponent<KhrSourceJson>().SetSourceBytes(bytes, name + ".glb");
            result.Add(root);
            importer.Dispose();
            Object.Destroy(host);
        }

        private static List<string> Texts(KhrCharacterSemanticDebug debug) =>
            debug.Panel.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList();

        [UnityTest]
        public IEnumerator CameraHintsShowTheAuditAndDrawFrusta()
        {
            var imported = new List<GameObject>();
            yield return Import("SC-Body", imported);
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(imported[0]);
            debug.Panel.SetOpen(DebugTool.CameraHints, true);
            yield return null;
            yield return null;

            var texts = Texts(debug);
            Assert.IsTrue(texts.Any(t => t.Contains("Portrait") && t.Contains("portrait")), "display name and role from the file");
            Assert.IsTrue(texts.Any(t => t.StartsWith("file has no camera")));
            Assert.IsTrue(texts.Any(t => t.Contains("It does not orient the camera")));
            Assert.IsTrue(texts.Any(t => t.Contains("kept its own projection")));
            Assert.IsTrue(debug.ShowFrusta, "opening the tool turns its overlay on");
            Assert.Greater(debug.Panel.Draw.LinesDrawn, 0, "hint ray and subject line");
            Assert.IsTrue(texts.Any(t => t.Contains("the view shows this camera, so its frustum is not drawn")),
                "the camera the view looks through gets no frustum, which would only outline the screen");

            debug.ToggleFrusta();
            yield return null;
            Assert.AreEqual(0, debug.Panel.Draw.LinesDrawn);
        }

        [UnityTest]
        public IEnumerator LookAtMarkersArePassivePoints()
        {
            var imported = new List<GameObject>();
            yield return Import("SC-LookAt", imported);
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(imported[0]);
            debug.Panel.SetOpen(DebugTool.Gaze, true);
            yield return null;
            yield return null;
            var texts = Texts(debug);
            Assert.IsTrue(texts.Any(t => t.Contains("FocusTarget")));
            Assert.IsTrue(texts.Any(t => t.Contains("does not move the eyes or the head (LA:25)")));
            Assert.IsTrue(texts.Any(t => t.StartsWith("No gaze adapter")));
            Assert.Greater(debug.Panel.Draw.LinesDrawn, 0, "marker circles");
        }

        [UnityTest]
        public IEnumerator GazeWiringResolvesTheAdapterNames()
        {
            var imported = new List<GameObject>();
            yield return Import("SC-FacePlus", imported);
            var hub = imported[0].GetComponent<KhrCharacter>();
            var gaze = imported[0].AddComponent<GazeSolver>();
            gaze.Bind(hub.Expressions, hub.Skeleton);
            var target = new GameObject("GazeTarget");
            target.transform.position = imported[0].transform.position + new Vector3(2f, 0f, 2f);
            gaze.Mode = GazeSolver.LookAtMode.CustomTarget;
            gaze.Target = target.transform;

            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(imported[0]);
            debug.Panel.SetOpen(DebugTool.Gaze, true);
            yield return new WaitForSeconds(0.3f);
            var texts = Texts(debug);
            Assert.IsTrue(texts.Any(t => t.Contains("GazeSolver") && t.Contains("not spec")));
            Assert.IsTrue(texts.Any(t => t.StartsWith("lookLeft -> [2]")));
            Assert.IsTrue(texts.Any(t => t.StartsWith("lookRight -> [3]")));
            Assert.IsTrue(texts.Any(t => t.Contains("yaw")));
        }
        private const string MovesNote = "This app moves Main Camera 0.21 m to keep the character clear of the panels.";

        private static Text RowWith(KhrCharacterSemanticDebug debug, string text) =>
            debug.Panel.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.text == text);

        [UnityTest]
        public IEnumerator TheHostViewNoteIsAPolicyRowOnCameraHints()
        {
            var imported = new List<GameObject>();
            yield return Import("SC-Body", imported);
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.HostViewNote = MovesNote;
            debug.Show();
            debug.Panel.SelectSubject(imported[0]);
            debug.Panel.SetOpen(DebugTool.CameraHints, true);
            yield return null;
            var row = RowWith(debug, MovesNote);
            Assert.IsNotNull(row, "the host note shows on the Camera hints card");
            Assert.IsTrue(row.gameObject.activeInHierarchy);
            Assert.AreEqual(SemanticDebugStyle.TextColor(DebugClass.Policy), row.color, "a POLICY row, never file data");

            debug.HostViewNote = string.Empty;
            yield return new WaitForSeconds(1.2f);
            Assert.IsFalse(row.gameObject.activeInHierarchy, "an empty note hides the row");
        }

        [UnityTest]
        public IEnumerator TheHostViewNoteShowsOnLookAtOnlyInCameraMode()
        {
            var imported = new List<GameObject>();
            yield return Import("SC-FacePlus", imported);
            var hub = imported[0].GetComponent<KhrCharacter>();
            var gaze = imported[0].AddComponent<GazeSolver>();
            gaze.Bind(hub.Expressions, hub.Skeleton);
            gaze.Mode = GazeSolver.LookAtMode.Camera;

            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.HostViewNote = MovesNote;
            debug.Show();
            debug.Panel.SelectSubject(imported[0]);
            debug.Panel.SetOpen(DebugTool.Gaze, true);
            yield return null;
            var row = RowWith(debug, MovesNote);
            Assert.IsNotNull(row, "Camera mode: the camera the offset moves is the gaze target");
            Assert.IsTrue(row.gameObject.activeInHierarchy);

            var target = new GameObject("GazeTarget");
            gaze.Target = target.transform;
            gaze.Mode = GazeSolver.LookAtMode.CustomTarget;
            yield return new WaitForSeconds(1.2f);
            Assert.IsFalse(row.gameObject.activeInHierarchy, "another mode: the offset does not move the gaze target");
        }

        [UnityTest]
        public IEnumerator TheLookAtOverlayPointsAreTheMarkers()
        {
            var imported = new List<GameObject>();
            yield return Import("SC-LookAt", imported);
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            var points = new List<Vector3>();
            debug.OverlayPoints(DebugTool.Gaze, points);
            Assert.AreEqual(0, points.Count, "nothing is drawn before the panel exists");

            debug.Show();
            debug.Panel.SelectSubject(imported[0]);
            debug.Panel.SetOpen(DebugTool.Gaze, true);
            yield return null;
            Assert.IsTrue(debug.OverlayDrawn(DebugTool.Gaze));
            debug.OverlayPoints(DebugTool.Gaze, points);
            var set = imported[0].GetComponentInChildren<LookAtTargetSet>(true);
            Assert.Greater(set.Targets.Count, 0);
            Assert.AreEqual(set.Targets.Count, points.Count, "one point per drawn marker");
            Assert.IsTrue(LookAtTargetSet.TryGetTargetPoint(set.Targets[0], out var first));
            Assert.AreEqual(first, points[0]);

            debug.HiddenByHost = true;
            Assert.IsFalse(debug.OverlayDrawn(DebugTool.Gaze), "H hides the overlay");
            debug.OverlayPoints(DebugTool.Gaze, points);
            Assert.AreEqual(0, points.Count);
            debug.HiddenByHost = false;

            debug.ToggleGaze();
            Assert.IsFalse(debug.OverlayDrawn(DebugTool.Gaze));
            debug.OverlayPoints(DebugTool.Gaze, points);
            Assert.AreEqual(0, points.Count, "the overlay is off");
        }

        [UnityTest]
        public IEnumerator TheGazeTargetIsAnOverlayPointUnlessItIsTheCamera()
        {
            var imported = new List<GameObject>();
            yield return Import("SC-FacePlus", imported);
            var hub = imported[0].GetComponent<KhrCharacter>();
            var gaze = imported[0].AddComponent<GazeSolver>();
            gaze.Bind(hub.Expressions, hub.Skeleton);
            var target = new GameObject("GazeTarget");
            target.transform.position = new Vector3(0.4f, 1.7f, 2f);
            gaze.Target = target.transform;
            gaze.Mode = GazeSolver.LookAtMode.CustomTarget;

            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(imported[0]);
            debug.Panel.SetOpen(DebugTool.Gaze, true);
            yield return null;
            var points = new List<Vector3>();
            debug.OverlayPoints(DebugTool.Gaze, points);
            Assert.Contains(target.transform.position, points, "a scene-object gaze target is drawn, so it is a fit point");

            gaze.Mode = GazeSolver.LookAtMode.Camera;
            debug.OverlayPoints(DebugTool.Gaze, points);
            Assert.IsFalse(points.Contains(Camera.main.transform.position), "in Camera mode the target is the camera itself");
            Assert.IsFalse(points.Contains(target.transform.position));

            gaze.Mode = GazeSolver.LookAtMode.CustomTarget;
            debug.SetAvailability(DebugTool.Gaze, ToolAvailability.Offered, GazeView.MarkerOnlyNote);
            debug.OverlayPoints(DebugTool.Gaze, points);
            Assert.IsFalse(points.Contains(target.transform.position), "the marker-only scene draws no gaze target");
        }
    }
}
