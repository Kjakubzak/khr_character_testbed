using System.Linq;
using NUnit.Framework;
using KhrCharacterDebug;

namespace KhrCharacterDebug.Tests
{
    /// <summary>
    /// U-D1 provenance card rules: designation from the listing only, red only for cited MUSTs, Degraded names its
    /// cause, incomplete validation is grey information; plus the credit footer.
    /// </summary>
    public class SemanticDebugProvenanceTests
    {
        private static RuntimeFacts Hub(params (string, string)[] capabilities)
        {
            var facts = new RuntimeFacts { HasHub = true };
            foreach (var c in capabilities) facts.Capabilities.Add(c);
            return facts;
        }

        private static readonly PolicyFacts Passive = new PolicyFacts { HostPolicy = "Passive", Rig = "Humanoid" };

        [Test]
        public void ListedDesignationIsAFileRowCitingTheListingRule()
        {
            var file = SemanticDebugTestData.Json("\"extensionsUsed\":[\"KHR_character\"]");
            var rows = ProvenanceCard.Build(file, Hub(("Character", "Active")), Passive);
            var row = rows.Single(r => r.Text.Contains("listing-only designation"));
            Assert.AreEqual(CardColumn.File, row.Column);
            Assert.AreEqual(DebugClass.File, row.Class);
            StringAssert.Contains("CH:37", row.Text);
            Assert.IsFalse(rows.Any(r => r.Class == DebugClass.Violation));
        }

        [Test]
        public void TheListingIsNotCountedAsAnExtensionWithZeroObjects()
        {
            var file = SemanticDebugTestData.Json("\"extensionsUsed\":[\"KHR_character\",\"KHR_node_lookat_target\"]");
            var rows = ProvenanceCard.Build(file, Hub(("Character", "Active")), Passive);
            Assert.IsFalse(rows.Any(r => r.Text.StartsWith("KHR_character:")), "the designation row already states the listing");
            Assert.IsTrue(rows.Any(r => r.Text.StartsWith("KHR_node_lookat_target: 0 objects")));
        }

        [Test]
        public void LegacyObjectIsASpecViolationAndUnityIsLenient()
        {
            var file = SemanticDebugTestData.Json("\"extensions\":{\"KHR_character\":{}}");
            var rows = ProvenanceCard.Build(file, Hub(("Character", "Active")), Passive);
            var violation = rows.Single(r => r.Class == DebugClass.Violation);
            Assert.AreEqual(CardColumn.File, violation.Column);
            StringAssert.Contains("KHR_CHARACTER_LEGACY_OBJECT", violation.Text);
            StringAssert.Contains("CH:39,62", violation.Text);
            var lenient = rows.Single(r => r.Column == CardColumn.Unity && r.Text.Contains("legacy root object"));
            Assert.AreEqual(DebugClass.Derived, lenient.Class);
            StringAssert.Contains("lenient; not spec", lenient.Text);
        }

        [Test]
        public void LegacyObjectWithoutHubHasNoLenientRow()
        {
            var file = SemanticDebugTestData.Json("\"extensions\":{\"KHR_character\":{}}");
            var rows = ProvenanceCard.Build(file, new RuntimeFacts(), Passive);
            Assert.IsFalse(rows.Any(r => r.Text.Contains("legacy root object")));
        }

        [TestCase("KHR_node_camera_hint", "CAM:31")]
        [TestCase("KHR_node_visibility_hint", "NVH:34")]
        [TestCase("KHR_mesh_primitive_visibility_hint", "PVH:32")]
        public void HintInRequiredIsAProhibitedRequirementChip(string hint, string specRef)
        {
            var file = SemanticDebugTestData.Json(
                $"\"extensionsUsed\":[\"KHR_character\",\"{hint}\"],\"extensionsRequired\":[\"{hint}\"]");
            var row = ProvenanceCard.Build(file, Hub(("Character", "Active")), Passive)
                .Single(r => r.Class == DebugClass.Violation);
            StringAssert.Contains("PROHIBITED_EXTENSION_REQUIRED", row.Text);
            StringAssert.Contains(hint, row.Text);
            StringAssert.Contains(specRef, row.Text);
        }

