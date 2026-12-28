using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using KhrCharacterDebug;

namespace KhrCharacterDebug.Tests
{
    /// <summary>
    /// U-D2 table helpers and the U-D3 suppression maths: v = u·(1 − clamp(Σ terms)); every term reads u, never v;
    /// block is strictly greater than its threshold; the sum is clamped, not each term; custom types add 0.
    /// </summary>
    public class SemanticDebugExpressionTests
    {
        private static SuppressionEdge Block(int source, int target, double threshold = 0, double amount = 1) =>
            new SuppressionEdge { Source = source, Target = target, Type = "block", Threshold = threshold, Amount = amount, HasThreshold = true };

        private static SuppressionEdge Blend(int source, int target, double amount = 1) =>
            new SuppressionEdge { Source = source, Target = target, Type = "blend", Amount = amount };

        [Test]
        public void PubcharEdgesAreFourBlocksFromTheLidsToTheLookRows()
        {
            var edges = SuppressionMath.EdgesFrom(SemanticDebugTestData.Facts("pubchar"));
            Assert.AreEqual(4, edges.Count);
            CollectionAssert.AreEquivalent(new[] { 70, 72 }, edges.Select(e => e.Source).Distinct());
            CollectionAssert.AreEquivalent(new[] { 78, 79 }, edges.Select(e => e.Target).Distinct());
            Assert.IsTrue(edges.All(e => e.Type == "block" && e.Threshold == 0 && e.Amount == 1));
        }

        [Test]
        public void SCFacePlusHappyBlendsAaWithTheDefaultAmount()
        {
            var edge = SuppressionMath.EdgesFrom(SemanticDebugTestData.Facts("SC-FacePlus")).Single();
            Assert.AreEqual(7, edge.Source);
            Assert.AreEqual(6, edge.Target);
            Assert.AreEqual("blend", edge.Type);
            Assert.AreEqual(1.0, edge.Amount);
            Assert.IsFalse(edge.HasThreshold);
        }

        [Test]
        public void BlockIsStrictlyAboveTheThreshold()
        {
            Assert.AreEqual(0.0, SuppressionMath.Term(Block(0, 1), 0.0));
            Assert.AreEqual(1.0, SuppressionMath.Term(Block(0, 1), 1e-9));
            Assert.AreEqual(0.0, SuppressionMath.Term(Block(0, 1, threshold: 0.5), 0.5));
            Assert.AreEqual(0.75, SuppressionMath.Term(Block(0, 1, threshold: 0.5, amount: 0.75), 0.51));
        }

        [Test]
        public void BlendScalesBySourceU()
        {
            Assert.AreEqual(0.25, SuppressionMath.Term(Blend(0, 1, 0.5), 0.5), 1e-12);
        }

        [Test]
        public void CustomTypesContributeNothing()
        {
            var custom = new SuppressionEdge { Source = 0, Target = 1, Type = "ACME_fade", Amount = 1 };
            Assert.AreEqual(0.0, SuppressionMath.Term(custom, 1.0));
            Assert.IsTrue(SuppressionMath.IsCustom(custom));
        }

        [Test]
        public void TermsReadUNeverV()
        {
            var v = SuppressionMath.V(new[] { 1.0, 1.0 }, new[] { Block(0, 1), Block(1, 0) });
            CollectionAssert.AreEqual(new[] { 0.0, 0.0 }, v, "each blocks the other from u, so both are suppressed");
        }

        [Test]
        public void TheSumIsClampedNotEachTerm()
        {
            var u = new[] { 0.6, 0.6, 1.0 };
            Assert.AreEqual(0.0, SuppressionMath.V(u, new[] { Blend(0, 2), Blend(1, 2) })[2], 1e-12);
            u = new[] { 0.3, 0.3, 1.0 };
            Assert.AreEqual(0.4, SuppressionMath.V(u, new[] { Blend(0, 2), Blend(1, 2) })[2], 1e-12);
        }

