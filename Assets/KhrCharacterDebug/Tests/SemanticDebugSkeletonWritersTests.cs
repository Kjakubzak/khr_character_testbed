using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using KhrCharacterDebug;

namespace KhrCharacterDebug.Tests
{
    /// <summary>U-D6 role rows (file role → node ↔ Unity Humanoid bone) and the U-D7 writers strip.</summary>
    public class SemanticDebugSkeletonWritersTests
    {
        [TestCase("hips", "Hips")]
        [TestCase("leftUpperArm", "LeftUpperArm")]
        [TestCase("RIGHTTOES", "RightToes")]
        [TestCase("leftThumbProximal", null)]
        [TestCase("tail", null)]
        public void UnityGltfHumanoidBonesCoverItsTwentyFiveRoles(string role, string bone)
        {
            Assert.AreEqual(bone, SkeletonRoles.HumanoidBone(role));
        }

        [TestCase("leftEye", true)]
        [TestCase("RightEye", true)]
        [TestCase("jaw", true)]
        [TestCase("head", false)]
        public void EyesAndJawAreLeftOutOfTheHumanoid(string role, bool excluded)
        {
            Assert.AreEqual(excluded, SkeletonRoles.ExcludedFromHumanoid(role));
        }

        [Test]
        public void SCBodyRowsNameRoleNodeAndFileName()
        {
            var facts = SemanticDebugTestData.Facts("SC-Body");
            var rows = SkeletonRoles.Rows(facts.SkeletonSets[0], "unity_humanoid_v1", new HashSet<string> { "hips", "spine" }, avatarBuilt: true);
            Assert.AreEqual(19, rows.Count);
            var hips = rows[0];
            Assert.AreEqual("hips · n1 · \"Hips\"", hips.FileText);
            Assert.IsTrue(hips.Selected);
            Assert.AreEqual("selected · HumanBodyBones.Hips", hips.UnityText);
            var neck = rows.Single(r => r.Role == "neck");
            Assert.IsFalse(neck.Selected);
            Assert.AreEqual("not resolved by UnityGLTF", neck.UnityText);
        }

        [Test]
        public void WithoutAnAvatarNoHumanoidBoneIsClaimed()
        {
            var set = new SkeletonSetFact { Set = "rig", Roles = { new RoleFact { Role = "hips", Node = 3, NodeName = "Hips" } } };
            var row = SkeletonRoles.Rows(set, "rig", new HashSet<string> { "hips" }, avatarBuilt: false).Single();
            Assert.AreEqual("selected", row.UnityText, "the set line says once that no Avatar was built");
        }

        [Test]
        public void TheSetLineSaysOnceWhatTheAdapterDidWithTheSet()
        {
            var set = new SkeletonSetFact { Set = "rig", Roles = { new RoleFact { Role = "hips", Node = 3, NodeName = "Hips" } } };
            Assert.AreEqual("Humanoid adapter: selected this set (no Avatar built)", SkeletonRoles.SetLine(set, "rig", avatarBuilt: false));
            Assert.AreEqual("Humanoid adapter: selected this set (Avatar built)", SkeletonRoles.SetLine(set, "rig", avatarBuilt: true));
            Assert.AreEqual("Humanoid adapter: set not selected", SkeletonRoles.SetLine(set, "other", avatarBuilt: true));
        }

        [Test]
        public void RoleCellsAreShortEnoughForOneLine()
        {
            var facts = SemanticDebugTestData.Facts("SC-Body");
            foreach (bool built in new[] { true, false })
            {
                foreach (var row in SkeletonRoles.Rows(facts.SkeletonSets[0], "unity_humanoid_v1", new HashSet<string> { "hips", "spine", "leftUpperArm" }, built))
                    Assert.LessOrEqual(row.UnityText.Length, 44, row.UnityText);
                var eyes = new SkeletonSetFact { Set = "rig", Roles = { new RoleFact { Role = "jaw", Node = 7 }, new RoleFact { Role = "leftEye", Node = 8 } } };
                foreach (var row in SkeletonRoles.Rows(eyes, "rig", new HashSet<string> { "jaw", "leftEye" }, built))
                    Assert.LessOrEqual(row.UnityText.Length, 44, row.UnityText);
            }
        }

        [Test]
        public void ExcludedRolesSayItIsUnitysChoice()
        {
            var set = new SkeletonSetFact { Set = "rig", Roles = { new RoleFact { Role = "jaw", Node = 7, NodeName = "Jaw" } } };
            var row = SkeletonRoles.Rows(set, "rig", new HashSet<string> { "jaw" }, avatarBuilt: true).Single();
            Assert.IsTrue(row.Excluded);
            StringAssert.Contains("excluded (UNITY choice)", row.UnityText);
        }

        [Test]
        public void RowsOfAnUnselectedSetSaySo()
        {
            var set = new SkeletonSetFact { Set = "other", Roles = { new RoleFact { Role = "hips", Node = 3, NodeName = "Hips" } } };
            Assert.AreEqual("set not selected", SkeletonRoles.Rows(set, "rig", new HashSet<string>(), true).Single().UnityText);
        }

        [Test]
        public void SelectionLineCitesTheRule()
        {
            Assert.AreEqual("adapter selected 'unity_humanoid_v1' (most associations): UnityGLTF choice",
                SkeletonRoles.SelectionLine("unity_humanoid_v1"));
            Assert.AreEqual("no mapping set selected", SkeletonRoles.SelectionLine(null));
        }

        // ── Writers strip ───────────────────────────────────────────────

