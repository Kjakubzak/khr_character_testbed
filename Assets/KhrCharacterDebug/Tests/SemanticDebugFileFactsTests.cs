using System;
using System.IO;
using System.Linq;
using System.Text;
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
            { "pubchar", "pubchar_arkit", "proxy", "goblin", "SC-FacePlus", "SC-Body", "VH-Primitive" };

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
        public void MalformedJsonSaysWhy()
        {
            Assert.IsNull(FileFacts.Parse("{not json", "bad.gltf", null, out string error));
            StringAssert.StartsWith("not valid JSON", error);
            Assert.IsNull(FileFacts.Parse("[1,2]", "array.gltf", null, out error));
            Assert.AreEqual("the JSON is not an object", error);
            Assert.IsNull(FileFacts.FromGlb(Encoding.ASCII.GetBytes("version https://git-lfs.github.com/spec/v1\n"), "pointer.glb", out error));
            StringAssert.Contains("no glTF JSON", error);
            Assert.IsNotNull(FileFacts.Parse("{\"asset\":{\"version\":\"2.0\"}}", "ok.gltf", null, out error));
            Assert.IsNull(error);
        }

        [Test]
        public void HugeExpressionAnimationIndexIsNotAnError()
        {
            var facts = SemanticDebugTestData.Json(
                "\"animations\":[{\"name\":\"a\"}]," +
                "\"extensions\":{\"KHR_character_expression\":{\"expressions\":[{\"name\":\"x\",\"animation\":99999999999}," +
                "{\"name\":\"y\",\"animation\":-3},{\"name\":\"z\",\"animation\":123456789012345678901234567890}]}}");
            Assert.IsNotNull(facts);
            Assert.IsNull(facts.Expressions[0].T);
            Assert.IsNull(facts.Expressions[0].Animation, "not an int-sized index");
            Assert.AreEqual(-3, facts.Expressions[1].Animation);
            CollectionAssert.AreEqual(new long[] { -3, 99999999999 },
                facts.Summary()["animations"]["expression"].Select(t => (long)t).ToArray(), "Python keeps every integer index");
            CollectionAssert.AreEqual(new[] { 0 }, facts.Animations.Other);
        }

        [Test]
        public void HugeOrNegativeNodeAndCameraIndicesAreNotErrors()
        {
            var facts = SemanticDebugTestData.Json(
                "\"cameras\":[{\"type\":\"perspective\",\"perspective\":{\"yfov\":0.5,\"znear\":0.1}}]," +
                "\"nodes\":[{\"name\":\"n\",\"camera\":99999999999,\"extensions\":{\"KHR_node_camera_hint\":{\"role\":\"portrait\",\"camera\":99999999999,\"targetNode\":-1}}}]," +
                "\"animations\":[{\"channels\":[{\"sampler\":99999999999,\"target\":{\"node\":99999999999,\"path\":\"rotation\"}}]," +
                "\"extensions\":{\"KHR_character_reference_pose\":{\"poseType\":\"t_pose\"}}}]," +
                "\"extensions\":{\"KHR_character_skeleton_mapping\":{\"skeletalRigMappings\":{\"rig\":{\"hips\":{\"node\":99999999999},\"spine\":{\"node\":-1}}}}}");
            Assert.IsNotNull(facts);
            var hint = facts.CameraHints.Single();
            Assert.IsNull(hint.Projection);
            Assert.IsNull(hint.Camera);
            Assert.AreEqual(-1, hint.TargetNode);
            Assert.AreEqual(1, (int)facts.Summary()["referencePoses"]["items"][0]["targetNodes"]);
            Assert.IsTrue(facts.SkeletonSets.Single().Roles.All(r => r.NodeName == null));
            Assert.IsNull(facts.Camera(int.MaxValue));
        }

        [Test]
        public void NonNumericAccessorMaxGivesNoDuration()
        {
            var facts = SemanticDebugTestData.Json(
                "\"accessors\":[{\"max\":[\"abc\"]},{\"max\":[1.5]}]," +
                "\"animations\":[{\"samplers\":[{\"input\":1},{\"input\":0}],\"channels\":[{\"sampler\":0},{\"sampler\":1}]}]," +
                "\"extensions\":{\"KHR_character_expression\":{\"expressions\":[{\"name\":\"x\",\"animation\":0}]}}");
            Assert.IsNotNull(facts);
            Assert.IsNull(facts.Expressions.Single().T);
        }

        private static byte[] Glb(string json, int binLength)
        {
            byte[] j = Encoding.UTF8.GetBytes(json.PadRight((json.Length + 3) / 4 * 4));
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(0x46546C67u);
                w.Write(2u);
                w.Write((uint)(12 + 8 + j.Length + 8 + binLength));
                w.Write((uint)j.Length);
                w.Write(0x4E4F534Au);
                w.Write(j);
                w.Write((uint)binLength);
                w.Write(0x004E4942u);
                w.Write(new byte[binLength]);
                w.Flush();
                return ms.ToArray();
            }
        }

        [Test]
        public void FromFileReadsTheJsonChunkAndHashesOnlyWhenAsked()
        {
            string path = Path.Combine(Path.GetTempPath(), "khrdebug-" + Guid.NewGuid().ToString("N") + ".glb");
            byte[] bytes = Glb("{\"asset\":{\"version\":\"2.0\"},\"extensionsUsed\":[\"KHR_character\"]}", 4096);
            File.WriteAllBytes(path, bytes);
            var open = FileFacts.OpenRead;
            long read = 0;
            int opens = 0;
            try
            {
                FileFacts.OpenRead = p => { opens++; return new CountingStream(File.OpenRead(p), n => read += n); };
                var facts = FileFacts.FromFile(path, out string error);
                Assert.IsNull(error);
                Assert.IsTrue(facts.Designated);
                Assert.AreEqual(Path.GetFileName(path), facts.FileName);
                Assert.AreEqual(1, opens);
                Assert.Less(read, 4096, "the BIN chunk is not read");

                Assert.AreEqual(FileFacts.Sha256Of(bytes), facts.Sha256);
                Assert.AreEqual(2, opens, "the hash streams the file once, when first asked");
                Assert.AreEqual(FileFacts.Sha256Of(bytes), facts.Sha256);
                Assert.AreEqual(2, opens, "and is cached");
            }
            finally
            {
                FileFacts.OpenRead = open;
                File.Delete(path);
            }
        }

        [Test]
        public void FromFileReadFailuresAreReasonsWithoutThePath()
        {
            var open = FileFacts.OpenRead;
            try
            {
                FileFacts.OpenRead = p => throw new IOException("Sharing violation on path " + p);
                Assert.IsNull(FileFacts.FromFile(Path.Combine("secret", "dir", "x.glb"), out string error));
                Assert.AreEqual("the source file could not be read (IOException)", error);
                FileFacts.OpenRead = p => throw new FileNotFoundException("Could not find file " + p);
                Assert.IsNull(FileFacts.FromFile(Path.Combine("secret", "dir", "x.glb"), out error));
                Assert.AreEqual("the source file is missing", error);
            }
            finally
            {
                FileFacts.OpenRead = open;
            }
        }

        [Test]
        public void FromGlbDoesNotHashUntilAsked()
        {
            int before = FileFacts.HashesComputed;
            var facts = FileFacts.FromGlb(Glb("{\"asset\":{\"version\":\"2.0\"}}", 16), "x.glb", out _);
            Assert.AreEqual(before, FileFacts.HashesComputed);
            Assert.AreEqual(64, facts.Sha256.Length);
            Assert.AreEqual(before + 1, FileFacts.HashesComputed);
        }

        private sealed class CountingStream : Stream
        {
            private readonly Stream _inner;
            private readonly Action<int> _onRead;
            public CountingStream(Stream inner, Action<int> onRead) { _inner = inner; _onRead = onRead; }
            public override int Read(byte[] buffer, int offset, int count) { int n = _inner.Read(buffer, offset, count); _onRead(n); return n; }
            public override bool CanRead => true;
            public override bool CanSeek => _inner.CanSeek;
            public override bool CanWrite => false;
            public override long Length => _inner.Length;
            public override long Position { get => _inner.Position; set => _inner.Position = value; }
            public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
            public override void Flush() { }
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            protected override void Dispose(bool disposing) { if (disposing) _inner.Dispose(); base.Dispose(disposing); }
        }

        [Test]
        public void MappingSetPointersEscapeSlashAndTilde()
        {
            var facts = SemanticDebugTestData.Json(
                "\"nodes\":[{\"name\":\"hips\"}]," +
                "\"extensions\":{\"KHR_character_skeleton_mapping\":{\"skeletalRigMappings\":{\"acme/rig~1\":{\"hips\":{\"node\":0}}}}," +
                "\"KHR_character_expression_mapping\":{\"expressionSetMappings\":{\"a/b~c\":{}}}}");
            Assert.AreEqual("/extensions/KHR_character_skeleton_mapping/skeletalRigMappings/acme~1rig~01", facts.SkeletonSets.Single().Pointer);
            Assert.AreEqual("/extensions/KHR_character_expression_mapping/expressionSetMappings/a~1b~0c",
                (string)facts.Summary()["expressionMappings"]["items"][0]["pointer"]);
        }

        [Test]
        public void FileNameNeverCarriesADirectory()
        {
            var facts = FileFacts.Parse("{\"asset\":{\"version\":\"2.0\"}}", System.IO.Path.Combine("some", "dir", "x.gltf"));
            Assert.AreEqual("x.gltf", facts.FileName);
        }
    }
}
