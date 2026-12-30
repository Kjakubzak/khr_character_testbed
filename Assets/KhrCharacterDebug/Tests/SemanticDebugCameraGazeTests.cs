using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using KhrCharacterDebug;

namespace KhrCharacterDebug.Tests
{
    /// <summary>
    /// U-D4 projection audit, frustum shapes and spec display names; U-D5 gaze yaw/pitch, the adapter's response and
    /// its wiring to expression names.
    /// </summary>
    public class SemanticDebugCameraGazeTests
    {
        [Test]
        public void NoCameraAnywhereIsAbsent()
        {
            var audit = CameraHintAudit.Classify(null, null, false);
            Assert.AreEqual(CameraAuditKind.NoCamera, audit.Kind);
            Assert.AreEqual(DebugClass.Absent, audit.Class);
            StringAssert.Contains("CAM:60", audit.Text);
        }

        [Test]
        public void NodeCameraWithoutHintCameraGivesNoProjection()
        {
            var audit = CameraHintAudit.Classify(null, 4, true);
            Assert.AreEqual(CameraAuditKind.NodeCameraOnly, audit.Kind);
            Assert.AreEqual(DebugClass.File, audit.Class);
            StringAssert.Contains("node.camera 4", audit.Text);
            StringAssert.Contains("ordinary core content", audit.Text);
        }

        [Test]
        public void HintCameraEqualToOwnNodeCameraIsValid()
        {
            var audit = CameraHintAudit.Classify(2, 2, true);
            Assert.AreEqual(CameraAuditKind.OwnNodeCamera, audit.Kind);
            StringAssert.Contains("CAM:62,64", audit.Text);
        }

        [Test]
        public void BoundAndUnboundFileCamerasAreUnityRows()
        {
            var bound = CameraHintAudit.Classify(1, null, true);
            Assert.AreEqual(CameraAuditKind.Bound, bound.Kind);
            Assert.AreEqual(DebugClass.Derived, bound.Class);
            var unbound = CameraHintAudit.Classify(1, null, false);
            Assert.AreEqual(CameraAuditKind.NotBound, unbound.Kind);
            Assert.AreEqual(DebugClass.Warning, unbound.Class, "an unbound projection is a tool warning, never red");
            StringAssert.Contains("not bound by the importer", unbound.Text);
        }

        [Test]
        public void PubcharHasThreeFileCamerasAndNoNodeCameras()
        {
            var facts = SemanticDebugTestData.Facts("pubchar");
            var audits = facts.CameraHints.Select(h => CameraHintAudit.Classify(h.Camera, h.NodeCamera, false)).ToList();
            Assert.AreEqual(3, audits.Count);
            Assert.IsTrue(audits.All(a => a.Kind == CameraAuditKind.NotBound));
            var lens = facts.CameraHints.Select(h => CameraHintAudit.Lens(facts.Camera(h.Camera.Value))).ToList();
            CollectionAssert.Contains(lens, "perspective, yfov 27.0°");
            CollectionAssert.Contains(lens, "orthographic, ymag 0.970");
        }

        [Test]
        public void TheSampleKeepingItsProjectionIsPolicy()
        {
            Assert.AreEqual(DebugClass.Policy, CameraHintAudit.SampleProjection(null).Class);
            StringAssert.Contains("kept its own projection", CameraHintAudit.SampleProjection(null).Text);
            Assert.AreEqual(DebugClass.Policy, CameraHintAudit.SampleProjection(0, "cam_portrait").Class);
            Assert.AreEqual("Main Camera uses the file lens of camera 0 (cam_portrait). This app applied it. " +
                            "The spec allows this adaptation (CAM:123-132).", CameraHintAudit.SampleProjection(0, "cam_portrait").Text);
            Assert.AreEqual("Main Camera uses the file lens of camera 2. This app applied it. " +
                            "The spec allows this adaptation (CAM:123-132).", CameraHintAudit.SampleProjection(2, null).Text,
                "a camera with no name drops the parentheses");
        }

        [Test]
        public void TheLensButtonsNameTheCameraByIndexAndSayTheyAreAppActions()
        {
            Assert.AreEqual("Use the file lens of camera 1 on Main Camera (app action)", CameraHintAudit.UseLensLabel(1));
            Assert.AreEqual("Restore lens (app action)", CameraHintAudit.RestoreLensLabel);
        }