        [Test]
        public void BannerCitesThePlaybackLines()
        {
            StringAssert.Contains("UnityGLTF plays clip 0 by default (UNITY)", WritersStrip.Banner);
            StringAssert.Contains("EX:121", WritersStrip.Banner);
            StringAssert.Contains("RP:115", WritersStrip.Banner);
        }

        [Test]
        public void ShowcaseSuppressionStillPlaysAnOrdinaryClipZero()
        {
            var rows = WritersStrip.Rows(new WriterFacts
            {
                HasAnimation = true, DefaultClip = "face_expression", PlayingClips = { "face_expression" },
                SuppressAutoPlay = true, NonPlaybackClips = { "brow_inner_L_locXneg" },
            });
            var row = rows.Single(r => r.Text.StartsWith("auto-play suppression: on"));
            Assert.AreEqual(DebugClass.Policy, row.Class);
            StringAssert.Contains("clip 0 'face_expression' is an ordinary animation, so it still plays", row.Text);
            Assert.IsTrue(rows.Any(r => r.Class == DebugClass.Derived && r.Text == "Animation: default clip 0 'face_expression' set by UnityGLTF"));
            Assert.IsTrue(rows.Any(r => r.Class == DebugClass.Policy && r.Text == "playing: face_expression (this scene keeps it)"));
        }

        [Test]
        public void SuppressedExpressionClipDoesNotAutoPlay()
        {
            var rows = WritersStrip.Rows(new WriterFacts
            {
                HasAnimation = true, DefaultClip = "brow", SuppressAutoPlay = true, NonPlaybackClips = { "brow" },
            });
            StringAssert.Contains("so it does not auto-play", rows.Single(r => r.Text.StartsWith("auto-play suppression: on")).Text);
            Assert.IsTrue(rows.Any(r => r.Text == WritersStrip.NotPlaying));
        }

        [Test]
        public void AnOrdinaryClipZeroThatIsNotPlayingIsNotSaidToPlay()
        {
            var facts = new WriterFacts
            {
                HasAnimation = true, DefaultClip = "face_expression", SuppressAutoPlay = true, NonPlaybackClips = { "brow_inner_L_locXneg" },
            };
            var rows = WritersStrip.Rows(facts);
            var row = rows.Single(r => r.Text.StartsWith("auto-play suppression: on"));
            StringAssert.DoesNotContain("still plays", row.Text);
            StringAssert.Contains("clip 0 'face_expression' is an ordinary animation, which suppression leaves alone; it is not playing now", row.Text);
            Assert.IsTrue(rows.Any(r => r.Class == DebugClass.Policy && r.Text == WritersStrip.NotPlaying));
            Assert.IsFalse(rows.Any(r => r.Text == "stopped"));
        }

        [Test]
        public void StopIsOfferedOnlyWhileAClipPlays()
        {
            Assert.IsTrue(WritersStrip.OffersStop(new WriterFacts { HasAnimation = true, PlayingClips = { "dance" } }));
            Assert.IsFalse(WritersStrip.OffersStop(new WriterFacts { HasAnimation = true, DefaultClip = "dance" }));
            Assert.IsFalse(WritersStrip.OffersStop(new WriterFacts()));
        }

        [Test]
        public void TheBannerLeavesPlaybackToTheScene()
        {
            StringAssert.DoesNotContain("this scene keeps it", WritersStrip.Banner);
            StringAssert.Contains("whether it plays is this scene's choice (POLICY)", WritersStrip.Banner);
        }

        [Test]
        public void RetargetedClipsBringTheirMotionCredit()
        {
            var rows = WritersStrip.Rows(new WriterFacts { HasAnimation = true, DefaultClip = "CMU_02_01", PlayingClips = { "CMU_02_01" } });
            var credit = rows.Single(r => r.Class == DebugClass.Credit);
            Assert.AreEqual(DebugCredits.CmuMotion, credit.Text);
        }

        [Test]
        public void ControllerRowCountsComposedPropertiesNotExpressions()
        {
            var rows = WritersStrip.Rows(new WriterFacts
            {
                HasController = true, OwnershipMode = "Standalone", InputMode = "direct", ComposedProperties = 12,
            });
            Assert.IsTrue(rows.Any(r => r.Class == DebugClass.Policy && r.Text == "ExpressionController: OwnershipMode Standalone, input direct"));
            Assert.IsTrue(rows.Any(r => r.Class == DebugClass.Derived && r.Text == "applicator writes 12 composed properties"));
        }

        [Test]
        public void GazeAndAnimatorRowsAppearWhenPresent()
        {
            var rows = WritersStrip.Rows(new WriterFacts { HasGaze = true, GazeMode = "CustomTarget", HasAnimator = true, AnimatorHuman = true });
            Assert.IsTrue(rows.Any(r => r.Text == "GazeSolver: mode CustomTarget"));
            Assert.IsTrue(rows.Any(r => r.Text == "Animator: no controller, humanoid Avatar"));
        }

        [Test]
        public void AnimationRiggingConstraintsAreThisAppsWriters()
        {
            const string line = "Animation Rigging: MultiAimConstraint writes \"head\" (weight 1.00), added by this app";
            var rows = WritersStrip.Rows(new WriterFacts { RigConstraints = { line } });
            var row = rows.Single();
            Assert.AreEqual(DebugClass.Policy, row.Class);
            Assert.AreEqual(CardColumn.Policy, row.Column);
            Assert.AreEqual(line, row.Text);
        }

        [Test]
        public void NoWritersMeansNothingWritesTheScene()
        {
            var row = WritersStrip.Rows(new WriterFacts()).Single();
            Assert.AreEqual(DebugClass.Absent, row.Class);
            Assert.AreEqual("No writer: nothing animates this subject", row.Text);
        }
    }
}