        [Test]
        public void PubcharLidsBlockTheLookRows()
        {
            var edges = SuppressionMath.EdgesFrom(SemanticDebugTestData.Facts("pubchar"));
            var u = new double[188];
            u[78] = 0.8;
            u[79] = 0.4;
            var v = SuppressionMath.V(u, edges);
            Assert.AreEqual(0.8, v[78], 1e-12, "lids closed at 0 do not block (strict >)");
            u[70] = 0.01;
            v = SuppressionMath.V(u, edges);
            Assert.AreEqual(0.0, v[78]);
            Assert.AreEqual(0.0, v[79]);
        }

        [Test]
        public void TargetBreakdownListsEveryTermAndTheFormula()
        {
            var u = new[] { 0.5, 0.2, 1.0 };
            var target = SuppressionMath.Evaluate(u, new[] { Blend(0, 2, 0.5), Block(1, 2, 0.5) })[2];
            Assert.AreEqual(2, target.Terms.Count);
            Assert.AreEqual(0.25, target.Terms[0].Value, 1e-12);
            Assert.AreEqual(0.0, target.Terms[1].Value);
            Assert.AreEqual(0.25, target.Sum, 1e-12);
            Assert.AreEqual(0.75, target.V, 1e-12);
            Assert.AreEqual("v[2] = u[2]·(1 - clamp(Σ)) = 1.00·(1 - 0.25) = 0.75", target.Formula());
        }

        [Test]
        public void ThresholdOnABlendIsIgnoredAndFlagged()
        {
            var edge = Blend(0, 1);
            edge.HasThreshold = true;
            edge.Threshold = 0.9;
            Assert.AreEqual(0.5, SuppressionMath.Term(edge, 0.5), 1e-12);
            Assert.IsTrue(SuppressionMath.IgnoredThreshold(edge));
            Assert.IsFalse(SuppressionMath.IgnoredThreshold(Block(0, 1, 0.9)));
        }

        [TestCase("block", 0.0, 1.0, "block >0")]
        [TestCase("block", 0.5, 1.0, "block >0.5")]
        [TestCase("block", 0.5, 0.25, "block >0.5 ×0.25")]
        [TestCase("blend", 0.0, 0.5, "blend ×0.5")]
        [TestCase("blend", 0.0, 1.0, "blend ×1")]
        public void EdgeLabelsShowTheRule(string type, double threshold, double amount, string expected)
        {
            var edge = new SuppressionEdge { Type = type, Threshold = threshold, Amount = amount };
            Assert.AreEqual(expected, SuppressionMath.Label(edge));
        }

        // ── Expression table helpers ───────────────────────────────────────

        [Test]
        public void FilterMatchesIndexFirstThenNames()
        {
            var facts = SemanticDebugTestData.Facts("pubchar");
            var byIndex = ExpressionTable.Filter(facts.Expressions, "70");
            Assert.AreEqual(70, byIndex[0]);
            CollectionAssert.AreEqual(new[] { 70 }, ExpressionTable.Filter(facts.Expressions, "[70]"));
            var lids = ExpressionTable.Filter(facts.Expressions, "LIDUPPER");
            Assert.IsTrue(lids.Contains(70) && lids.Contains(72));
            Assert.IsTrue(lids.All(i => facts.Expressions[i].Name.ToLowerInvariant().Contains("lidupper")));
            Assert.AreEqual(188, ExpressionTable.Filter(facts.Expressions, "").Count);
            Assert.AreEqual(188, ExpressionTable.Filter(facts.Expressions, null).Count);
        }

