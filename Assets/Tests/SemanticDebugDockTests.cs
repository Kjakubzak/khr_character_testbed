using NUnit.Framework;
using UnityEngine;
using Samples.Shared;
using Samples.Shared.SemanticDebug;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// Where the sample host puts each panel in the solver's regions: the scene panel at the top of the left column,
    /// Inspect at its bottom, the Camera panel at the top-right of the free centre and the Semantic debug panel in the
    /// right column. The Camera and Inspect places hold until the View bar and the Asset tab replace those panels.
    /// Logic only.
    /// </summary>
    public class SemanticDebugDockTests
    {
        private static void AssertRect(Rect expected, Rect actual, string what)
        {
            Assert.AreEqual(expected.x, actual.x, 0.01f, $"{what} x: {actual}");
            Assert.AreEqual(expected.y, actual.y, 0.01f, $"{what} y: {actual}");
            Assert.AreEqual(expected.width, actual.width, 0.01f, $"{what} width: {actual}");
            Assert.AreEqual(expected.height, actual.height, 0.01f, $"{what} height: {actual}");
        }

        [TestCase(1304f, 420f)]
        [TestCase(1080f, 420f)]
        [TestCase(900f, 348f)]
        [TestCase(720f, 276f)]
        [TestCase(400f, 160f)]
        public void InspectTakesTwoFifthsOfTheLeftColumnUpToItsHeight(float screenHeight, float expected)
        {
            Assert.AreEqual(expected, AssetInspectionPanel.InterimHeight(screenHeight));
        }

        [Test]
        public void At1920x1080TheScenePanelAndInspectShareTheLeftColumn()
        {
            var r = PanelLayout.Solve(1920f, 1080f, true);
            AssertRect(new Rect(10f, 10f, 340f, 630f), SemanticDebugHost.SceneColumn(r, AssetInspectionPanel.InterimHeight(1080f)), "scene panel column");
            AssertRect(new Rect(10f, 650f, 340f, 420f), AssetInspectionPanel.InterimRect(r), "Inspect");
            AssertRect(new Rect(1101f, 10f, 300f, 470f), CameraControlPanel.InterimRect(r), "Camera beside the Debug column");
        }

        [Test]
        public void WithoutInspectTheScenePanelMayUseTheWholeColumn()
        {
            var r = PanelLayout.Solve(1920f, 1080f, true);
            AssertRect(new Rect(10f, 10f, 340f, 1060f), SemanticDebugHost.SceneColumn(r, 0f), "scene panel column");
        }

        [Test]
        public void WithTheDebugPanelClosedTheCameraPanelTakesTheTopRightCorner()
        {
            var r = PanelLayout.Solve(1920f, 1080f, false);
            AssertRect(new Rect(1610f, 10f, 300f, 470f), CameraControlPanel.InterimRect(r), "Camera");
            AssertRect(new Rect(10f, 650f, 340f, 420f), AssetInspectionPanel.InterimRect(r), "Inspect stays in the left column");
        }

        [Test]
        public void At1440x900TheLeftColumnPanelsNarrowWithTheColumn()
        {
            var r = PanelLayout.Solve(1440f, 900f, true);
            AssertRect(new Rect(10f, 10f, 300f, 522f), SemanticDebugHost.SceneColumn(r, AssetInspectionPanel.InterimHeight(900f)), "scene panel column");
            AssertRect(new Rect(10f, 542f, 300f, 348f), AssetInspectionPanel.InterimRect(r), "Inspect");
            AssertRect(new Rect(660f, 10f, 300f, 470f), CameraControlPanel.InterimRect(r), "Camera");
        }

        [Test]
        public void WithTheRailInspectMovesToTheBottomLeftOfTheFreeCentre()
        {
            var r = PanelLayout.Solve(1270f, 1043f, true);
            Assert.IsTrue(r.LeftRail);
            AssertRect(r.Left, SemanticDebugHost.SceneColumn(r, AssetInspectionPanel.InterimHeight(1043f)), "the rail keeps the whole column");
            float h = AssetInspectionPanel.InterimHeight(1043f);
            AssertRect(new Rect(r.FreeCentre.x, 1043f - 10f - h, PanelLayout.LeftMinWidth, h), AssetInspectionPanel.InterimRect(r), "Inspect");
        }

        [TestCase(1920f, 1080f)]
        [TestCase(1588f, 1304f)]
        [TestCase(1440f, 900f)]
        [TestCase(1920f, 720f)]
        public void NoTwoPanelsOverlapAndOnlyTheCameraPanelEntersTheViewBarRegion(float w, float h)
        {
            foreach (float scale in new[] { 1f, 1.15f, 1.25f })
                foreach (bool debugOpen in new[] { true, false })
                {
                    var r = PanelLayout.Solve(w / scale, h / scale, debugOpen);
                    if (r.LeftRail) continue;
                    string what = $"{w}x{h} at {scale}, debug {debugOpen}";
                    var scene = SemanticDebugHost.SceneColumn(r, AssetInspectionPanel.InterimHeight(r.Screen.height));
                    var inspect = AssetInspectionPanel.InterimRect(r);
                    var camera = CameraControlPanel.InterimRect(r);
                    var panels = debugOpen ? new[] { scene, inspect, camera, r.Right } : new[] { scene, inspect, camera };
                    for (int i = 0; i < panels.Length; i++)
                    {
                        Assert.IsTrue(r.Screen.Contains(panels[i].min) && r.Screen.Contains(panels[i].max), $"{what}: {panels[i]} on screen");
                        for (int j = i + 1; j < panels.Length; j++)
                            Assert.IsFalse(panels[i].Overlaps(panels[j]), $"{what}: {panels[i]} overlaps {panels[j]}");
                    }
                    foreach (var panel in new[] { scene, inspect, r.Right })
                        Assert.IsFalse(panel.Overlaps(r.ViewBar), $"{what}: {panel} keeps off the View bar region");
                }
        }
    }
}
