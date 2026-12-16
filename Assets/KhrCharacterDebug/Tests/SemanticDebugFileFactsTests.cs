using System.Linq;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using KhrCharacterDebug;

namespace KhrCharacterDebug.Tests
{
    /// <summary>
    /// <see cref="FileFacts"/> reads the FILE and SPEC-CALC layers straight from the glTF JSON. Its X-1 summary must
    /// equal the vendored goldens (made by the reference summariser) for the same bytes.
    /// </summary>
    public class SemanticDebugFileFactsTests
    {
        private static readonly string[] Ignored = { "tool", "file", "derived", "policy", "events", SemanticDebugTestData.RedactedKey };

        public static readonly string[] GoldenNames =
            { "pubchar", "pubchar_arkit", "proxy", "SC-FacePlus", "SC-Body", "VH-Primitive" };

        [TestCaseSource(nameof(GoldenNames))]
        public void SummaryEqualsTheGolden(string name)
        {
            var golden = SemanticDebugTestData.Golden(name);
            var facts = SemanticDebugTestData.Facts(name);
            var summary = facts.Summary();
            SemanticDebugTestData.ApplyRedactions(golden, summary);

            Assert.AreEqual(golden["file"]["name"].ToString(), facts.FileName);
            Assert.AreEqual(golden["file"]["sha256"].ToString(), facts.Sha256, "the fixture changed since the golden was made");
            foreach (var property in golden.Properties())
            {
                if (Ignored.Contains(property.Name)) continue;
                Assert.IsTrue(JToken.DeepEquals(property.Value, summary[property.Name]),
                    $"{name}: section '{property.Name}' differs.\nexpected {property.Value.ToString().Substring(0, System.Math.Min(400, property.Value.ToString().Length))}\nactual   {summary[property.Name]?.ToString().Substring(0, System.Math.Min(400, summary[property.Name].ToString().Length))}");
            }
            Assert.AreEqual("unity", (string)summary["tool"]);
            Assert.AreEqual("khr-character-semantics/1", (string)summary["schema"]);
        }

        [Test]
        public void RedactionNullsOnlyTheListedPaths()
        {
            var golden = JObject.Parse("{\"_redacted\":[\"skeletonMappings.items[].roles[].nodeName\"]," +
                "\"skeletonMappings\":{\"items\":[{\"set\":\"s\",\"roles\":[{\"role\":\"hips\",\"node\":1,\"nodeName\":null}]}]}}");
            var actual = JObject.Parse("{\"skeletonMappings\":{\"items\":[{\"set\":\"s\",\"roles\":[{\"role\":\"hips\",\"node\":1,\"nodeName\":\"Hips\"}]}]}," +
                "\"cameraHints\":{\"items\":[{\"nodeName\":\"cam\"}]}}");
            SemanticDebugTestData.ApplyRedactions(golden, actual);
            Assert.IsTrue(JToken.DeepEquals(golden["skeletonMappings"], actual["skeletonMappings"]));
            Assert.AreEqual("cam", (string)actual["cameraHints"]["items"][0]["nodeName"]);
        }

        [Test]
        public void PubcharFactsMatchTheKnownFile()
        {
            var facts = SemanticDebugTestData.Facts("pubchar");
            Assert.IsTrue(facts.Listed);
            Assert.IsTrue(facts.Designated);
            Assert.IsFalse(facts.LegacyObject);
            Assert.AreEqual(201, facts.Animations.Total);
            Assert.AreEqual(188, facts.Animations.Expression.Count);
            CollectionAssert.AreEqual(new[] { 199, 200 }, facts.Animations.ReferencePose);
            Assert.AreEqual(11, facts.Animations.Other.Count);
            Assert.AreEqual("face_expression", facts.Animations.OtherNames[0]);
            Assert.AreEqual(188, facts.Expressions.Count);
            CollectionAssert.AreEqual(new[] { 70, 72 },
                facts.Expressions.Where(e => e.Suppressions.Count > 0).Select(e => e.Index).ToArray());

            Assert.AreEqual(3, facts.CameraHints.Count);
            var portrait = facts.CameraHints.Single(h => h.Role == "portrait");
            Assert.AreEqual(7, portrait.Node);
            Assert.AreEqual(2, portrait.Camera);
            Assert.AreEqual(6, portrait.TargetNode);
            Assert.IsNull(portrait.NodeCamera);
            var fullBody = facts.CameraHints.Single(h => h.Role == "full_body");
            Assert.AreEqual("orthographic", fullBody.Projection);
            Assert.AreEqual(0.970, facts.Camera(1).Ymag.Value, 0.001);
            Assert.AreEqual(27.0, facts.Camera(0).Yfov.Value * 180.0 / System.Math.PI, 0.01);
            Assert.AreEqual(27.0, facts.Camera(2).Yfov.Value * 180.0 / System.Math.PI, 0.01);
            Assert.IsEmpty(facts.Issues);
        }