        [Test]
        public void NotDesignatedFileSaysSoWithoutRed()
        {
            var file = SemanticDebugTestData.Json("\"extensionsUsed\":[\"KHR_node_visibility_hint\"]");
            var rows = ProvenanceCard.Build(file, new RuntimeFacts(), Passive);
            Assert.IsTrue(rows.Any(r => r.Column == CardColumn.File && r.Text.Contains("not designated")));
            Assert.IsFalse(rows.Any(r => r.Class == DebugClass.Violation));
        }

        [Test]
        public void IncompleteValidationIsGreyInformationNeverRed()
        {
            var file = SemanticDebugTestData.Json("\"extensionsUsed\":[\"KHR_character\"]");
            var unity = Hub(("Character", "Active"), ("Expression", "Active"));
            unity.ValidationIncompleteReasons.Add("reason one");
            unity.ValidationIncompleteReasons.Add("reason two");
            var rows = ProvenanceCard.Build(file, unity, Passive);
            var row = rows.Single(r => r.Text.StartsWith("UnityGLTF could not fully validate"));
            Assert.AreEqual(DebugClass.Absent, row.Class);
            StringAssert.Contains("reason one; reason two", row.Text);
            Assert.IsFalse(rows.Any(r => r.Class == DebugClass.Violation));
        }

        [Test]
        public void PolicyColumnNamesHostPolicyPluginFlagsAndAvatar()
        {
            var file = SemanticDebugTestData.Json("\"extensionsUsed\":[\"KHR_character\"]");
            var policy = new PolicyFacts
            {
                HostPolicy = "LegacyControllerWithAutoPlaySuppression", Rig = "Humanoid",
                CreateExpressionController = true, SuppressAutoPlay = true,
            };
            var rows = ProvenanceCard.Build(file, Hub(("Character", "Active")), policy)
                .Where(r => r.Column == CardColumn.Policy).ToList();
            Assert.IsTrue(rows.All(r => r.Class == DebugClass.Policy));
            Assert.IsTrue(rows.Any(r => r.Text.Contains("LegacyControllerWithAutoPlaySuppression")));
            Assert.IsTrue(rows.Any(r => r.Text.Contains("auto-play suppression: on")));
            Assert.IsTrue(rows.Any(r => r.Text == "Avatar built: no"));
        }

        [Test]
        public void PassivePolicySaysNothingWritesTheScene()
        {
            var file = SemanticDebugTestData.Json("\"extensionsUsed\":[\"KHR_character\"]");
            var rows = ProvenanceCard.Build(file, Hub(("Character", "Active")), Passive);
            Assert.IsTrue(rows.Any(r => r.Column == CardColumn.Policy && r.Text.Contains("Passive: no expression writer installed")));
        }

        [Test]
        public void CapabilityStatusesAreUnityRows()
        {
            var file = SemanticDebugTestData.Json("\"extensionsUsed\":[\"KHR_character\"]");
            var rows = ProvenanceCard.Build(file, Hub(("Character", "Active"), ("CameraHint", "Active")), Passive);
            var row = rows.Single(r => r.Text.StartsWith("CameraHint:"));
            Assert.AreEqual(CardColumn.Unity, row.Column);
            Assert.AreEqual(DebugClass.Derived, row.Class);
        }

        // ── Degraded causes (RA M8) ───────────────────────────────────────

        private const string BodyMapping =
            "\"nodes\":[{\"name\":\"root\"},{\"name\":\"hips\"}]," +
            "\"extensionsUsed\":[\"KHR_character\",\"KHR_character_skeleton_mapping\"]," +
            "\"extensions\":{\"KHR_character_skeleton_mapping\":{\"skeletalRigMappings\":{\"rig\":{\"hips\":{\"node\":NODE}}}}}";