        [Test]
        public void TheFileCameraNameComesFromTheCamerasArray()
        {
            var facts = FileFacts.Parse("{\"asset\":{\"version\":\"2.0\"},\"cameras\":[{\"name\":\"cam_portrait\",\"type\":\"perspective\"}," +
                                        "{\"type\":\"orthographic\"},{\"name\":\"\",\"type\":\"perspective\"}]}");
            Assert.AreEqual("cam_portrait", CameraHintAudit.CameraName(facts, 0));
            Assert.IsNull(CameraHintAudit.CameraName(facts, 1), "no name");
            Assert.IsNull(CameraHintAudit.CameraName(facts, 2), "an empty name is no name");
            Assert.IsNull(CameraHintAudit.CameraName(facts, 3), "out of range");
            Assert.IsNull(CameraHintAudit.CameraName(null, 0));
        }

        [TestCase("Portrait", "PortraitCamera", "portrait", "Portrait")]
        [TestCase(null, "cam_default_view", "default_view", "cam_default_view")]
        [TestCase("", "", "full_body", "full_body")]
        [TestCase(null, null, "detail", "detail")]
        public void CameraHintNamesFollowLabelNodeNameRole(string label, string nodeName, string role, string expected)
        {
            Assert.AreEqual(expected, DisplayNames.CameraHint(label, nodeName, role));
        }

        [Test]
        public void VisibilityHintNamesFollowTheirOwnRules()
        {
            Assert.AreEqual("Head", DisplayNames.NodeVisibility(null, "Head", new[] { "first_person" }));
            Assert.AreEqual("first_person,third_person", DisplayNames.NodeVisibility("", "", new[] { "first_person", "third_person" }));
            Assert.AreEqual("third_person", DisplayNames.PrimitiveVisibility(null, new[] { "third_person" }));
            Assert.AreEqual("Hair", DisplayNames.PrimitiveVisibility("Hair", new[] { "third_person" }));
        }

        [Test]
        public void AFrameAlignedWithTheCharacterIsLevel()
        {
            Assert.IsTrue(GazeMath.FrameIsLevel(Quaternion.identity, Quaternion.identity));
        }

        [Test]
        public void PubcharsHeadBoneIsNotALevelGazeFrame()
        {
            // The head bone's -Y points along the character's forward and its -X up, so its +Z points to the side.
            var head = new Quaternion(-0.5f, 0.5f, -0.5f, 0.5f);
            Assert.That((head * Vector3.forward - Vector3.right).magnitude, Is.LessThan(1e-4f));
            Assert.That((head * Vector3.down - Vector3.forward).magnitude, Is.LessThan(1e-4f));
            Assert.That((head * Vector3.left - Vector3.up).magnitude, Is.LessThan(1e-4f));
            Assert.IsFalse(GazeMath.FrameIsLevel(head, Quaternion.identity));
        }

        [Test]
        public void LevelnessIsMeasuredAgainstTheCharacterNotTheWorld()
        {
            var turned = new Quaternion(0f, 0.7071068f, 0f, 0.7071068f); // 90° about +Y
            Assert.IsTrue(GazeMath.FrameIsLevel(turned, turned), "a frame turned with the character is level");
            Assert.IsFalse(GazeMath.FrameIsLevel(Quaternion.identity, turned));
        }

        [Test]
        public void TheCameraWeLookThroughIsTheTopScreenCamera()
        {
            var full = new Rect(0f, 0f, 1f, 1f);
            Assert.IsTrue(FrustumMath.IsViewCamera(0f, new (float, Rect, bool)[0]), "the only camera renders the view");
            Assert.IsTrue(FrustumMath.IsViewCamera(0f, new[] { (-1f, full, true) }), "a camera drawn before it is covered");
            Assert.IsFalse(FrustumMath.IsViewCamera(0f, new[] { (1f, full, true) }), "a later full-screen camera draws over it");
        }

        [Test]
        public void ACameraThatDoesNotCoverTheScreenLeavesTheViewToTheMainCamera()
        {
            Assert.IsTrue(FrustumMath.IsViewCamera(0f, new[] { (1f, new Rect(0.7f, 0.7f, 0.3f, 0.3f), true) }), "a picture-in-picture camera");
            Assert.IsTrue(FrustumMath.IsViewCamera(0f, new[] { (1f, new Rect(0f, 0f, 1f, 1f), false) }), "a depth-only or no-clear overlay camera");
        }

        [Test]
        public void PerspectiveFrustumUsesYfovAndAspect()
        {
            var c = FrustumMath.Corners(Vector3.zero, Vector3.forward, Vector3.up, false, 27.0 * Mathf.Deg2Rad, 0, 0, 2f, 1f);
            float halfH = Mathf.Tan(13.5f * Mathf.Deg2Rad);
            Assert.AreEqual(4, c.Length);
            Assert.AreEqual(1f, c[0].z, 1e-5f);
            Assert.AreEqual(halfH, Mathf.Abs(c[0].y), 1e-5f);
            Assert.AreEqual(2f * halfH, Mathf.Abs(c[0].x), 1e-5f);
        }

