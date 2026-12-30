using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Samples.Shared;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// Unit coverage for the input-agnostic movement API the keyboard + camera panel drive on
    /// <see cref="OrbitCameraRig"/>: Pan moves the pivot, Dolly scales the distance (and clamps), OrbitBy clamps
    /// pitch, ApplyPreset sets the named yaw/pitch, and Fov clamps to Min/Max. The view offset frames the pivot at the
    /// framing rect's centre without touching the projection, and the facing ignores it. State-only, so it needs no
    /// rendering.
    /// </summary>
    public class OrbitCameraRigMovementTests
    {
        private readonly List<Object> _created = new List<Object>();

        private OrbitCameraRig NewRig()
        {
            var go = new GameObject("RigUnderTest", typeof(Camera), typeof(OrbitCameraRig));
            _created.Add(go);
            return go.GetComponent<OrbitCameraRig>();
        }

        [TearDown]
        public void TearDown()
        {
            OrbitCameraRig.InputCaptured = false;
            foreach (var o in _created)
                if (o != null) Object.DestroyImmediate(o);
            _created.Clear();
        }

        [Test]
        public void Pan_MovesPivot()
        {
            var rig = NewRig();
            rig.Pivot = Vector3.zero;
            rig.Distance = 3f;

            rig.Pan(new Vector2(0.5f, 0f));

            Assert.Greater(rig.Pivot.magnitude, 0f, "Pan should translate the pivot.");
        }

        [Test]
        public void Dolly_ChangesDistance_AndClamps()
        {
            var rig = NewRig();
            rig.Distance = 5f;

            rig.Dolly(1f);
            Assert.Less(rig.Distance, 5f, "a positive dolly step should zoom in (shrink distance).");

            float afterIn = rig.Distance;
            rig.Dolly(-2f);
            Assert.Greater(rig.Distance, afterIn, "a negative dolly step should zoom out (grow distance).");

            rig.Distance = rig.MinDistance;
            rig.Dolly(100f);
            Assert.GreaterOrEqual(rig.Distance, rig.MinDistance, "dolly must clamp to MinDistance.");
        }

        [Test]
        public void OrbitBy_ClampsPitch()
        {
            var rig = NewRig();
            rig.Pitch = 80f;

            rig.OrbitBy(0f, 100f);
            Assert.AreEqual(rig.MaxPitch, rig.Pitch, 1e-3f, "pitch must clamp to MaxPitch.");

            rig.OrbitBy(0f, -1000f);
            Assert.AreEqual(rig.MinPitch, rig.Pitch, 1e-3f, "pitch must clamp to MinPitch.");
        }

        [Test]
        public void ApplyPreset_SetsYawAndPitch()
        {
            var rig = NewRig();

            rig.ApplyPreset(CameraPreset.Side);
            Assert.AreEqual(90f, rig.Yaw, 1e-3f);
            Assert.AreEqual(5f, rig.Pitch, 1e-3f);

            rig.ApplyPreset(CameraPreset.Back);
            Assert.AreEqual(180f, rig.Yaw, 1e-3f);

            rig.ApplyPreset(CameraPreset.Top);
            Assert.AreEqual(0f, rig.Yaw, 1e-3f);
            Assert.AreEqual(80f, rig.Pitch, 1e-3f, "Top preset pitch (80) is within the default clamp (85).");
        }

        [Test]
        public void Fov_ClampsToRange()
        {
            var rig = NewRig();
            rig.MinFov = 20f;
            rig.MaxFov = 90f;

            rig.Fov = 1000f;
            Assert.AreEqual(90f, rig.Fov, 1e-3f, "FOV must clamp to MaxFov.");

            rig.Fov = 1f;
            Assert.AreEqual(20f, rig.Fov, 1e-3f, "FOV must clamp to MinFov.");

            rig.Fov = 45f;
            Assert.AreEqual(45f, rig.Fov, 1e-3f, "an in-range FOV passes through.");
        }

        private const float W = 1920f, H = 1080f;
        private static Rect Open => FramingMath.Viewport(PanelLayout.Solve(W, H, true));
        private static Rect Closed => FramingMath.Viewport(PanelLayout.Solve(W, H, false));

        private OrbitCameraRig NewFramedRig()
        {
            var rig = NewRig();
            var cam = rig.GetComponent<Camera>();
            cam.aspect = W / H;
            cam.fieldOfView = 60f;
            rig.Pivot = new Vector3(0.3f, 1.1f, -0.2f);
            rig.Distance = 3f;
            rig.Yaw = 25f;
            rig.Pitch = 10f;
            return rig;
        }

        private static void AssertPivotAtFramingCentre(OrbitCameraRig rig, Rect viewport, string what)
        {
            var p = rig.GetComponent<Camera>().WorldToViewportPoint(rig.Pivot);
            Assert.AreEqual(viewport.center.x * W, p.x * W, 1f, $"{what}: x within 1 px");
            Assert.AreEqual(viewport.center.y * H, p.y * H, 1f, $"{what}: y within 1 px");
        }

        [Test]
        public void TheViewOffsetPutsThePivotAtTheFramingCentreAfterADollyAndAFovChange()
        {
            var rig = NewFramedRig();
            rig.SetFramingViewport(Open);
            rig.Apply();
            AssertPivotAtFramingCentre(rig, Open, "framed");

            rig.Dolly(2f);
            AssertPivotAtFramingCentre(rig, Open, "after Dolly");
            rig.Fov = 40f;
            rig.Apply();
            AssertPivotAtFramingCentre(rig, Open, "after a FOV change");
            Assert.AreEqual(40f, rig.GetComponent<Camera>().fieldOfView, 1e-4f, "the offset leaves the projection alone");
            Assert.IsFalse(rig.GetComponent<Camera>().usePhysicalProperties, "no lens shift");
        }

        [Test]
        public void WithDebugOpenThePivotProjectsLeftOfTheScreenCentre()
        {
            var rig = NewFramedRig();
            rig.Yaw = 0f;
            rig.SetFramingViewport(Open);
            rig.Apply();
            var p = rig.GetComponent<Camera>().WorldToViewportPoint(rig.Pivot);
            Assert.Less(p.x, 0.5f, "toward the free centre, away from the Debug panel");
            AssertPivotAtFramingCentre(rig, Open, "Debug open");
        }

        [Test]
        public void ADebugOpenOrCloseChangesOnlyTheOffset()
        {
            var rig = NewFramedRig();
            rig.SetFramingViewport(Closed);
            rig.Apply();
            var pivot = rig.Pivot;
            float distance = rig.Distance, yaw = rig.Yaw, pitch = rig.Pitch, fov = rig.Fov;

            rig.SetFramingViewport(Open);
            for (int i = 0; i < 20; i++) rig.StepViewOffset(0.02f);
            Assert.AreEqual(rig.ViewOffsetTarget, rig.ViewOffset, "eased to the target in 0.2 s");
            Assert.AreEqual(pivot, rig.Pivot);
            Assert.AreEqual(distance, rig.Distance);
            Assert.AreEqual(yaw, rig.Yaw);
            Assert.AreEqual(pitch, rig.Pitch);
            Assert.AreEqual(fov, rig.Fov);
            AssertPivotAtFramingCentre(rig, Open, "after the ease");
        }

        [Test]
        public void TheOffsetEasesOverAFifthOfASecond()
        {
            var rig = NewFramedRig();
            rig.SetFramingViewport(Closed);
            Assert.AreEqual(rig.ViewOffsetTarget, rig.ViewOffset, "the first framing rect applies at once");
            var from = rig.ViewOffset;
            rig.SetFramingViewport(Open);
            Assert.IsTrue(rig.StepViewOffset(0.1f));
            Assert.AreNotEqual(from, rig.ViewOffset);
            Assert.AreNotEqual(rig.ViewOffsetTarget, rig.ViewOffset, "half way");
            Assert.IsTrue(rig.StepViewOffset(0.1f));
            Assert.AreEqual(rig.ViewOffsetTarget, rig.ViewOffset);
            Assert.IsFalse(rig.StepViewOffset(0.1f), "no Apply once the offset is still");
        }

        [Test]
        public void TheEaseEndsExactlyOnTheTarget()
        {
            var rig = NewFramedRig();
            rig.SetFramingViewport(Closed);
            rig.SetFramingViewport(Open);
            Assert.IsTrue(rig.StepViewOffset(OrbitCameraRig.ViewOffsetEaseSeconds * 0.999f));
            Assert.IsFalse(rig.ViewOffset.Equals(rig.ViewOffsetTarget), "a hair short of the target");
            Assert.IsTrue(rig.ViewOffset == rig.ViewOffsetTarget, "inside Vector2's == tolerance");
            Assert.IsTrue(rig.StepViewOffset(0.01f), "the ease still takes its last step");
            Assert.IsTrue(rig.ViewOffset.Equals(rig.ViewOffsetTarget), $"{rig.ViewOffset.x:R}, {rig.ViewOffset.y:R}");
            Assert.IsFalse(rig.StepViewOffset(0.01f));
        }

        // LateUpdate returns early while a widget captures input or the pointer is over UI; the ease must not.
        [UnityTest]
        public IEnumerator TheOffsetReachesItsTargetWhileInputIsBlocked()
        {
            var rig = NewFramedRig();
            rig.SetFramingViewport(Closed);
            yield return null;
            OrbitCameraRig.InputCaptured = true;
            rig.SetFramingViewport(Open);
            float end = Time.unscaledTime + 0.5f;
            while (Time.unscaledTime < end) yield return null;
            Assert.AreEqual(rig.ViewOffsetTarget, rig.ViewOffset);
            AssertPivotAtFramingCentre(rig, Open, "the camera followed the offset");
        }

        [Test]
        public void TheFileLensViewportGivesNoOffset()
        {
            var rig = NewFramedRig();
            rig.SetFramingViewport(Open);
            rig.SetFramingViewport(FramingMath.FullScreen);
            for (int i = 0; i < 20; i++) rig.StepViewOffset(0.02f);
            Assert.AreEqual(Vector2.zero, rig.ViewOffset);
            Assert.AreEqual(rig.OrbitPosition, rig.transform.position, "the camera sits on its orbit");
            Assert.AreEqual(0f, rig.WorldOffsetLength, 1e-6f);

            rig.SetFramingViewport(Open);
            for (int i = 0; i < 20; i++) rig.StepViewOffset(0.02f);
            Assert.Greater(rig.WorldOffsetLength, 0f, "the offset comes back");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TheFacingIgnoresTheOffset(bool head)
        {
            var bounds = new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 1.8f, 0.35f));
            var character = new GameObject("Character");
            _created.Add(character);
            var facings = new List<Quaternion>();
            foreach (var viewport in new[] { FramingMath.FullScreen, Open, Closed })
            {
                var rig = NewFramedRig();
                rig.SetFramingViewport(viewport);
                character.transform.rotation = Quaternion.identity;
                if (head) rig.FrameAndFaceHead(bounds, character.transform, new Vector3(0f, 1.6f, 0f), 0.12f);
                else rig.FrameAndFace(bounds, character.transform);
                facings.Add(character.transform.rotation);
            }
            Assert.AreEqual(0f, Quaternion.Angle(facings[0], facings[1]), 0.1f, "Debug-open offset");
            Assert.AreEqual(0f, Quaternion.Angle(facings[0], facings[2]), 0.1f, "Debug-closed offset");
        }

        [Test]
        public void FrameFitsTheFramingRect()
        {
            var bounds = new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 1.8f, 0.35f));
            var rig = NewFramedRig();
            rig.SetFramingViewport(Open);
            rig.Frame(bounds);
            var cam = rig.GetComponent<Camera>();
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x, (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z);
                var p = cam.WorldToViewportPoint(corner);
                Assert.IsTrue(Open.Contains(new Vector2(p.x, p.y)), $"corner {corner} at {p} is inside the framing rect {Open}");
            }
        }

        [Test]
        public void TheLookAtPointsJoinTheFitUntilTheyAreCleared()
        {
            var bounds = new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 1.8f, 0.35f));
            var rig = NewFramedRig();
            rig.SetFramingViewport(Open);
            rig.Frame(bounds);
            float characterOnly = rig.Distance;

            var points = new List<Vector3> { new Vector3(0f, 1.6f, -2f), new Vector3(0.1f, 2.1f, 0f) };
            rig.SetExtraFramePoints(points);
            rig.Frame(bounds);
            Assert.Greater(rig.Distance, characterOnly, "the character is smaller on the Look-at tab");
            var cam = rig.GetComponent<Camera>();
            foreach (var point in points)
            {
                var p = cam.WorldToViewportPoint(point);
                Assert.Greater(p.z, 0f);
                Assert.IsTrue(Open.Contains(new Vector2(p.x, p.y)), $"{point} at {p} is inside the framing rect");
            }

            rig.SetExtraFramePoints(null);
            Assert.AreEqual(0, rig.ExtraFramePoints.Count);
            rig.ResetView();
            Assert.AreEqual(characterOnly, rig.Distance, 1e-4f, "Reset after the overlay is off gives the character-only fit");
        }

        [Test]
        public void FrameAgainRefitsWithoutTurningTheCamera()
        {
            var bounds = new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 1.8f, 0.35f));
            var rig = NewFramedRig();
            rig.SetFramingViewport(Open);
            rig.Frame(bounds);
            rig.OrbitBy(40f, 5f);
            float yaw = rig.Yaw, pitch = rig.Pitch, before = rig.Distance;
            rig.SetExtraFramePoints(new List<Vector3> { new Vector3(0f, 1.6f, -2f) });
            rig.FrameAgain();
            Assert.AreEqual(yaw, rig.Yaw);
            Assert.AreEqual(pitch, rig.Pitch);
            Assert.Greater(rig.Distance, before);
        }

        [Test]
        public void AFrameBeforeTheFirstFramingRectIsRefitWhenItArrives()
        {
            var bounds = new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 1.8f, 0.35f));
            var rig = NewFramedRig();
            rig.Frame(bounds);
            float fullScreen = rig.Distance;
            rig.SetFramingViewport(Open);
            Assert.Greater(rig.Distance, fullScreen, "the first load fits the framing rect, not the full screen");
        }
    }
}