        [Test]
        public void TheWindowCoversTheViewportPlusABufferAndNeverExceedsTheCapacity()
        {
            var rows = new RowVirtualizer(40f, capacity: 40, buffer: 2);
            rows.Reset(188);
            Assert.AreEqual(188 * 40f, rows.ContentHeight);
            Assert.AreEqual((0, 10), rows.Window(0f, 320f));
            Assert.AreEqual((3, 15), rows.Window(200f, 320f), "rows 5-12 visible, two either side");
            Assert.AreEqual((178, 188), rows.Window(188 * 40f - 320f, 320f));
            Assert.AreEqual((0, 40), rows.Window(0f, 10000f), "capped at the pool size");
            rows.Reset(0);
            Assert.AreEqual((0, 0), rows.Window(0f, 320f));
        }

        [Test]
        public void ScrollingThroughAllRowsRecyclesAFixedPool()
        {
            var rows = new RowVirtualizer(40f, capacity: 40, buffer: 2);
            rows.Reset(188);
            var first = rows.Scroll(0f, 320f);
            Assert.AreEqual(10, first.Count, "every row in the first window is bound");
            int created = rows.SlotsCreated;
            var seen = new System.Collections.Generic.HashSet<int>(first.Select(b => b.Position));
            for (float offset = 0f; offset <= 188 * 40f - 320f; offset += 13f)
            {
                foreach (var (position, slot) in rows.Scroll(offset, 320f))
                {
                    Assert.Less(slot, rows.SlotsCreated);
                    seen.Add(position);
                }
                Assert.LessOrEqual(rows.Assigned.Count, 12 + 1);
                Assert.AreEqual(rows.Assigned.Count, rows.Assigned.Values.Distinct().Count(), "one row object per position");
            }
            Assert.AreEqual(188, seen.Count, "every row is bound when it scrolls into view");
            Assert.LessOrEqual(rows.SlotsCreated, created + 3, "scrolling reuses the pool instead of creating rows");
            Assert.LessOrEqual(rows.SlotsCreated, 40);
        }

        [Test]
        public void RowsThatStayVisibleAreNotRebound()
        {
            var rows = new RowVirtualizer(40f, capacity: 40, buffer: 0);
            rows.Reset(100);
            rows.Scroll(0f, 200f);
            var bind = rows.Scroll(40f, 200f);
            CollectionAssert.AreEqual(new[] { 5 }, bind.Select(b => b.Position).ToArray(), "only the row that came into view is bound");
            Assert.AreEqual(rows.Assigned[5], bind[0].Slot);
            Assert.IsFalse(rows.Assigned.ContainsKey(0), "row 0 left the window and gave its object back");
        }

        [Test]
        public void AFilterChangeRebindsEveryVisibleRow()
        {
            var rows = new RowVirtualizer(40f, capacity: 40, buffer: 2);
            rows.Reset(188);
            rows.Scroll(2000f, 320f);
            int created = rows.SlotsCreated;
            rows.Reset(3);
            var bind = rows.Scroll(0f, 320f);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, bind.Select(b => b.Position).ToArray());
            Assert.AreEqual(created, rows.SlotsCreated, "the existing objects are reused");
            Assert.AreEqual(3, rows.Assigned.Count);
        }

        [Test]
        public void SampleTimeIsVTimesT()
        {
            Assert.AreEqual(0.25, ExpressionTable.SampleTime(0.5, 0.5).Value, 1e-12);
            Assert.IsNull(ExpressionTable.SampleTime(0.5, null));
        }

        [TestCase("/nodes/12/weights", 12, "weights")]
        [TestCase("/nodes/3/translation", 3, "translation")]
        [TestCase("/materials/0/extensions/KHR_texture_transform/offset", -1, null)]
        [TestCase(null, -1, null)]
        public void NodePropertiesParse(string property, int node, string path)
        {
            bool ok = ExpressionTable.TryParseNodeProperty(property, out int n, out string p);
            Assert.AreEqual(node >= 0, ok);
            if (!ok) return;
            Assert.AreEqual(node, n);
            Assert.AreEqual(path, p);
        }

        [Test]
        public void KindLettersFollowTheSpecOrder()
        {
            Assert.AreEqual("M J", ExpressionTable.KindLetters(new List<string> { "morphtarget", "joint" }));
            Assert.AreEqual("T", ExpressionTable.KindLetters(new List<string> { "texture_transform" }));
            Assert.AreEqual("-", ExpressionTable.KindLetters(new List<string>()));
        }

