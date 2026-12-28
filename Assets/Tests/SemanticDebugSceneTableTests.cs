using NUnit.Framework;
using KhrCharacterDebug;
using Samples.Shared;
using Samples.Shared.SemanticDebug;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// The sample hub's per-scene tool table and the sample credit line kept equal to the
    /// debug core's copy.
    /// </summary>
    public class SemanticDebugSceneTableTests
    {
        // ── Per-scene table ──────────────────────────────────────────────

        [TestCase("CharacterShowcase", DebugTool.CameraHints)]
        [TestCase("Expressions", DebugTool.ExpressionTable)]
        [TestCase("GazeAndCamera", DebugTool.Gaze)]
        [TestCase("RigAndPose", DebugTool.SkeletonRoles)]
        [TestCase("HumanoidAnimation", DebugTool.SkeletonRoles)]
        [TestCase("AnimationRigging", DebugTool.SkeletonRoles)]
        [TestCase("Health", DebugTool.Provenance)]
        public void PrimaryToolIsOnByDefault(string scene, DebugTool primary)
        {
            Assert.AreEqual(primary, SceneToolTable.Primary(scene));
            Assert.AreEqual(ToolAvailability.OnByDefault, SceneToolTable.Get(scene, primary));
            Assert.AreEqual(ToolAvailability.OnByDefault, SceneToolTable.Get(scene, DebugTool.Provenance));
        }

        [Test]
        public void TheAnimationSandboxNamesItsLoadButtonWhenNothingIsLoaded()
        {
            Assert.AreEqual("click Load character", SceneToolTable.NoSubjectHint("AnimationSandbox"));
            Assert.IsNull(SceneToolTable.NoSubjectHint("GlbViewer"));
            Assert.IsNull(SceneToolTable.NoSubjectHint(null));
        }

        [TestCase("GlbViewer")]
        [TestCase("RoundTrip")]
        [TestCase("VisibilityHints")]
        [TestCase("AnimationSandbox")]
        public void ScenesWhosePrimaryIsLaterTierShowOnlyTheCard(string scene)
        {
            Assert.IsNull(SceneToolTable.Primary(scene));
            foreach (DebugTool tool in System.Enum.GetValues(typeof(DebugTool)))
                if (tool != DebugTool.Provenance)
                    Assert.AreNotEqual(ToolAvailability.OnByDefault, SceneToolTable.Get(scene, tool), $"{scene} {tool}");
        }

        [TestCase("CharacterShowcase", "○○●○○○")]
        [TestCase("GlbViewer", "○○○○○○")]
        [TestCase("Expressions", "●○——— ○")]
        [TestCase("GazeAndCamera", "○○○●—○")]
        [TestCase("RigAndPose", "○——○●○")]
        [TestCase("RoundTrip", "——○—○—")]
        [TestCase("Health", "○———○○")]
        [TestCase("VisibilityHints", "——○——○")]
        [TestCase("HumanoidAnimation", "————●○")]
        [TestCase("AnimationRigging", "———○●○")]
        [TestCase("AnimationSandbox", "————○○")]
        [TestCase("SampleHub", "——————")]
        public void TableMatchesForD2ToD7(string scene, string row)
        {
            row = row.Replace(" ", "");
            for (int i = 0; i < 6; i++)
            {
                var tool = (DebugTool)(i + 2);
                var expected = row[i] == '●' ? ToolAvailability.OnByDefault
                    : row[i] == '○' ? ToolAvailability.Offered : ToolAvailability.NotOffered;
                Assert.AreEqual(expected, SceneToolTable.Get(scene, tool), $"{scene} D{i + 2}");
            }
        }

        [Test]
        public void HubShowsOnlyTheLegend()
        {
            Assert.AreEqual(ToolAvailability.LegendOnly, SceneToolTable.Get("SampleHub", DebugTool.Provenance));
            Assert.IsFalse(SceneToolTable.HasPanel("SampleHub"));
            Assert.IsTrue(SceneToolTable.HasPanel("Expressions"));
        }

        [Test]
        public void UnknownScenesOfferEveryTierOneTool()
        {
            Assert.AreEqual(ToolAvailability.OnByDefault, SceneToolTable.Get("SomeTestScene", DebugTool.Provenance));
            Assert.AreEqual(ToolAvailability.Offered, SceneToolTable.Get("SomeTestScene", DebugTool.Writers));
            Assert.IsTrue(SceneToolTable.HasPanel("SomeTestScene"));
        }

        [Test]
        public void TableNotesCarryTheQualifiers()
        {
            Assert.AreEqual("file-only", SceneToolTable.Note("GlbViewer", DebugTool.ExpressionTable));
            Assert.AreEqual("marker", SceneToolTable.Note("RigAndPose", DebugTool.Gaze));
            Assert.AreEqual("look rows", SceneToolTable.Note("GazeAndCamera", DebugTool.ExpressionTable));
            Assert.AreEqual("missing roles", SceneToolTable.Note("Health", DebugTool.SkeletonRoles));
            Assert.AreEqual("expanded", SceneToolTable.Note("Health", DebugTool.Provenance));
        }

        // Every note a view does not act on was removed, so a title never promises something the view does not do.
        [TestCase("RoundTrip", DebugTool.Provenance)]
        [TestCase("RoundTrip", DebugTool.SkeletonRoles)]
        [TestCase("GlbViewer", DebugTool.SuppressionGraph)]
        [TestCase("AnimationRigging", DebugTool.Gaze)]
        public void NotesWithoutBehaviourAreGone(string scene, DebugTool tool)
        {
            Assert.IsNull(SceneToolTable.Note(scene, tool));
        }

        [Test]
        public void SampleMotionCreditsEqualTheDebugCoreCopies()
        {
            Assert.AreEqual(MotionCredit.Cmu, DebugCredits.CmuMotion);
            Assert.AreEqual(MotionCredit.HundredStyle, DebugCredits.HundredStyleMotion);
            foreach (var clip in new[] { "CMU_02_01", "Neutral_ID", "dance", null })
                Assert.AreEqual(MotionCredit.For(clip), DebugCredits.MotionCreditFor(clip), clip);
        }
    }
}