        [Test]
        public void ExtensionCountsShowTheListingOnlyDesignation()
        {
            var facts = SemanticDebugTestData.Facts("pubchar");
            Assert.AreEqual(0, facts.ExtensionObjectCount("KHR_character"), "pubchar designates by listing only");
            Assert.AreEqual(3, facts.ExtensionObjectCount("KHR_node_camera_hint"));
            Assert.AreEqual(1, facts.ExtensionObjectCount("KHR_node_lookat_target"));
            Assert.AreEqual(2, facts.ExtensionObjectCount("KHR_character_expression_suppression"));
            Assert.AreEqual(2, facts.ExtensionObjectCount("KHR_character_reference_pose"));
            Assert.AreEqual(facts.Expressions.Count(e => e.Kinds.Contains("morphtarget")),
                facts.ExtensionObjectCount("KHR_character_expression_morphtarget"));
        }

        [Test]
        public void LegacyRootObjectWithoutListingIsNotADesignation()
        {
            var facts = SemanticDebugTestData.Json("\"extensions\":{\"KHR_character\":{}}");
            Assert.IsFalse(facts.Listed);
            Assert.IsFalse(facts.Designated);
            Assert.IsTrue(facts.LegacyObject);
            var issue = facts.Issues.Single();
            Assert.AreEqual("KHR_CHARACTER_LEGACY_OBJECT", issue.Code);
            Assert.AreEqual("/extensions/KHR_character", issue.Pointer);
        }

        [TestCase("KHR_node_camera_hint")]
        [TestCase("KHR_node_visibility_hint")]
        [TestCase("KHR_mesh_primitive_visibility_hint")]
        public void HintExtensionInRequiredIsAProhibitedRequirement(string hint)
        {
            var facts = SemanticDebugTestData.Json(
                $"\"extensionsUsed\":[\"KHR_character\",\"{hint}\"],\"extensionsRequired\":[\"{hint}\"]");
            var issue = facts.Issues.Single();
            Assert.AreEqual("PROHIBITED_EXTENSION_REQUIRED", issue.Code);
            Assert.AreEqual(hint, issue.Message);
            Assert.AreEqual("/extensionsRequired", issue.Pointer);
        }

        [Test]
        public void HintOnlyFileIsNotDesignatedAndHasNoIssues()
        {
            var facts = SemanticDebugTestData.Facts("VH-Primitive");
            Assert.IsFalse(facts.Designated);
            Assert.IsEmpty(facts.Issues);
        }

        [Test]
        public void LookAtMarkerMembersNeverOverwriteTheFixedKeys()
        {
            var facts = SemanticDebugTestData.Json(
                "\"nodes\":[{\"name\":\"eye_target\",\"extensions\":{\"KHR_node_lookat_target\":" +
                "{\"node\":99,\"nodeName\":\"spoof\",\"pointer\":\"/x\",\"hint\":\"ACME\"}}}]");
            var marker = facts.LookAtMarkers.Single();
            Assert.AreEqual(0, marker.Node);
            Assert.AreEqual("eye_target", marker.NodeName);
            Assert.AreEqual("/nodes/0/extensions/KHR_node_lookat_target", marker.Pointer);
            Assert.AreEqual("ACME", marker.Hint);
        }

        [Test]
        public void MalformedJsonGivesNoFacts()
        {
            Assert.IsNull(FileFacts.Parse("{not json", "bad.gltf"));
            Assert.IsNull(FileFacts.FromGlb(System.Text.Encoding.ASCII.GetBytes("version https://git-lfs.github.com/spec/v1\n"), "pointer.glb"));
        }

        [Test]
        public void FileNameNeverCarriesADirectory()
        {
            var facts = FileFacts.Parse("{\"asset\":{\"version\":\"2.0\"}}", System.IO.Path.Combine("some", "dir", "x.gltf"));
            Assert.AreEqual("x.gltf", facts.FileName);
        }
    }
}