        [Test]
        public void DegradedByAMissingNodeIsAFileViolation()
        {
            var file = SemanticDebugTestData.Json(BodyMapping.Replace("NODE", "9"));
            var unity = Hub(("SkeletonMapping", "Degraded"));
            unity.HasSkeletonMap = true;
            unity.ResolvedBones = 0;
            unity.MappingReportValid = false;
            var causes = DegradedCauses.Explain(file, unity);
            Assert.AreEqual(DegradedCause.MissingNode, causes[0].Cause);
            Assert.AreEqual(DebugClass.Violation, causes[0].Class);
            StringAssert.Contains("SK:63", causes[0].Text);
            StringAssert.Contains("core glTF", causes[0].Text);
            StringAssert.Contains("node 9", causes[0].Text);
            Assert.IsFalse(causes.Any(c => c.Cause == DegradedCause.ResolutionInvalid), "the invalid report is explained by the missing node");
        }

        [Test]
        public void DegradedByNoBonesIsAUnityWarning()
        {
            var file = SemanticDebugTestData.Json(BodyMapping.Replace("NODE", "1"));
            var unity = Hub(("SkeletonMapping", "Degraded"));
            unity.HasSkeletonMap = true;
            unity.ResolvedBones = 0;
            var cause = DegradedCauses.Explain(file, unity).Single();
            Assert.AreEqual(DegradedCause.NoBonesResolved, cause.Cause);
            Assert.AreEqual(DebugClass.Warning, cause.Class);
            StringAssert.StartsWith("UnityGLTF says", cause.Text);
        }

        [Test]
        public void DegradedByAMissingHumanoidRoleSaysTheSpecRequiresNoRole()
        {
            var file = SemanticDebugTestData.Json(BodyMapping.Replace("NODE", "1"));
            var unity = Hub(("SkeletonMapping", "Degraded"));
            unity.HasSkeletonMap = true;
            unity.ResolvedBones = 18;
            unity.MissingRequiredRoles.Add("leftFoot");
            var cause = DegradedCauses.Explain(file, unity).Single();
            Assert.AreEqual(DegradedCause.HumanoidRoleMissing, cause.Cause);
            Assert.AreEqual(DebugClass.Warning, cause.Class);
            StringAssert.Contains("leftFoot", cause.Text);
            StringAssert.Contains("the spec requires no role (SK:68)", cause.Text);
        }

        [Test]
        public void ActiveSkeletonHasNoCause()
        {
            var file = SemanticDebugTestData.Json(BodyMapping.Replace("NODE", "1"));
            var unity = Hub(("SkeletonMapping", "Active"));
            unity.HasSkeletonMap = true;
            unity.ResolvedBones = 19;
            Assert.IsEmpty(DegradedCauses.Explain(file, unity));
        }

        [Test]
        public void DegradedCardRowCarriesItsCause()
        {
            var file = SemanticDebugTestData.Json(BodyMapping.Replace("NODE", "1"));
            var unity = Hub(("Character", "Active"), ("SkeletonMapping", "Degraded"));
            unity.HasSkeletonMap = true;
            unity.ResolvedBones = 18;
            unity.MissingRequiredRoles.Add("leftFoot");
            var rows = ProvenanceCard.Build(file, unity, Passive);
            Assert.IsTrue(rows.Any(r => r.Text.StartsWith("SkeletonMapping: Degraded")));
            Assert.IsTrue(rows.Any(r => r.Class == DebugClass.Warning && r.Text.Contains("leftFoot")));
        }

        // ── Credits ─────────────────────────────────────────────────────

        [Test]
        public void FooterListsCharacterThenMotionCreditsOnce()
        {
            var lines = DebugCredits.Footer(
                new[] { "Character: a by Someone, CC BY-SA 4.0", null, "", "Character: a by Someone, CC BY-SA 4.0" },
                new[] { "CMU_02_01", "CMU_143_29", "Neutral_ID", "dance" });
            CollectionAssert.AreEqual(new[]
            {
                "Character: a by Someone, CC BY-SA 4.0",
                DebugCredits.CmuMotion,
                DebugCredits.HundredStyleMotion,
            }, lines);
        }