        [Test]
        public void DriverSourceNamesWhoChoseTheInput()
        {
            var gaze = new HashSet<string> { "lookLeft" };
            Assert.AreEqual("GazeSolver", ExpressionTable.DriverSource("lookLeft", null, gaze));
            Assert.AreEqual("mapped set vrm1_expressions", ExpressionTable.DriverSource("aa", "vrm1_expressions", gaze));
            Assert.AreEqual("direct", ExpressionTable.DriverSource("aa", null, gaze));
        }

        [Test]
        public void ChannelSummaryCountsListedAndUnlisted()
        {
            Assert.AreEqual("3 listed · 1 unlisted", ExpressionTable.ChannelSummary(3, 1));
            Assert.AreEqual("1 listed", ExpressionTable.ChannelSummary(1, 0));
        }

        internal const string OmittedTypeJson = "\"animations\":[{\"name\":\"a\"},{\"name\":\"b\"}],\"extensions\":{\"KHR_character_expression\":{\"expressions\":[{\"name\":\"a\",\"animation\":0},{\"name\":\"b\",\"animation\":1,\"extensions\":{\"KHR_character_expression_suppression\":{\"suppressions\":[{\"target\":0,\"amount\":0.5},{\"target\":0,\"amount\":0.25,\"threshold\":0.9}]}}}]}}";

        [Test]
        public void AnOmittedTypeIsABlend()
        {
            var edges = SuppressionMath.EdgesFrom(SemanticDebugTestData.Json(OmittedTypeJson));
            Assert.AreEqual(2, edges.Count);
            Assert.IsTrue(edges.All(e => e.Type == "blend"), "type defaults to blend (SU:57)");
            Assert.AreEqual(0.5, SuppressionMath.V(new[] { 1.0, 1.0 }, edges.Take(1))[0], 1e-12);
            Assert.AreEqual(0.25, SuppressionMath.V(new[] { 1.0, 1.0 }, edges)[0], 1e-12);
            Assert.IsFalse(SuppressionMath.IgnoredThreshold(edges[0]));
            Assert.IsTrue(SuppressionMath.IgnoredThreshold(edges[1]), "a threshold on an omitted type is ignored too (SU:94)");
        }

        [TestCase(false, 0.5f, 1f, false, TestName = "MidListScrollsItself")]
        [TestCase(false, 1f, 1f, true, TestName = "AtTopScrollingUpGoesToTheParent")]
        [TestCase(false, 1f, -1f, false, TestName = "AtTopScrollingDownScrollsItself")]
        [TestCase(false, 0f, -1f, true, TestName = "AtBottomScrollingDownGoesToTheParent")]
        [TestCase(false, 0f, 1f, false, TestName = "AtBottomScrollingUpScrollsItself")]
        [TestCase(true, 0.5f, -1f, true, TestName = "ContentThatFitsAlwaysForwards")]
        [TestCase(false, 0.5f, 0f, true, TestName = "SidewaysMovementGoesToTheParent")]
        public void NestedListForwardsOnlyWhatItCannotUse(bool contentFits, float normalized, float towardTop, bool forward)
        {
            Assert.AreEqual(forward, KhrNestedScrollRect.ShouldForward(contentFits, normalized, towardTop));
        }

        [TestCase(468f, 4, 114f)]
        [TestCase(208f, 2, 102f)]
        [TestCase(90f, 1, 90f)]
        public void ToolbarCellsFitTheWidth(float width, int columns, float cell)
        {
            var (c, w) = KhrToolbarGrid.Fit(width, 96f, 4, 4f);
            Assert.AreEqual(columns, c);
            Assert.AreEqual(cell, w, 0.01f);
            Assert.LessOrEqual(c * w + (c - 1) * 4f, width + 0.01f);
        }
    }
}
