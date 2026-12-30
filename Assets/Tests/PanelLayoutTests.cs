using NUnit.Framework;
using UnityEngine;
using Samples.Shared;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// The layout solver's regions at the tested screen sizes and every offered UI size: the column widths, the free
    /// centre floors, the fallback step it reports, the View bar region it reserves, and which UI sizes it dims.
    /// Logic only: rects are logical units from the screen's top-left, as in a screenshot.
    /// </summary>
    public class PanelLayoutTests
    {
        private static readonly Vector2[] Sizes =
        {
            new Vector2(1920f, 1080f), new Vector2(1588f, 1304f), new Vector2(1440f, 900f), new Vector2(1920f, 720f),
        };

        private static readonly float[] Scales = { 1f, 1.15f, 1.25f };

        private static PanelRegions Solve(float w, float h, float scale = 1f, bool debugOpen = true) =>
            PanelLayout.Solve(w / scale, h / scale, debugOpen);

        private static void AssertRect(Rect expected, Rect actual, string what)
        {
            Assert.AreEqual(expected.x, actual.x, 0.01f, $"{what} x: {actual}");
            Assert.AreEqual(expected.y, actual.y, 0.01f, $"{what} y: {actual}");
            Assert.AreEqual(expected.width, actual.width, 0.01f, $"{what} width: {actual}");
            Assert.AreEqual(expected.height, actual.height, 0.01f, $"{what} height: {actual}");
        }

        [Test]
        public void At1920x1080TheDebugColumnIs499WideAndTheFreeCentreIs1041()
        {
            var r = Solve(1920f, 1080f);
            Assert.AreEqual(LayoutStep.None, r.Step);
            AssertRect(new Rect(10f, 10f, 340f, 1060f), r.Left, "left column");
            AssertRect(new Rect(1411f, 10f, 499f, 1060f), r.Right, "right column");
            AssertRect(new Rect(360f, 10f, 1041f, 1060f), r.FreeCentre, "free centre");
            Assert.AreEqual(1041f / 1920f, r.FreeFraction, 0.0001f);
        }

        [Test]
        public void At1588x1304TheDebugColumnKeepsTodays480()
        {
            var r = Solve(1588f, 1304f);
            Assert.AreEqual(LayoutStep.None, r.Step);
            AssertRect(new Rect(10f, 10f, 340f, 1284f), r.Left, "left column");
            AssertRect(new Rect(1098f, 10f, 480f, 1284f), r.Right, "right column");
            AssertRect(new Rect(360f, 10f, 728f, 1284f), r.FreeCentre, "free centre");
        }

        [TestCase(1920f, 1080f, 1550f)]
        [TestCase(1588f, 1304f, 1218f)]
        public void WithTheDebugPanelClosedTheFreeCentreRunsToTheRightMargin(float w, float h, float free)
        {
            var r = Solve(w, h, debugOpen: false);
            Assert.AreEqual(LayoutStep.None, r.Step);
            Assert.IsFalse(r.HasRight);
            Assert.AreEqual(0f, r.Right.width);
            AssertRect(new Rect(360f, 10f, free, h - 20f), r.FreeCentre, "free centre");
        }

        [TestCase(1000f, 480f)]
        [TestCase(1920f, 499f)]
        [TestCase(1923f, 500f)]
        [TestCase(2560f, 520f)]
        public void TheRightColumnIs26PercentBetween480And520(float w, float expected)
        {
            Assert.AreEqual(expected, PanelLayout.RightWidth(w));
        }

        // Worked values of plan section 4.1, at the columns the solver picks.
        [TestCase(1440f, 900f, 1f, 300f, 460f, 640f, LayoutStep.NarrowRight)]
        [TestCase(1588f, 1304f, 1.15f, 300f, 460f, 580.87f, LayoutStep.NarrowRight)]
        [TestCase(1920f, 1080f, 1.25f, 300f, 480f, 716f, LayoutStep.NarrowLeft)]
        [TestCase(1920f, 1080f, 1.15f, 340f, 480f, 809.57f, LayoutStep.None)]
        [TestCase(1920f, 720f, 1f, 340f, 499f, 1041f, LayoutStep.None)]
        public void TheSolverTakesTheFallbackStepsInOrder(float w, float h, float scale, float left, float right, float free, LayoutStep step)
        {
            var r = Solve(w, h, scale);
            Assert.AreEqual(step, r.Step);
            Assert.AreEqual(left, r.Left.width, 0.01f, "left column");
            Assert.AreEqual(right, r.Right.width, 0.01f, "right column");
            Assert.AreEqual(free, r.FreeCentre.width, 0.01f, "free centre");
        }

        [Test]
        public void At1588x1304And125PercentTheScenePanelBecomesARail()
        {
            var r = Solve(1588f, 1304f, 1.25f);
            Assert.AreEqual(LayoutStep.LeftRail, r.Step, "steps 1 and 2 leave 470 px (37%)");
            Assert.IsTrue(r.LeftRail);
            Assert.AreEqual(PanelLayout.RailWidth, r.Left.width);
            Assert.AreEqual(460f, r.Right.width);
            Assert.AreEqual(1588f / 1.25f - 40f - 44f - 460f, r.FreeCentre.width, 0.01f);
            Assert.IsFalse(r.DebugOverlays);
        }

        [Test]
        public void OnAVeryNarrowScreenTheDebugPanelOverlaysTheFreeCentre()
        {
            var r = PanelLayout.Solve(800f, 600f, true);
            Assert.AreEqual(LayoutStep.DebugOverlay, r.Step);
            Assert.IsTrue(r.DebugOverlays);
            Assert.IsTrue(r.HasRight, "the Debug panel still has its column");
            AssertRect(new Rect(64f, 10f, 726f, 580f), r.FreeCentre, "framing ignores the Debug panel");
            AssertRect(new Rect(330f, 10f, 460f, 580f), r.Right, "right column");
        }

        [TestCase(1920f, 1080f)]
        [TestCase(1588f, 1304f)]
        public void AtTheTargetSizesAt100PercentNoStepIsNeeded(float w, float h)
        {
            var r = Solve(w, h);
            Assert.AreEqual(LayoutStep.None, r.Step);
            Assert.GreaterOrEqual(r.FreeFraction, 0.45f);
            Assert.GreaterOrEqual(r.Right.width, 480f);
            Assert.AreEqual(340f, r.Left.width);
        }

        [Test]
        public void EveryTestedSizeAndScaleKeepsTheFloorsOrReportsTheStep()
        {
            foreach (var size in Sizes)
                foreach (float scale in Scales)
                    foreach (bool debugOpen in new[] { true, false })
                    {
                        var r = Solve(size.x, size.y, scale, debugOpen);
                        string what = $"{size} at {scale} debug {debugOpen}: {r.Step}";
                        Assert.GreaterOrEqual(r.FreeFraction, 0.40f, what);
                        if (r.Step == LayoutStep.None) Assert.GreaterOrEqual(r.FreeFraction, 0.45f, what);
                        if (!debugOpen) Assert.LessOrEqual((int)r.Step, (int)LayoutStep.NarrowLeft, what);
                        AssertNoOverlap(r, what);
                    }
        }

        private static void AssertNoOverlap(PanelRegions r, string what)
        {
            var screen = r.Screen;
            foreach (var rect in new[] { r.Left, r.FreeCentre, r.ViewBar, r.Framing, r.Credit })
            {
                Assert.Greater(rect.width, 0f, what);
                Assert.Greater(rect.height, 0f, what);
                Assert.IsTrue(screen.Contains(rect.min) && screen.Contains(rect.max), $"{what}: {rect} on screen");
            }
            Assert.IsFalse(r.Left.Overlaps(r.FreeCentre), $"{what}: left column and free centre");
            Assert.IsFalse(r.ViewBar.Overlaps(r.Framing), $"{what}: View bar and framing rect");
            Assert.IsFalse(r.Framing.Overlaps(r.Credit), $"{what}: framing rect and credit strip");
            Assert.IsTrue(r.FreeCentre.Contains(r.ViewBar.min) && r.FreeCentre.Contains(r.ViewBar.max), $"{what}: View bar in the free centre");
            if (!r.HasRight) return;
            Assert.IsTrue(screen.Contains(r.Right.min) && screen.Contains(r.Right.max), $"{what}: right column on screen");
            Assert.IsFalse(r.Left.Overlaps(r.Right), $"{what}: left and right columns");
            if (!r.DebugOverlays) Assert.IsFalse(r.Right.Overlaps(r.FreeCentre), $"{what}: right column and free centre");
        }

        [TestCase(1920f, 1080f, 880.5f)]
        [TestCase(1588f, 1304f, 724f)]
        public void TheViewBarRegionIsReservedAtTheTopCentreOfTheFreeCentre(float w, float h, float centre)
        {
            var r = Solve(w, h);
            Assert.AreEqual(centre, r.ViewBar.center.x, 0.01f);
            Assert.AreEqual(10f, r.ViewBar.y);
            Assert.AreEqual(PanelLayout.ViewBarHeight, r.ViewBar.height);
            Assert.AreEqual(640f, r.ViewBar.width, "at most 640 wide");
        }

        [Test]
        public void TheViewBarIsNeverWiderThanTheFreeCentreLess20()
        {
            var r = Solve(1588f, 1304f, 1.15f);
            Assert.AreEqual(r.FreeCentre.width - 20f, r.ViewBar.width, 0.01f, "the narrowest offered case: 561 px");
            Assert.AreEqual(561f, Mathf.Round(r.ViewBar.width));
        }

        [TestCase(1920f, 1080f, 360f, 1041f, 1040f)]
        [TestCase(1588f, 1304f, 360f, 728f, 1264f)]
        public void TheFramingRectIsTheFreeCentreBelowTheViewBarAndAboveTheCreditStrip(float w, float h, float x, float width, float bottom)
        {
            var r = Solve(w, h);
            AssertRect(new Rect(x, 144f, width, bottom - 144f), r.Framing, "framing rect");
            Assert.AreEqual(h - 6f, r.Credit.yMax, "the credit strip sits 6 above the bottom");
            Assert.AreEqual(r.FreeCentre.center.x, r.Credit.center.x, 0.01f, "re-centred under the free centre");
        }

        [TestCase(1920f, 1080f)]
        [TestCase(1588f, 1304f)]
        public void WhileMoreIsOpenTheFramingRectStartsUnderTheMoreBlock(float w, float h)
        {
            var closed = Solve(w, h);
            Assert.AreEqual(0f, closed.More.height, "no More block while More is closed");
            var r = PanelLayout.Solve(w, h, true, moreOpen: true);
            AssertRect(new Rect(r.ViewBar.x, 138f, r.ViewBar.width, 94f), r.More, "More block directly under the bar, inside its width");
            Assert.AreEqual(242f, r.Framing.y, "framing top = More block bottom + 10");
            Assert.AreEqual(closed.Framing.yMax, r.Framing.yMax, "the bottom stays above the credit strip");
            Assert.AreEqual(closed.Framing.x, r.Framing.x);
            Assert.AreEqual(closed.Framing.width, r.Framing.width);
            Assert.IsFalse(r.More.Overlaps(r.Framing));
        }

        [Test]
        public void TheHelpOverlayAndTheHubCardHaveTheirRegions()
        {
            var r = Solve(1920f, 1080f);
            Assert.AreEqual(420f, r.Help.width);
            Assert.AreEqual(r.FreeCentre.center.x, r.Help.center.x, 0.01f);
            AssertRect(new Rect(10f, 10f, 720f, 1060f), r.Hub, "Hub card");
            Assert.AreEqual(680f, PanelLayout.Solve(700f, 600f, false).Hub.width, "never wider than the screen less 20");
        }

        // A UI size that needs the rail (step 3) or the overlay (step 4) at the current size is dimmed on the Hub.
        [TestCase(1920f, 1080f, 1f, true)]
        [TestCase(1920f, 1080f, 1.15f, true)]
        [TestCase(1920f, 1080f, 1.25f, true)]
        [TestCase(1588f, 1304f, 1f, true)]
        [TestCase(1588f, 1304f, 1.15f, true)]
        [TestCase(1588f, 1304f, 1.25f, false)]
        [TestCase(1440f, 900f, 1f, true)]
        [TestCase(1440f, 900f, 1.15f, false)]
        [TestCase(1440f, 900f, 1.25f, false)]
        [TestCase(1920f, 720f, 1f, true)]
        [TestCase(1920f, 720f, 1.15f, true)]
        [TestCase(1920f, 720f, 1.25f, true)]
        public void AUiSizeThatNeedsTheRailIsDimmed(float w, float h, float scale, bool fits)
        {
            Assert.AreEqual(fits, PanelLayout.ScaleFits(w, h, scale));
        }

        [Test]
        public void At100PercentEveryTestedSizeFits()
        {
            foreach (var size in Sizes) Assert.IsTrue(PanelLayout.ScaleFits(size.x, size.y, 1f), size.ToString());
        }
    }
}
