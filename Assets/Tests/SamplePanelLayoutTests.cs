using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    /// The sample panels on the layout solver's regions: the scene panel fits its content at the top of the left
    /// column, Inspect sits at its bottom, the Camera panel at the top-right of the free centre, and the Debug panel
    /// takes the whole right column. No two panels overlap, and only the Camera panel enters the View bar region
    /// until the View bar replaces it. A long dropdown caption stops before the arrow.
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
            // The host measures the first panel in its scene, so a panel left here by another test would set the screen.
            var active = SceneManager.GetActiveScene();
            foreach (var builder in DemoUiBuilder.Live.ToList())
                if (builder.gameObject.scene == active) Object.DestroyImmediate(builder.gameObject);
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
            UiScale.ResetForPlaySession();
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

        [UnityTest]
        public IEnumerator APanelLivesAndUnloadsWithItsOwnersScene()
        {
            var scene = SceneManager.CreateScene("PanelOwnerScene");
            var owner = new GameObject("Owner");
            SceneManager.MoveGameObjectToScene(owner, scene);
            var owned = DemoUiBuilder.Create("Owned", default, owner.transform);
            var loose = DemoUiBuilder.Create("Loose");
            _created.Add(loose.gameObject);
            bool checkedScenes = false;
            try
            {
                Assert.AreEqual(scene, owned.gameObject.scene, "an additively loaded scene's panel is in that scene");
                Assert.AreEqual(SceneManager.GetActiveScene(), loose.gameObject.scene, "without an owner: the active scene");
                checkedScenes = true;
            }
            finally
            {
                if (!checkedScenes) SceneManager.UnloadSceneAsync(scene);
            }
            yield return SceneManager.UnloadSceneAsync(scene);
            Assert.IsTrue(owned == null, "the panel unloads with its owner's scene");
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
            yield return Frames();
        }

        // One frame docks; the next one fits the scene panel to the content height its layout measured.
        private static IEnumerator Frames()
        {
            yield return null;
            yield return null;
        }

        private void Resize(Vector2 size)
        {
            foreach (var panel in new[] { _scene.Panel, _camera.Panel, _inspect.Panel }) AsScreen(panel, size);
            if (_host.Panel != null) AsScreen(_host.Panel.PanelRect, size);
        }

        private Dictionary<string, Rect> Rects(float h)
        {
            var rects = new Dictionary<string, Rect>
            {
                { "Scene", ScreenRect(_scene.Panel, h) },
                { "Camera", ScreenRect(_camera.Panel, h) },
                { "Inspect", ScreenRect(_inspect.Panel, h) },
            };
            if (_host.Panel != null && _host.Core.Shown) rects["Debug"] = ScreenRect(_host.Panel.PanelRect, h);
            return rects;
        }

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

        // Every panel where the solver's regions put it, and the View bar region free of all but the Camera panel.
        private void AssertOnTheRegions(float w, float h, bool debugOpen)
        {
            var r = PanelLayout.Solve(w, h, debugOpen);
            var rects = Rects(h);
            var column = SemanticDebugHost.SceneColumn(r, AssetInspectionPanel.InterimHeight(h));
            var scene = rects["Scene"];
            AssertRect(new Rect(column.x, column.y, column.width, scene.height), scene, "scene panel at the top of the left column");
            Assert.AreEqual(Mathf.Min(_scene.PreferredHeight, column.height), scene.height, 1f, "the scene panel fits its content");
            AssertRect(AssetInspectionPanel.InterimRect(r), rects["Inspect"], "Inspect at the bottom of the left column");
            var camera = CameraControlPanel.InterimRect(r);
            AssertRect(new Rect(camera.x, camera.y, camera.width, rects["Camera"].height), rects["Camera"], "Camera at the top-right of the free centre");
            Assert.LessOrEqual(rects["Camera"].height, camera.height + 0.01f);
            if (debugOpen) AssertRect(r.Right, rects["Debug"], "Debug in the whole right column");
            else Assert.IsFalse(rects.ContainsKey("Debug"));
            AssertNoOverlap(rects, w, h);
            foreach (var rect in rects)
                if (rect.Key != "Camera") Assert.IsFalse(rect.Value.Overlaps(r.ViewBar), $"{rect.Key} keeps off the View bar region: {rect.Value}");
        }

        [UnityTest]
        public IEnumerator PanelsFollowTheSolverAt1920x1080() => PanelsFollowTheSolver(1920f, 1080f);

        [UnityTest]
        public IEnumerator PanelsFollowTheSolverAt1588x1304() => PanelsFollowTheSolver(1588f, 1304f);

        [UnityTest]
        public IEnumerator PanelsFollowTheSolverAt1440x900() => PanelsFollowTheSolver(1440f, 900f);

        [UnityTest]
        public IEnumerator PanelsFollowTheSolverAt1920x720() => PanelsFollowTheSolver(1920f, 720f);

        private IEnumerator PanelsFollowTheSolver(float w, float h)
        {
            yield return BuildPanels(new Vector2(w, h));
            Assert.IsNull(_host.Panel, "Debug mode is off");
            AssertOnTheRegions(w, h, false);

            _host.HandleTab();
            Resize(new Vector2(w, h));
            yield return Frames();
            AssertOnTheRegions(w, h, true);

            _host.HandleTab();
            yield return Frames();
            AssertOnTheRegions(w, h, false);
        }

        [UnityTest]
        public IEnumerator TheDebugPanelDocksAgainWhenTheScreenChanges()
        {
            yield return BuildPanels(new Vector2(1920f, 1080f));
            _host.HandleTab();
            Resize(new Vector2(1920f, 1080f));
            yield return Frames();
            AssertOnTheRegions(1920f, 1080f, true);

            Resize(new Vector2(1440f, 900f));
            yield return Frames();
            AssertOnTheRegions(1440f, 900f, true);
            Assert.AreEqual(460f, ScreenRect(_host.Panel.PanelRect, 900f).width, "fallback step 2");

            Resize(new Vector2(1920f, 1080f));
            yield return Frames();
            AssertOnTheRegions(1920f, 1080f, true);
        }

        [UnityTest]
        public IEnumerator TheFirstTabWhileHHidesAllStillDocksInTheRightColumn()
        {
            yield return BuildPanels(new Vector2(1920f, 1080f));
            var shortcuts = new GameObject("Shortcuts").AddComponent<DemoShortcuts>();
            _created.Add(shortcuts.gameObject);
            shortcuts.ToggleHideAllUi();
            yield return null;
            Assert.AreEqual(0f, _scene.Group.alpha, "H hides the scene panel with its CanvasGroup");

            _host.HandleTab();
            Resize(new Vector2(1920f, 1080f));
            yield return Frames();
            Assert.AreEqual(0f, _host.Panel.Group.alpha, "hidden with the rest of the UI");

            shortcuts.ToggleHideAllUi();
            yield return null;
            Assert.AreEqual(1f, _host.Panel.Group.alpha);
            Assert.AreEqual(1f, _scene.Group.alpha);
            AssertOnTheRegions(1920f, 1080f, true);
        }

        [UnityTest]
        public IEnumerator TheScenePanelGrowsWithItsRowsUpToItsColumn()
        {
            yield return BuildPanels(new Vector2(1920f, 1080f));
            float empty = ScreenRect(_scene.Panel, 1080f).height;
            for (int i = 0; i < 4; i++) _scene.AddButton("Row " + i, null);
            yield return Frames();
            float some = ScreenRect(_scene.Panel, 1080f).height;
            Assert.Greater(some, empty + 4f * KhrDebugTheme.ControlHeight - 1f, "four rows taller, no empty space below them");
            Assert.AreEqual(_scene.PreferredHeight, some, 1f);

            for (int i = 0; i < 60; i++) _scene.AddButton("More " + i, null);
            yield return Frames();
            var column = SemanticDebugHost.SceneColumn(PanelLayout.Solve(1920f, 1080f, false), AssetInspectionPanel.InterimHeight(1080f));
            Assert.AreEqual(column.height, ScreenRect(_scene.Panel, 1080f).height, 0.01f, "capped at the column; the rows scroll");

            _inspect.ToggleVisible();
            yield return Frames();
            Assert.AreEqual(1060f, ScreenRect(_scene.Panel, 1080f).height, 0.01f, "with Inspect hidden the scene panel may use the whole column");
            _inspect.ToggleVisible();
        }

        [UnityTest]
        public IEnumerator AMovedScenePanelStaysUntilTheScreenChanges()
        {
            yield return BuildPanels(new Vector2(1920f, 1080f));
            Assert.IsNotNull(_scene.TitleBar.GetComponent<DemoPanelDrag>(), "the title bar moves the panel");
            _scene.Panel.anchoredPosition += new Vector2(200f, 0f);
            var moved = ScreenRect(_scene.Panel, 1080f);
            yield return Frames();
            AssertRect(moved, ScreenRect(_scene.Panel, 1080f), "the host leaves a moved panel alone");

            Resize(new Vector2(1588f, 1304f));
            yield return Frames();
            Assert.AreEqual(10f, ScreenRect(_scene.Panel, 1304f).x, 0.01f, "a screen change docks it again");
        }

        [UnityTest]
        public IEnumerator TheHubOffersThreeUiSizesAndDimsTheOnesThatDoNotFit()
        {
            var hub = new GameObject("Hub").AddComponent<SampleHubController>();
            _created.Add(hub.gameObject);
            try
            {
                yield return null;
                Assert.IsNotNull(hub.Ui);
                _created.Add(hub.Ui.gameObject);
                var buttons = hub.UiSizeButtons;
                Assert.AreEqual(3, buttons.Count);
                CollectionAssert.AreEqual(new[] { "100%", "115%", "125%" }, buttons.Select(b => b.GetComponentInChildren<Text>(true).text).ToArray());
                Assert.AreEqual(1f, UiScale.Value, "100% by default");
                Assert.IsTrue(hub.IsUiSizeSelected(0));

                hub.RefreshUiSizes(1588f, 1304f);
                Assert.IsTrue(buttons[0].interactable);
                Assert.IsTrue(buttons[1].interactable);
                Assert.IsFalse(buttons[2].interactable, "125% needs the rail at 1588x1304");
                Assert.AreEqual(KhrDebugTheme.ChromeDimmed, buttons[2].GetComponentInChildren<Text>(true).color, "dimmed, not just disabled");
                Assert.IsTrue(KhrDebugTheme.IsSelected(buttons[0]), "the selected size shows the ChromeSelected underline");
                Assert.AreEqual("Too large for this window: 125%", hub.UiSizeNote.text);
                Assert.IsTrue(hub.UiSizeNote.gameObject.activeInHierarchy);

                hub.RefreshUiSizes(1920f, 1080f);
                Assert.IsTrue(buttons.All(b => b.interactable));
                Assert.IsFalse(hub.UiSizeNote.gameObject.activeInHierarchy, "every size fits");

                buttons[1].onClick.Invoke();
                Assert.AreEqual(1.15f, UiScale.Value);
                Assert.IsTrue(hub.IsUiSizeSelected(1));
                Assert.IsFalse(hub.IsUiSizeSelected(0));
                Assert.AreEqual(1.15f, hub.Ui.GetComponent<CanvasScaler>().scaleFactor, "every canvas follows the one UI size");

                hub.RefreshUiSizes(1588f, 1304f);
                Assert.AreEqual(1.15f, UiScale.Value, "a smaller window never changes the picked size");
            }
            finally
            {
                UiScale.ResetForPlaySession();
            }
        }

        [UnityTest]
        public IEnumerator OnANarrowScreenTheScenePanelBecomesARail()
        {
            yield return BuildPanels(new Vector2(1270f, 1043f));
            _host.HandleTab();
            Resize(new Vector2(1270f, 1043f));
            yield return Frames();
            var r = PanelLayout.Solve(1270f, 1043f, true);
            Assert.AreEqual(LayoutStep.LeftRail, r.Step);
            Assert.IsTrue(_scene.Rail);
            var rail = ScreenRect(_scene.Panel, 1043f);
            Assert.AreEqual(PanelLayout.RailWidth, rail.width, 0.01f);
            Assert.AreEqual(10f, rail.x, 0.01f);
            AssertRect(r.Right, ScreenRect(_host.Panel.PanelRect, 1043f), "Debug in its 460 px column");

            _scene.RailExpanded = true;
            yield return Frames();
            Assert.AreEqual(PanelLayout.LeftMinWidth, ScreenRect(_scene.Panel, 1043f).width, 0.01f, "expanded over the free centre");

            _host.HandleTab();
            yield return Frames();
            Assert.IsFalse(_scene.Rail, "with the Debug panel closed the column fits again");
            Assert.AreEqual(PanelLayout.LeftWidth, ScreenRect(_scene.Panel, 1043f).width, 0.01f);
        }
    }
}
