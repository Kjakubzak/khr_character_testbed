using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Samples.Shared;
using KhrCharacterDebug;
using Samples.Shared.SemanticDebug;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// The sample panels' layout: with the Debug panel shown it takes the right column below Camera, Inspect moves to
    /// the bottom-left corner and back, and no two panels overlap or cover the screen's centre; a long dropdown
    /// caption stops before the arrow.
    /// </summary>
    public class SamplePanelLayoutTests
    {
        private readonly List<Object> _created = new List<Object>();
        private HashSet<EventSystem> _eventSystemsBefore;

        [SetUp]
        public void SetUp()
        {
            SemanticDebugMode.ResetForPlaySession();
            _eventSystemsBefore = new HashSet<EventSystem>(KhrFind.All<EventSystem>(true));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null) Object.Destroy(o);
            _created.Clear();
            foreach (var host in KhrFind.All<SemanticDebugHost>(true)) Object.Destroy(host.gameObject);
            foreach (var panel in KhrFind.All<KhrDebugPanel>(true)) Object.Destroy(panel.gameObject);
            var lines = GameObject.Find(KhrDebugDraw.LineRootName);
            if (lines != null) Object.Destroy(lines);
            foreach (var es in KhrFind.All<EventSystem>(true))
                if (!_eventSystemsBefore.Contains(es)) Object.Destroy(es.gameObject);
            DemoUiBuilder.DebugTint = false;
            DemoShortcuts.ResetHiddenState();
            SemanticDebugMode.ResetForPlaySession();
        }

        // Overlay canvases follow the game view, so the tests turn each canvas into a fixed-size screen.
        private static void AsScreen(RectTransform child, Vector2 size)
        {
            var canvas = child.GetComponentInParent<Canvas>(true).rootCanvas;
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)canvas.transform;
            rt.pivot = Vector2.zero;
            rt.position = Vector3.zero;
            rt.localScale = Vector3.one;
            rt.sizeDelta = size;
        }

        // Measured from the screen's top-left, as in a screenshot.
        private static Rect ScreenRect(RectTransform rt, float screenHeight)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return new Rect(c[0].x, screenHeight - c[1].y, c[2].x - c[0].x, c[1].y - c[0].y);
        }

        private static void AssertRect(Rect expected, Rect actual, string what)
        {
            Assert.AreEqual(expected.x, actual.x, 0.01f, $"{what} x: {actual}");
            Assert.AreEqual(expected.y, actual.y, 0.01f, $"{what} y: {actual}");
            Assert.AreEqual(expected.width, actual.width, 0.01f, $"{what} width: {actual}");
            Assert.AreEqual(expected.height, actual.height, 0.01f, $"{what} height: {actual}");
        }

        [Test]
        public void ALongSampleDropdownCaptionIsClippedBeforeTheArrow()
        {
            var ui = DemoUiBuilder.Create("Panel");
            _created.Add(ui.gameObject);
            const string option = "Procedural figure (built-in, no file) with a long name";
            var dropdown = ui.AddDropdown("Character", new List<string> { option }, null);
            LayoutRebuilder.ForceRebuildLayoutImmediate(ui.Panel);
            Assert.AreEqual(option, dropdown.captionText.text);
            var clip = dropdown.captionText.transform.parent;
            Assert.IsNotNull(clip.GetComponent<RectMask2D>(), "the caption sits in a clipping rect");
            Assert.AreEqual(dropdown.transform, clip.parent);
            var clipCorners = new Vector3[4];
            var arrowCorners = new Vector3[4];
            ((RectTransform)clip).GetWorldCorners(clipCorners);
            ((RectTransform)dropdown.transform.Find("Arrow")).GetWorldCorners(arrowCorners);
            Assert.LessOrEqual(clipCorners[2].x, arrowCorners[0].x, "the clip ends before the arrow starts");
        }

        [Test]
        public void SamplePanelsUseTheSharedShellAndShowFileStringsLiterally()
        {
            var ui = DemoUiBuilder.Create("Panel");
            _created.Add(ui.gameObject);
            Assert.AreEqual(KhrDebugTheme.SortScene, ui.GetComponent<Canvas>().sortingOrder);
            Assert.AreEqual(1f, ui.GetComponent<CanvasScaler>().scaleFactor, "100% by default, no DPI auto-scale");
            Assert.AreSame(ui.TitleBar, ui.Panel.Find("TitleBar"));
            Assert.AreEqual(KhrDebugTheme.TitleBarHeight, ui.TitleBar.GetComponent<LayoutElement>().minHeight);
            var padding = ui.Panel.GetComponent<VerticalLayoutGroup>().padding;
            Assert.AreEqual(new[] { 10, 10, 8, 8 }, new[] { padding.left, padding.right, padding.top, padding.bottom });

            var label = ui.AddLabel("<color=red>evil</color>.glb");
            Assert.IsFalse(label.supportRichText, "a file name renders literally");
            var dropdown = ui.AddDropdown("Character", new List<string> { "<b>bold</b>.glb" }, null);
            foreach (var text in dropdown.GetComponentsInChildren<Text>(true))
                Assert.IsFalse(text.supportRichText, text.name);
        }

        private CameraControlPanel _camera;
        private AssetInspectionPanel _inspect;
        private DemoUiBuilder _scene;
        private SemanticDebugHost _host;

        // The Camera, Inspect and scene panels as a sample scene builds them, on a screen of the given size.
        private IEnumerator BuildPanels(Vector2 size)
        {
            var rig = new GameObject("Main Camera", typeof(Camera), typeof(OrbitCameraRig)) { tag = "MainCamera" };
            _created.Add(rig);
            _camera = new GameObject("CameraControl").AddComponent<CameraControlPanel>();
            _created.Add(_camera.gameObject);
            _inspect = new GameObject("AssetInspection").AddComponent<AssetInspectionPanel>();
            _created.Add(_inspect.gameObject);
            _scene = DemoUiBuilder.Create("Scene");
            _created.Add(_scene.gameObject);
            _host = SemanticDebugInstaller.EnsureHost(SceneManager.GetActiveScene());
            yield return null;
            Assert.IsNotNull(_camera.Panel, "Camera.main is the test rig, so the Camera panel is built");
            Assert.IsNotNull(_inspect.Panel);
            _created.Add(_camera.Panel.root.gameObject);
            _created.Add(_inspect.Panel.root.gameObject);
            Resize(size);
            yield return null;
        }

        private void Resize(Vector2 size)
        {
            foreach (var panel in new[] { _scene.Panel, _camera.Panel, _inspect.Panel }) AsScreen(panel, size);
            if (_host.Panel != null) AsScreen(_host.Panel.PanelRect, size);
        }

        private Dictionary<string, Rect> Rects(float h) => new Dictionary<string, Rect>
        {
            { "Scene", ScreenRect(_scene.Panel, h) },
            { "Camera", ScreenRect(_camera.Panel, h) },
            { "Debug", ScreenRect(_host.Panel.PanelRect, h) },
            { "Inspect", ScreenRect(_inspect.Panel, h) },
        };

        private static void AssertNoOverlap(Dictionary<string, Rect> rects, float w, float h)
        {
            var screen = new Rect(0f, 0f, w, h);
            foreach (var a in rects)
            {
                Assert.Greater(a.Value.height, 0f, a.Key);
                Assert.IsTrue(screen.Contains(a.Value.min) && screen.Contains(a.Value.max), $"{a.Key} is on screen: {a.Value}");
                foreach (var b in rects)
                    if (string.CompareOrdinal(a.Key, b.Key) < 0)
                        Assert.IsFalse(a.Value.Overlaps(b.Value), $"{a.Key} {a.Value} overlaps {b.Key} {b.Value}");
            }
        }

        // Debug below Camera, Inspect bottom-left and shortened to fit below the 480 px scene panel, the centre free.
        private void AssertDockedBelowCamera(float w, float h)
        {
            var rects = Rects(h);
            AssertRect(new Rect(w - 490f, 490f, 480f, h - 500f), rects["Debug"], "Debug below Camera");
            float inspectHeight = Mathf.Min(420f, h - 510f);
            AssertRect(new Rect(10f, h - 10f - inspectHeight, 320f, inspectHeight), rects["Inspect"], "Inspect bottom-left");
            AssertNoOverlap(rects, w, h);
            var centre = new Rect(w / 2f - 200f, 0f, 400f, h);
            foreach (var r in rects) Assert.IsFalse(r.Value.Overlaps(centre), $"{r.Key} keeps off the centre: {r.Value}");
        }

        private static Rect InspectHome(float w, float h) => new Rect(w - 330f, h - 430f, 320f, 420f);

        [UnityTest]
        public IEnumerator PanelsDoNotOverlapAt1920x1080() => PanelsDoNotOverlap(1920f, 1080f);

        [UnityTest]
        public IEnumerator PanelsDoNotOverlapAt1588x1304() => PanelsDoNotOverlap(1588f, 1304f);

        [UnityTest]
        public IEnumerator PanelsDoNotOverlapAt1440x900() => PanelsDoNotOverlap(1440f, 900f);

        private IEnumerator PanelsDoNotOverlap(float w, float h)
        {
            yield return BuildPanels(new Vector2(w, h));
            Assert.IsNull(_host.Panel, "Debug mode is off");
            AssertRect(InspectHome(w, h), ScreenRect(_inspect.Panel, h), "Inspect with Debug off");

            _host.HandleTab();
            Resize(new Vector2(w, h));
            yield return null;
            AssertDockedBelowCamera(w, h);

            _host.HandleTab();
            yield return null;
            AssertRect(InspectHome(w, h), ScreenRect(_inspect.Panel, h), "Inspect back in its corner once the Debug panel hides");
        }

        [UnityTest]
        public IEnumerator TheDebugPanelDocksAgainWhenTheScreenChanges()
        {
            yield return BuildPanels(new Vector2(1920f, 1080f));
            _host.HandleTab();
            Resize(new Vector2(1920f, 1080f));
            yield return null;
            AssertDockedBelowCamera(1920f, 1080f);

            Resize(new Vector2(1920f, 720f));
            yield return null;
            var rects = Rects(720f);
            AssertRect(new Rect(1120f, 10f, 480f, 700f), rects["Debug"], "too short below Camera: the whole height beside it");
            AssertRect(new Rect(10f, 500f, 320f, 210f), rects["Inspect"], "Inspect shortened below the scene panel");
            AssertNoOverlap(rects, 1920f, 720f);

            Resize(new Vector2(1920f, 1080f));
            yield return null;
            AssertDockedBelowCamera(1920f, 1080f);
        }

        [UnityTest]
        public IEnumerator TheFirstTabWhileHHidesAllStillDocksBelowCamera()
        {
            yield return BuildPanels(new Vector2(1920f, 1080f));
            var shortcuts = new GameObject("Shortcuts").AddComponent<DemoShortcuts>();
            _created.Add(shortcuts.gameObject);
            shortcuts.ToggleHideAllUi();
            yield return null;

            _host.HandleTab();
            Resize(new Vector2(1920f, 1080f));
            yield return null;
            Assert.AreEqual(0f, _host.Panel.Group.alpha, "hidden with the rest of the UI");

            shortcuts.ToggleHideAllUi();
            yield return null;
            Assert.AreEqual(1f, _host.Panel.Group.alpha);
            AssertDockedBelowCamera(1920f, 1080f);
        }
    }
}
