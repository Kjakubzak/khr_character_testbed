using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityGLTF.KhrCharacter;
using KhrCharacterDebug;
using Samples.Shared;
using Samples.Shared.SemanticDebug;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// U13 in the demo scenes: the host frames the character into the layout's framing rect, Tab only eases the view
    /// offset, the Look-at overlay's points join the fit after G, the file lens turns the offset off, and the POLICY
    /// note states the offset. Camera-hint views are exempt (the rig is off), so each test starts in free look.
    /// </summary>
    public class ViewFramingSceneTests
    {
        private Scene _loaded;
        private SemanticDebugHost _host;
        private OrbitCameraRig _rig;
        private HashSet<UnityEngine.EventSystems.EventSystem> _eventSystemsBefore;

        [SetUp]
        public void SetUp()
        {
            SemanticDebugMode.ResetForPlaySession();
            DemoShortcuts.ResetHiddenState();
            SemanticDebugHost.MoreOpen = false;
            _eventSystemsBefore = new HashSet<UnityEngine.EventSystems.EventSystem>(KhrFind.All<UnityEngine.EventSystems.EventSystem>(true));
        }

        [TearDown]
        public void DestroyDebugObjects()
        {
            SemanticDebugHost.MoreOpen = false;
            foreach (var panel in KhrFind.All<KhrDebugPanel>(true)) Object.Destroy(panel.gameObject);
            var lines = GameObject.Find(KhrDebugDraw.LineRootName);
            if (lines != null) Object.Destroy(lines);
            foreach (var es in KhrFind.All<UnityEngine.EventSystems.EventSystem>(true))
                if (!_eventSystemsBefore.Contains(es)) Object.Destroy(es.gameObject);
        }

        [UnityTearDown]
        public IEnumerator UnloadScene()
        {
            SemanticDebugMode.ResetForPlaySession();
            DemoShortcuts.ResetHiddenState();
            DemoUiBuilder.DebugTint = false;
            if (_loaded.IsValid() && _loaded.isLoaded) yield return SceneManager.UnloadSceneAsync(_loaded);
            _loaded = default;
            yield return null;
        }

        private T InScene<T>() where T : Component
        {
            foreach (var root in _loaded.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }
            return null;
        }

        // Loads a demo scene, waits for its gaze adapter (the character has loaded), and leaves the camera in free look.
        private IEnumerator Load(string scene)
        {
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Additive);
            _loaded = SceneManager.GetSceneByName(scene);
            Assert.IsTrue(_loaded.IsValid() && _loaded.isLoaded, $"{scene} should be in Build Settings");
            _host = SemanticDebugInstaller.EnsureHost(_loaded);
            _rig = InScene<OrbitCameraRig>();
            Assert.IsNotNull(_rig, $"{scene} has an orbit camera");
            float end = Time.realtimeSinceStartup + 60f;
            while (InScene<GazeSolver>() == null && Time.realtimeSinceStartup < end) yield return null;
            if (InScene<GazeSolver>() == null) Assert.Ignore($"{scene}: no gaze adapter (the character has no expressions here).");
            Assert.IsTrue(DemoUiBuilder.Live.Any(b => b.gameObject.scene == _loaded), $"{scene}'s panels are in {scene}, where its host docks them");
            FixScreen();
            _rig.enabled = true;
            yield return Settle();
        }

        private static readonly Vector2 ScreenSize = new Vector2(1920f, 1080f);

        // Overlay canvases follow the game view (640x480 in a batch run), so every canvas the host measures becomes a
        // fixed screen, small and far below the floor so that it stays out of the shot.
        private void FixScreen()
        {
            var canvases = DemoUiBuilder.Live.Where(b => b.gameObject.scene == _loaded).Select(b => b.transform).ToList();
            if (_host.Panel != null) canvases.Add(_host.Panel.transform);
            foreach (var t in canvases)
            {
                var canvas = t.GetComponentInParent<Canvas>(true).rootCanvas;
                if (canvas.renderMode == RenderMode.WorldSpace) continue;
                canvas.renderMode = RenderMode.WorldSpace;
                var rt = (RectTransform)canvas.transform;
                rt.pivot = Vector2.zero;
                rt.position = new Vector3(0f, -1000f, 0f);
                rt.localScale = Vector3.one * 1e-4f;
                rt.sizeDelta = ScreenSize;
            }
        }

        // Tab, then the Debug panel's canvas (built by the first Tab) gets the same fixed screen.
        private void Tab()
        {
            _host.HandleTab();
            FixScreen();
        }

        // GazeAndCamera has two subjects, and the Debug panel lists SC-Body.glb before the face. The Look-at overlay
        // and the note follow the gaze adapter of the subject, so pick the face as a user would.
        private void SelectGazeSubject()
        {
            var subject = InScene<GazeSolver>().GetComponentInParent<KhrCharacter>();
            if (subject != null) _host.Panel.SelectSubject(subject.gameObject);
        }

        // Longer than the 0.2 s offset ease.
        private static IEnumerator Settle()
        {
            float end = Time.unscaledTime + 0.4f;
            while (Time.unscaledTime < end) yield return null;
            yield return null;
        }

        private Camera Cam => _rig.GetComponent<Camera>();

        private PanelRegions Regions()
        {
            Assert.IsTrue(_host.Regions.HasValue, "the host solved the layout");
            Assert.AreEqual(ScreenSize, _host.Regions.Value.Screen.size, "on the fixed screen");
            return _host.Regions.Value;
        }

        private Rect SolvedViewport(bool fileLens = false) => FramingMath.Viewport(Regions(), fileLens);

        private void AssertInsideFraming(Vector3 world, string what)
        {
            var cam = Cam;
            var p = cam.WorldToViewportPoint(world);
            var v = _rig.FramingViewport;
            Assert.Greater(p.z, 0f, $"{what}: in front of Main Camera");
            Assert.GreaterOrEqual(p.x * cam.pixelWidth, v.xMin * cam.pixelWidth - 1f, $"{what}: not under the scene panel");
            Assert.LessOrEqual(p.x * cam.pixelWidth, v.xMax * cam.pixelWidth + 1f, $"{what}: not under the Debug panel");
            Assert.LessOrEqual(p.y * cam.pixelHeight, v.yMax * cam.pixelHeight + 1f, $"{what}: not under the View bar");
            Assert.GreaterOrEqual(p.y * cam.pixelHeight, v.yMin * cam.pixelHeight - 1f, $"{what}: not under the credit strip");
        }

        private static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
        }

        // G, unless the scene opened its Look-at tab already (GazeAndCamera's primary tool turns the overlay on).
        private static IEnumerator TurnLookAtOn(KhrCharacterSemanticDebug core)
        {
            if (!core.ShowGaze) Assert.IsTrue(core.HandleKey(core.GazeKey));
            Assert.IsTrue(core.ShowGaze);
            yield return Settle();
        }

        [UnityTest]
        public IEnumerator TabEasesTheOffsetAndKeepsTheOrbit()
        {
            yield return Load("CharacterShowcase");
            var pivot = _rig.Pivot;
            float distance = _rig.Distance, yaw = _rig.Yaw, pitch = _rig.Pitch, fov = _rig.Fov;

            Tab();
            yield return Settle();
            Assert.AreEqual(SolvedViewport(), _rig.FramingViewport, "the framing rect of the open Debug panel");
            Assert.AreEqual(_rig.ViewOffsetTarget, _rig.ViewOffset);
            Assert.AreEqual(pivot, _rig.Pivot, "Tab does not re-frame");
            Assert.AreEqual(distance, _rig.Distance);
            Assert.AreEqual(yaw, _rig.Yaw);
            Assert.AreEqual(pitch, _rig.Pitch);
            Assert.AreEqual(fov, _rig.Fov);
            var p = Cam.WorldToViewportPoint(_rig.Pivot);
            Assert.AreEqual(_rig.FramingViewport.center.x * Cam.pixelWidth, p.x * Cam.pixelWidth, 1f);
            Assert.AreEqual(_rig.FramingViewport.center.y * Cam.pixelHeight, p.y * Cam.pixelHeight, 1f);
            Assert.Less(p.x, 0.5f, "left of the screen centre, away from the Debug panel");
        }

        [UnityTest]
        public IEnumerator TheFramedCharacterIsNotUnderAPanelOrTheViewBar([Values(false, true)] bool moreOpen)
        {
            yield return Load("CharacterShowcase");
            SemanticDebugHost.MoreOpen = moreOpen;
            Tab();
            yield return Settle();
            if (moreOpen)
            {
                var regions = Regions();
                Assert.AreEqual(regions.More.yMax + PanelLayout.Margin, regions.Framing.y, 0.01f, "the More block has no exemption");
            }
            Assert.AreEqual(SolvedViewport(), _rig.FramingViewport);

            _rig.SetFraming(false);
            yield return null;
            var hub = InScene<KhrCharacter>();
            Assert.IsTrue(SceneBoundsUtil.TryAggregate(hub.gameObject, out var bounds));
            foreach (var corner in Corners(bounds)) AssertInsideFraming(corner, $"character corner {corner}");
        }

        [UnityTest]
        public IEnumerator GFramesTheGazeTargetAndTheLookAtMarkers([Values("CharacterShowcase", "GazeAndCamera")] string scene)
        {
            yield return Load(scene);
            Tab();
            SelectGazeSubject();
            yield return Settle();
            var core = _host.Core;
            yield return TurnLookAtOn(core);

            var points = new List<Vector3>();
            core.OverlayPoints(DebugTool.Gaze, points);
            Assert.Greater(points.Count, 0, "the gaze target is a scene object here");
            Assert.AreEqual(points.Count, _rig.ExtraFramePoints.Count, "the host passes the overlay points to the rig");
            foreach (var point in points) AssertInsideFraming(point, $"look-at point {point}");
            float withPoints = _rig.Distance;

            _host.Panel.SetOpen(DebugTool.Gaze, true);
            yield return null;
            var pivot = _rig.Pivot;
            Tab();
            yield return Settle();
            Assert.AreEqual(pivot, _rig.Pivot, "Tab on the Look-at tab does not re-frame");
            Assert.AreEqual(withPoints, _rig.Distance);
            Tab();
            yield return Settle();
            Assert.AreEqual(pivot, _rig.Pivot);
            Assert.AreEqual(withPoints, _rig.Distance);

            core.ToggleGaze();
            yield return null;
            Assert.AreEqual(0, _rig.ExtraFramePoints.Count, "turning the overlay off clears the points");
            Assert.AreEqual(withPoints, _rig.Distance, "and does not re-frame");
            _rig.ResetView();
            Assert.Less(_rig.Distance, withPoints, "the next Reset frames the character only");
        }

        [UnityTest]
        public IEnumerator InCameraModeTheCameraIsNotAFitPointAndTheNoteNamesTheGaze()
        {
            yield return Load("GazeAndCamera");
            var gaze = InScene<GazeSolver>();
            gaze.Mode = GazeSolver.LookAtMode.Camera;
            gaze.TargetCamera = null;
            Tab();
            SelectGazeSubject();
            yield return Settle();
            var core = _host.Core;
            yield return TurnLookAtOn(core);

            var points = new List<Vector3>();
            core.OverlayPoints(DebugTool.Gaze, points);
            var camera = Cam.transform.position;
            Assert.IsFalse(points.Any(p => (p - camera).sqrMagnitude < 1e-6f), "the camera is not a fit point");
            Assert.IsFalse(_rig.ExtraFramePoints.Any(p => (p - camera).sqrMagnitude < 1e-6f));
            StringAssert.StartsWith("This app moves Main Camera ", core.HostViewNote);
            StringAssert.EndsWith(" The gaze target moves with the camera.", core.HostViewNote);
        }

        [UnityTest]
        public IEnumerator InCharacterShowcaseTheNoteHasNoGazeSentence()
        {
            yield return Load("CharacterShowcase");
            Assert.AreEqual(GazeSolver.LookAtMode.CustomTarget, InScene<GazeSolver>().Mode);
            Tab();
            yield return Settle();
            StringAssert.StartsWith("This app moves Main Camera ", _host.Core.HostViewNote);
            StringAssert.EndsWith(" m to keep the character clear of the panels.", _host.Core.HostViewNote);
        }

        [UnityTest]
        public IEnumerator TheFileLensTurnsTheOffsetOffUntilItIsCleared()
        {
            yield return Load("CharacterShowcase");
            Tab();
            yield return Settle();
            Assert.AreNotEqual(Vector2.zero, _rig.ViewOffset);

            SetFileLens(_host.Core, true);
            yield return Settle();
            Assert.AreEqual(FramingMath.FullScreen, _rig.FramingViewport, "the framing rect is not used with the file lens");
            Assert.AreEqual(Vector2.zero, _rig.ViewOffset);
            Assert.AreEqual("Framing offset is off while Main Camera uses the file lens.", _host.Core.HostViewNote);

            SetFileLens(_host.Core, false);
            yield return Settle();
            Assert.AreEqual(SolvedViewport(), _rig.FramingViewport);
            Assert.AreNotEqual(Vector2.zero, _rig.ViewOffset, "the offset comes back");
        }

        // The Camera hints card's lens button sets this; "Restore lens" (U5) clears it.
        private static void SetFileLens(KhrCharacterSemanticDebug core, bool applied) =>
            typeof(KhrCharacterSemanticDebug).GetProperty(nameof(KhrCharacterSemanticDebug.AppliedFileProjection)).SetValue(core, applied);
    }
}