        [Test]
        public void OrthographicFrustumUsesMagnifications()
        {
            var c = FrustumMath.Corners(Vector3.zero, Vector3.forward, Vector3.up, true, 0, 0.97, 0.5, 1f, 2f);
            Assert.AreEqual(0.97f, c.Max(p => p.y), 1e-5f);
            Assert.AreEqual(0.5f, c.Max(p => p.x), 1e-5f);
            Assert.AreEqual(2f, c[0].z, 1e-5f);
        }

        [Test]
        public void GazeYawAndPitchAreSolverLocals()
        {
            var right = GazeMath.YawPitch(new Vector3(1f, 0f, 0f));
            Assert.AreEqual(Mathf.PI / 2f, right.Yaw, 1e-5f);
            Assert.AreEqual(0f, right.Pitch, 1e-5f);
            var up45 = GazeMath.YawPitch(new Vector3(0f, 1f, 1f).normalized);
            Assert.AreEqual(0f, up45.Yaw, 1e-5f);
            Assert.AreEqual(Mathf.PI / 4f, up45.Pitch, 1e-5f);
        }

        [Test]
        public void GazeAdapterSaturatesAtNinetyDegrees()
        {
            var o = GazeMath.Outputs(Mathf.PI / 4f, -Mathf.PI, 0.5f);
            Assert.AreEqual(0.25f, o.LookRight, 1e-5f);
            Assert.AreEqual(0f, o.LookLeft, 1e-5f);
            Assert.AreEqual(0f, o.LookUp, 1e-5f);
            Assert.AreEqual(0.5f, o.LookDown, 1e-5f, "clamped at 90°, times the weight");
        }

        [Test]
        public void PubcharHasNoneOfTheDefaultGazeNames()
        {
            var facts = SemanticDebugTestData.Facts("pubchar");
            var rows = GazeMath.Wiring(new[] { "lookLeft", "lookRight", "lookUp", "lookDown" }, facts.Expressions.Select(e => e.Name).ToList());
            Assert.AreEqual(4, rows.Count);
            Assert.IsTrue(rows.All(r => r.Index < 0 && r.Text.EndsWith("unresolved")));
        }

        [Test]
        public void WiringResolvesNamesToIndices()
        {
            var rows = GazeMath.Wiring(new[] { "lookLeft" }, new List<string> { "aa", "lookLeft" });
            Assert.AreEqual(1, rows[0].Index);
            Assert.AreEqual("lookLeft -> [1]", rows[0].Text);
        }

        private static FileFacts HintFile(string hint) => SemanticDebugTestData.Json(
            "\"cameras\":[{\"type\":\"perspective\",\"perspective\":{\"yfov\":0.5,\"znear\":0.1}}]," +
            "\"nodes\":[{\"name\":\"subject\"},{\"name\":\"cam\",\"extensions\":{\"KHR_node_camera_hint\":" + hint + "}}]");

        [Test]
        public void ValidHintHasNoSpecRows()
        {
            var file = HintFile("{\"role\":\"portrait\",\"camera\":0,\"targetNode\":0}");
            Assert.IsEmpty(CameraHintAudit.SpecChecks(file.CameraHints.Single(), file.CameraCount, file.NodeCount));
            Assert.IsEmpty(CameraHintAudit.SpecChecks(HintFile("{\"role\":\"portrait\"}").CameraHints.Single(), 1, 2));
        }

        [TestCase("{\"role\":\"portrait\",\"camera\":3}", "hint camera 3 is not a valid index into cameras (1) (CAM:60)")]
        [TestCase("{\"role\":\"portrait\",\"camera\":-1}", "hint camera -1 is not a valid index into cameras (1) (CAM:60)")]
        [TestCase("{\"role\":\"portrait\",\"camera\":99999999999}", "hint camera 99999999999 is not a valid index into cameras (1) (CAM:60)")]
        [TestCase("{\"role\":\"portrait\",\"camera\":\"0\"}", "hint camera \"0\" is not a valid index into cameras (1) (CAM:60)")]
        [TestCase("{\"role\":\"portrait\",\"targetNode\":7}", "targetNode 7 is not a valid index into nodes (2). No subject point (CAM:68)")]
        [TestCase("{\"role\":\"portrait\",\"targetNode\":1}", "targetNode 1 is the hint's own node. No subject point (CAM:68)")]
        public void InvalidHintIndicesAreSpecRows(string hint, string expected)
        {
            var file = HintFile(hint);
            var rows = CameraHintAudit.SpecChecks(file.CameraHints.Single(), file.CameraCount, file.NodeCount);
            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual(DebugClass.Violation, rows[0].Class);
            Assert.AreEqual(expected, rows[0].Text);
        }
    }
}