        [TestCase("CMU_02_01", DebugCredits.CmuMotion)]
        [TestCase("Neutral_FW", DebugCredits.HundredStyleMotion)]
        [TestCase("dance", null)]
        [TestCase("cmu_lowercase", null)]
        [TestCase(null, null)]
        public void MotionCreditFollowsTheClipPrefix(string clip, string expected)
        {
            Assert.AreEqual(expected, DebugCredits.MotionCreditFor(clip));
        }

        [Test]
        public void AssetCopyrightIsTheFileCredit()
        {
            var file = FileFacts.Parse("{\"asset\":{\"version\":\"2.0\",\"copyright\":\"(c) Someone, CC0\"}}", "x.gltf");
            Assert.AreEqual("(c) Someone, CC0", file.AssetCopyright);
            Assert.IsNull(SemanticDebugTestData.Json(null).AssetCopyright);
        }

        [Test]
        public void SourceThatDidNotParseIsAToolWarningWithTheReason()
        {
            var rows = ProvenanceCard.Build(null, new RuntimeFacts(), new PolicyFacts(), "not valid JSON (line 1)");
            var row = rows.Single(r => r.Column == CardColumn.File);
            Assert.AreEqual(DebugClass.Warning, row.Class);
            Assert.AreEqual("source JSON did not parse: not valid JSON (line 1)", row.Text);
            Assert.IsFalse(rows.Any(r => r.Text.StartsWith("No source JSON supplied")));
        }

        private const string HealthFile =
            "\"nodes\":[{\"name\":\"root\"},{\"name\":\"hips\"},{\"name\":\"cam\",\"extensions\":{\"KHR_node_camera_hint\":{\"role\":\"portrait\"}}}]," +
            "\"extensionsUsed\":[\"KHR_character\",\"KHR_character_expression\",\"KHR_character_skeleton_mapping\",\"KHR_node_camera_hint\"]," +
            "\"extensions\":{\"KHR_character_expression\":{\"expressions\":[{\"name\":\"aa\"},{\"name\":\"oh\"}]}," +
            "\"KHR_character_skeleton_mapping\":{\"skeletalRigMappings\":{\"rig\":{\"hips\":{\"node\":1},\"spine\":{\"node\":9}}}}}";

        [Test]
        public void EveryCapabilityHasAWhyChainEndingInItsFileFact()
        {
            var file = SemanticDebugTestData.Json(HealthFile);
            var unity = Hub(("Character", "Active"), ("Expression", "Active"), ("SkeletonMapping", "Degraded"),
                ("CameraHint", "Inert"), ("ReferencePose", "Inert"));
            unity.HasSkeletonMap = true;
            unity.ResolvedBones = 1;
            unity.MissingRequiredRoles.Add("Spine");
            var chains = ProvenanceCard.WhyChains(file, unity);
            CollectionAssert.AreEqual(new[] { "Character", "Expression", "SkeletonMapping", "CameraHint", "ReferencePose" },
                chains.Select(c => c.Capability).ToArray());
            foreach (var chain in chains)
            {
                Assert.AreEqual(CardColumn.Unity, chain.Steps[0].Column, chain.Capability + ": the status comes first");
                Assert.AreEqual($"{chain.Capability}: {chain.Status}", chain.Steps[0].Text);
                Assert.AreEqual(DebugClass.File, chain.Steps.Last().Class, chain.Capability + ": the chain ends at the file");
                Assert.GreaterOrEqual(chain.Steps.Count, 3, chain.Capability + ": status, cause, file fact");
            }
            Assert.AreEqual("from the file: KHR_character_expression in extensionsUsed, 2 expression entries",
                chains[1].Steps.Last().Text);
            var skeleton = chains[2].Steps.Select(r => r.Text).ToList();
            Assert.IsTrue(skeleton.Contains(ProvenanceCard.RoleGapsBelow), "role gaps point at the Missing roles block");
            Assert.IsFalse(skeleton.Any(t => t.Contains("SK:63") || t.Contains("SK:68")), "and are not repeated in the chain");
            Assert.AreEqual("from the file: KHR_character_skeleton_mapping in extensionsUsed, 1 set, 2 roles", skeleton.Last());
            var camera = chains[3].Steps.Select(r => r.Text).ToList();
            Assert.AreEqual("UnityGLTF built no CameraHintSet", camera[1]);
            Assert.AreEqual("from the file: KHR_node_camera_hint in extensionsUsed, 1 hint", camera.Last());
            Assert.AreEqual("from the file: KHR_character_reference_pose is not in extensionsUsed", chains[4].Steps.Last().Text);
        }

