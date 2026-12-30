using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Samples.Shared;
using Samples.Shared.SemanticDebug;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// The framing math behind the camera-space view offset: the framing rect as a viewport, the offset that puts the
    /// pivot at its centre, the fit for the framing rect with the look-at points, and the POLICY note the host
    /// writes. Logic only. The camera here looks along +Z with no rotation, as <see cref="OrbitCameraRig.Apply"/>
    /// places it at yaw 0 and pitch 0.
    /// </summary>
    public class ViewFramingTests
    {
        private static readonly Vector2[] Sizes =
        {
            new Vector2(1920f, 1080f), new Vector2(1588f, 1304f), new Vector2(1440f, 900f), new Vector2(1920f, 720f),
        };

        // A point in viewport units (origin bottom-left, y up) for a camera at camPos with no rotation.
        private static Vector3 Project(Vector3 point, Vector3 camPos, float fovDeg, float aspect)
        {
            var c = point - camPos;
            float t = Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad);
            return new Vector3(0.5f + 0.5f * c.x / (c.z * t * aspect), 0.5f + 0.5f * c.y / (c.z * t), c.z);
        }

        private static Vector3 CameraPosition(Vector3 pivot, float distance, Rect viewport, float fovDeg, float aspect) =>
            pivot + FramingMath.CameraLocalPosition(FramingMath.ViewOffset(viewport), distance, fovDeg, aspect);

        [Test]
        public void TheFramingViewportIsTheFramingRectInUnityScreenSpace()
        {
            var r = PanelLayout.Solve(1920f, 1080f, true);
            var v = FramingMath.Viewport(r);
            Assert.AreEqual(360f / 1920f, v.x, 1e-5f);
            Assert.AreEqual(40f / 1080f, v.y, 1e-5f, "y up: the bottom edge is 40 px above the screen's bottom");
            Assert.AreEqual(1041f / 1920f, v.width, 1e-5f);
            Assert.AreEqual(896f / 1080f, v.height, 1e-5f);
        }

        [Test]
        public void WithTheFileLensTheViewportIsTheWholeScreenAndTheOffsetIsZero()
        {
            var v = FramingMath.Viewport(PanelLayout.Solve(1920f, 1080f, true), fileLens: true);
            Assert.AreEqual(FramingMath.FullScreen, v);
            Assert.AreEqual(Vector2.zero, FramingMath.ViewOffset(v));
        }

        [Test]
        public void TheWorkedValueAt1920x1080WithDebugOpen()
        {
            var ndc = FramingMath.ViewOffset(FramingMath.Viewport(PanelLayout.Solve(1920f, 1080f, true)));
            Assert.AreEqual(-0.083f, ndc.x, 0.001f, "rect centre x 880.5");
            Assert.AreEqual(-0.096f, ndc.y, 0.001f, "rect centre y 592, top-down");
            var local = FramingMath.CameraLocalPosition(ndc, 3f, 60f, 16f / 9f);
            Assert.Greater(local.x, 0f, "the camera moves right");
            Assert.Greater(local.y, 0f, "and up");
            Assert.AreEqual(-3f, local.z);
        }

        [Test]
        public void WithDebugOpenThePivotShowsLeftOfTheScreenCentreAtTheFramingCentre()
        {
            var v = FramingMath.Viewport(PanelLayout.Solve(1920f, 1080f, true));
            var pivot = new Vector3(0.2f, 1.1f, 0.3f);
            var p = Project(pivot, CameraPosition(pivot, 3f, v, 60f, 16f / 9f), 60f, 16f / 9f);
            Assert.Less(p.x, 0.5f, "toward the free centre, away from the Debug panel");
            Assert.AreEqual(v.center.x * 1920f, p.x * 1920f, 1f, "within 1 px of the framing centre");
            Assert.AreEqual(v.center.y * 1080f, p.y * 1080f, 1f);
            Assert.AreEqual(880.5f, p.x * 1920f, 1f);
            Assert.AreEqual(1080f - 592f, p.y * 1080f, 1f);
        }

        [Test]
        public void WithDebugClosedThePivotShowsRightOfTheScreenCentre()
        {
            var v = FramingMath.Viewport(PanelLayout.Solve(1920f, 1080f, false));
            Assert.Greater(FramingMath.ViewOffset(v).x, 0f, "away from the scene panel");
        }

        [TestCase(3f, 60f)]
        [TestCase(1.2f, 60f)]
        [TestCase(7.5f, 35f)]
        [TestCase(2f, 80f)]
        public void AfterAZoomOrAFovChangeThePivotStillProjectsToTheFramingCentre(float distance, float fov)
        {
            foreach (var size in Sizes)
                foreach (bool open in new[] { true, false })
                {
                    var v = FramingMath.Viewport(PanelLayout.Solve(size.x, size.y, open));
                    float aspect = size.x / size.y;
                    var pivot = new Vector3(-0.4f, 0.9f, 1.5f);
                    var p = Project(pivot, CameraPosition(pivot, distance, v, fov, aspect), fov, aspect);
                    Assert.AreEqual(v.center.x * size.x, p.x * size.x, 1f, $"{size} open {open}");
                    Assert.AreEqual(v.center.y * size.y, p.y * size.y, 1f, $"{size} open {open}");
                }
        }

        [Test]
        public void OverTheWholeScreenTheFitIsTodays()
        {
            float today = 0.8f / Mathf.Tan(30f * Mathf.Deg2Rad) * 1.4f;
            Assert.AreEqual(today, FramingMath.FitDistance(0.8f, 60f, 16f / 9f, FramingMath.FullScreen, 1.4f), 1e-4f);
            Assert.AreEqual(Vector2.zero, FramingMath.ViewOffset(FramingMath.FullScreen));
        }

        [Test]
        public void TheFitForTheFramingRectBacksOffByItsShorterSide()
        {
            var v = FramingMath.Viewport(PanelLayout.Solve(1920f, 1080f, true));
            float full = FramingMath.FitDistance(0.8f, 60f, 16f / 9f, FramingMath.FullScreen, 1.4f);
            float framed = FramingMath.FitDistance(0.8f, 60f, 16f / 9f, v, 1.4f);
            Assert.AreEqual(full * 1080f / 896f, framed, 1e-3f, "896 px of 1080 is the short side here");
        }

        // U8 guarantee in camera space: every corner of the framed character's bounds projects inside the framing rect
        // (so it is not under a panel, the View bar, the More block or the credit strip).
        [TestCase(1.4f, false)]
        [TestCase(1.4f, true)]
        [TestCase(1.15f, false)]
        public void TheFramedCharacterStaysInsideTheFramingRect(float padding, bool moreOpen)
        {
            var bounds = new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 1.8f, 0.35f));
            foreach (var size in Sizes)
                foreach (bool open in new[] { true, false })
                {
                    var regions = PanelLayout.Solve(size.x, size.y, open, moreOpen);
                    var v = FramingMath.Viewport(regions);
                    float aspect = size.x / size.y;
                    float d = FramingMath.FitDistance(bounds.extents.magnitude, 60f, aspect, v, padding);
                    var cam = CameraPosition(bounds.center, d, v, 60f, aspect);
                    foreach (var corner in Corners(bounds))
                        AssertInside(v, Project(corner, cam, 60f, aspect), size, $"{size} open {open} more {moreOpen}");
                }
        }

        [Test]
        public void EncloseWithNoPointsKeepsTheCharacterSphere()
        {
            FramingMath.Enclose(new Vector3(1f, 2f, 3f), 0.7f, new List<Vector3>(), out var c, out float r);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), c);
            Assert.AreEqual(0.7f, r, 1e-6f);
            FramingMath.Enclose(new Vector3(1f, 2f, 3f), 0.7f, null, out c, out r);
            Assert.AreEqual(0.7f, r, 1e-6f);
        }

        [Test]
        public void EncloseHoldsTheCharacterAndEveryPoint()
        {
            var centre = new Vector3(0f, 0.9f, 0f);
            var points = new List<Vector3> { new Vector3(0.2f, 1.6f, 2f), new Vector3(-0.5f, 1.7f, 0.1f) };
            FramingMath.Enclose(centre, 1f, points, out var c, out float r);
            Assert.LessOrEqual(Vector3.Distance(c, centre) + 1f, r + 1e-4f, "the character sphere is inside");
            foreach (var p in points) Assert.LessOrEqual(Vector3.Distance(c, p), r + 1e-4f, p.ToString());
        }

        // Ken's decision 2: with the Look-at overlay on, the gaze target and the markers are in the fit too.
        [Test]
        public void TheLookAtPointsProjectInsideTheFramingRectAfterTheFit()
        {
            var bounds = new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 1.8f, 0.35f));
            // A gaze target 2 m in front of the head (toward the camera) and a marker above it: the default pose.
            var points = new List<Vector3> { new Vector3(0f, 1.6f, -2f), new Vector3(0.1f, 2.1f, -0.1f) };
            foreach (var size in Sizes)
            {
                var v = FramingMath.Viewport(PanelLayout.Solve(size.x, size.y, true));
                float aspect = size.x / size.y;
                FramingMath.Enclose(bounds.center, bounds.extents.magnitude, points, out var c, out float r);
                float d = FramingMath.FitDistance(r, 60f, aspect, v, 1.4f);
                // The camera looks along +Z, so the gaze target (z -2) lies between the character and the camera.
                var cam = CameraPosition(c, d, v, 60f, aspect);
                foreach (var p in points) AssertInside(v, Project(p, cam, 60f, aspect), size, $"{size} {p}");
                foreach (var corner in Corners(bounds)) AssertInside(v, Project(corner, cam, 60f, aspect), size, $"{size} body");
            }
        }

        [Test]
        public void TheHostNoteStatesTheOffsetInMetres()
        {
            Assert.AreEqual("This app moves Main Camera 0.21 m to keep the character clear of the panels.",
                SemanticDebugHost.ViewNote(false, 0.2113f, false));
        }

        [Test]
        public void TheGazeSentenceShowsOnlyWhileTheGazeFollowsMainCamera()
        {
            Assert.AreEqual("This app moves Main Camera 0.21 m to keep the character clear of the panels. The gaze target moves with the camera.",
                SemanticDebugHost.ViewNote(false, 0.21f, true));
            StringAssert.DoesNotContain("gaze", SemanticDebugHost.ViewNote(false, 0.21f, false));
        }

        [Test]
        public void WithTheFileLensTheNoteSaysTheOffsetIsOff()
        {
            Assert.AreEqual("Framing offset is off while Main Camera uses the file lens.", SemanticDebugHost.ViewNote(true, 0f, true));
        }

        [Test]
        public void WithNoOffsetThereIsNoNote()
        {
            Assert.AreEqual(string.Empty, SemanticDebugHost.ViewNote(false, 0f, true));
            Assert.AreEqual(string.Empty, SemanticDebugHost.ViewNote(false, 0.004f, false), "0.00 m is no offset");
        }

        private static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
        }

        private static void AssertInside(Rect viewport, Vector3 p, Vector2 size, string what)
        {
            Assert.Greater(p.z, 0f, $"{what}: in front of the camera");
            Assert.GreaterOrEqual(p.x * size.x, viewport.xMin * size.x - 0.5f, $"{what}: left edge");
            Assert.LessOrEqual(p.x * size.x, viewport.xMax * size.x + 0.5f, $"{what}: right edge");
            Assert.GreaterOrEqual(p.y * size.y, viewport.yMin * size.y - 0.5f, $"{what}: bottom edge");
            Assert.LessOrEqual(p.y * size.y, viewport.yMax * size.y + 0.5f, $"{what}: top edge");
        }
    }
}
