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
            SemanticDebugMode.ResetForPlaySession();
        }

        // Overlay canvases follow the game view, so the tests turn each canvas into a fixed-size screen.
        private static void AsScreen(RectTransform child, Vector2 size)
        {
            var canvas = child.GetComponentInParent<Canvas>().rootCanvas;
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
        public IEnumerator PanelsDoNotOverlapAt1920x1080() => PanelsDoNotOverlap(1920f, 1080f);

        [UnityTest]
        public IEnumerator PanelsDoNotOverlapAt1588x1304() => PanelsDoNotOverlap(1588f, 1304f);

        private IEnumerator PanelsDoNotOverlap(float w, float h)
        {
            var size = new Vector2(w, h);
            var rig = new GameObject("Main Camera", typeof(Camera), typeof(OrbitCameraRig)) { tag = "MainCamera" };
            _created.Add(rig);
            var camera = new GameObject("CameraControl").AddComponent<CameraControlPanel>();
            _created.Add(camera.gameObject);
            var inspect = new GameObject("AssetInspection").AddComponent<AssetInspectionPanel>();
            _created.Add(inspect.gameObject);
            var scenePanel = DemoUiBuilder.Create("Scene");
            _created.Add(scenePanel.gameObject);
            var host = SemanticDebugInstaller.EnsureHost(SceneManager.GetActiveScene());
            yield return null;

            Assert.IsNotNull(camera.Panel, "Camera.main is the test rig, so the Camera panel is built");
            Assert.IsNotNull(inspect.Panel);
            _created.Add(camera.Panel.root.gameObject);
            _created.Add(inspect.Panel.root.gameObject);
            foreach (var panel in new[] { scenePanel.Panel, camera.Panel, inspect.Panel }) AsScreen(panel, size);
            var inspectHome = new Rect(w - 330f, h - 430f, 320f, 420f);
            yield return null;
            Assert.IsNull(host.Panel, "Debug mode is off");
            AssertRect(inspectHome, ScreenRect(inspect.Panel, h), "Inspect with Debug off");

            host.HandleTab();
            AsScreen(host.Panel.PanelRect, size);
            yield return null;

            var rects = new Dictionary<string, Rect>
            {
                { "Scene", ScreenRect(scenePanel.Panel, h) },
                { "Camera", ScreenRect(camera.Panel, h) },
                { "Debug", ScreenRect(host.Panel.PanelRect, h) },
                { "Inspect", ScreenRect(inspect.Panel, h) },
            };
            AssertRect(new Rect(w - 490f, 490f, 480f, h - 500f), rects["Debug"], "Debug below Camera");
            AssertRect(new Rect(10f, h - 430f, 320f, 420f), rects["Inspect"], "Inspect bottom-left");
            var screen = new Rect(0f, 0f, w, h);
            var centre = new Rect(w / 2f - 200f, 0f, 400f, h);
            foreach (var a in rects)
            {
                Assert.IsTrue(screen.Contains(a.Value.min) && screen.Contains(a.Value.max), $"{a.Key} is on screen: {a.Value}");
                Assert.IsFalse(a.Value.Overlaps(centre), $"{a.Key} keeps off the centre: {a.Value}");
                foreach (var b in rects)
                    if (string.CompareOrdinal(a.Key, b.Key) < 0)
                        Assert.IsFalse(a.Value.Overlaps(b.Value), $"{a.Key} {a.Value} overlaps {b.Key} {b.Value}");
            }

            host.HandleTab();
            yield return null;
            AssertRect(inspectHome, ScreenRect(inspect.Panel, h), "Inspect back in its corner once the Debug panel hides");
        }
    }
}