        [Test]
        public void WithoutSourceJsonTheChainSaysTheFileFactIsUnknown()
        {
            var chains = ProvenanceCard.WhyChains(null, Hub(("Expression", "Active")));
            Assert.AreEqual(DebugClass.Absent, chains.Single().Steps.Last().Class);
            StringAssert.StartsWith("file fact unknown", chains.Single().Steps.Last().Text);
        }

        [Test]
        public void MissingRolesListTheAdapterAndFileGaps()
        {
            var file = SemanticDebugTestData.Json(HealthFile);
            var unity = Hub(("SkeletonMapping", "Degraded"));
            unity.HasSkeletonMap = true;
            unity.MissingRequiredRoles.Add("Spine");
            var rows = ProvenanceCard.MissingRoles(file, unity);
            Assert.IsTrue(rows.Any(r => r.Class == DebugClass.Warning && r.Text == "Unity Humanoid adapter needs Spine; the spec requires no role (SK:68)"));
            Assert.IsTrue(rows.Any(r => r.Class == DebugClass.Violation && r.Text.Contains("'spine'")));
            var clean = ProvenanceCard.MissingRoles(SemanticDebugTestData.Json(HealthFile.Replace("9}", "0}")), Hub(("SkeletonMapping", "Active")));
            Assert.AreEqual("missing roles: none", clean.Single().Text);
        }

        [Test]
        public void TheExpandedCardStatesEachCauseOnce()
        {
            var file = SemanticDebugTestData.Json(HealthFile);
            var unity = Hub(("SkeletonMapping", "Degraded"));
            unity.HasSkeletonMap = true;
            unity.ResolvedBones = 0;
            unity.MissingRequiredRoles.Add("Spine");
            var card = ProvenanceCard.Expanded(file, unity, Passive);
            var texts = card.Card.Concat(card.Chains.SelectMany(c => c.Steps)).Concat(card.MissingRoles).Select(r => r.Text).ToList();
            foreach (var text in texts.Where(t => t.Contains("SK:") || t.StartsWith("UnityGLTF says")))
                Assert.AreEqual(1, texts.Count(t => t == text), text);
            Assert.IsTrue(texts.Contains("UnityGLTF says no bones resolved from the skeleton mapping"), "a non-role cause stays in the chain");
            Assert.IsTrue(card.MissingRoles.Any(r => r.Text.Contains("needs Spine")));
        }

        [TestCase(true, true, "UnityGLTF built the ExpressionResponseSet and an ExpressionController")]
        [TestCase(true, false, "UnityGLTF built the ExpressionResponseSet")]
        [TestCase(false, true, "UnityGLTF built no ExpressionResponseSet; the ExpressionController alone makes this Active")]
        public void ExpressionCapabilityCausesNameWhatMadeThemActive(bool responses, bool controller, string expected)
        {
            var unity = Hub(("Expression", "Active"));
            unity.HasResponseSet = responses;
            unity.HasExpressionController = controller;
            Assert.AreEqual(expected, ProvenanceCard.WhyChains(null, unity).Single().Steps[1].Text);
        }

        [Test]
        public void AnInertExpressionCapabilityHasNeitherComponent()
        {
            Assert.AreEqual("UnityGLTF built neither an ExpressionResponseSet nor an ExpressionController",
                ProvenanceCard.WhyChains(null, Hub(("Mapping", "Inert"))).Single().Steps[1].Text);
        }
    }
}
