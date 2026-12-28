using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace KhrCharacterDebug.Tests
{
    /// <summary>Overlay labels: nearest first, never overlapping, at most the cap; a skipped label keeps its dot.</summary>
    public class SemanticDebugLabelLayoutTests
    {
        [Test]
        public void OverlappingLabelsAfterTheFirstAreSkipped()
        {
            var rects = new List<Rect> { new Rect(0, 0, 100, 14), new Rect(10, 5, 100, 14), new Rect(0, 20, 100, 14) };
            CollectionAssert.AreEqual(new[] { true, false, true }, LabelLayout.Place(rects, 24));
        }

        [Test]
        public void AFingerClusterKeepsOneLabel()
        {
            var rects = new List<Rect>();
            for (int i = 0; i < 15; i++) rects.Add(new Rect(300 + i, 300 + i, 120, 14));
            var placed = LabelLayout.Place(rects, 24);
            Assert.AreEqual(1, System.Array.FindAll(placed, p => p).Length);
            Assert.IsTrue(placed[0], "the nearest label wins");
        }

        [Test]
        public void TouchingEdgesNeedAGap()
        {
            var rects = new List<Rect> { new Rect(0, 0, 50, 14), new Rect(0, 14.5f, 50, 14) };
            CollectionAssert.AreEqual(new[] { true, false }, LabelLayout.Place(rects, 24));
        }

        [Test]
        public void TheCapCountsOnlyPlacedLabels()
        {
            var rects = new List<Rect>();
            for (int i = 0; i < 10; i++) rects.Add(new Rect(0, 0, 10, 10));
            for (int i = 0; i < 5; i++) rects.Add(new Rect(100 + i * 40, 0, 10, 10));
            var placed = LabelLayout.Place(rects, 3);
            Assert.AreEqual(3, System.Array.FindAll(placed, p => p).Length);
            Assert.IsTrue(placed[0] && placed[10] && placed[11]);
        }

        [Test]
        public void ALabelOverAnOccupiedPanelIsSkipped()
        {
            var panel = new Rect(300, 0, 200, 400);
            var rects = new List<Rect> { new Rect(250, 100, 100, 14), new Rect(100, 100, 100, 14) };
            CollectionAssert.AreEqual(new[] { false, true }, LabelLayout.Place(rects, 24, new[] { panel }));
        }

        [Test]
        public void ALabelBesideAPanelIsKept()
        {
            var panel = new Rect(300, 0, 200, 400);
            var rects = new List<Rect> { new Rect(190, 100, 100, 14), new Rect(500, 100, 60, 14) };
            CollectionAssert.AreEqual(new[] { true, true }, LabelLayout.Place(rects, 24, new[] { panel }));
        }

        [Test]
        public void ASkippedLabelDoesNotBlockTheNextOne()
        {
            var panel = new Rect(300, 0, 200, 400);
            var rects = new List<Rect> { new Rect(280, 100, 100, 14), new Rect(200, 100, 90, 14) };
            CollectionAssert.AreEqual(new[] { false, true }, LabelLayout.Place(rects, 24, new[] { panel }));
        }

        [Test]
        public void ALabelThatWouldLeaveTheScreenIsSkipped()
        {
            var screen = new Rect(0, 0, 800, 600);
            var rects = new List<Rect>
            {
                new Rect(100, 590, 120, 14), // cut by the top edge
                new Rect(750, 100, 120, 14), // cut by the right edge
                new Rect(-5, 200, 120, 14), // cut by the left edge
                new Rect(100, 300, 120, 14),
            };
            CollectionAssert.AreEqual(new[] { false, false, false, true }, LabelLayout.Place(rects, 24, null, screen));
        }

        [Test]
        public void EdgeLabelsTakeTheMiddleWhenItIsFree()
        {
            var edges = new List<(Vector2, Vector2, Vector2)> { (new Vector2(0, 0), new Vector2(100, -100), new Vector2(40, 12)) };
            var placed = LabelLayout.PlaceAlong(edges, null);
            Assert.IsTrue(placed[0].HasValue);
            Assert.AreEqual(50f, placed[0].Value.x, 1e-4f);
            Assert.AreEqual(-50f, placed[0].Value.y, 1e-4f);
        }

        [Test]
        public void CrossingEdgeLabelsMoveAlongTheirEdges()
        {
            // Two edges crossing at their midpoints: the second label slides to t = 0.35.
            var size = new Vector2(40, 12);
            var edges = new List<(Vector2, Vector2, Vector2)>
            {
                (new Vector2(0, 0), new Vector2(100, -100), size),
                (new Vector2(0, -100), new Vector2(100, 0), size),
            };
            var placed = LabelLayout.PlaceAlong(edges, null);
            Assert.AreEqual(new Vector2(50, -50), placed[0].Value);
            Assert.AreEqual(35f, placed[1].Value.x, 1e-4f);
            Assert.AreEqual(-65f, placed[1].Value.y, 1e-4f);
        }

        [Test]
        public void ThreeLabelsAtOneCrossingAreNeverStacked()
        {
            var size = new Vector2(44, 12);
            var edges = new List<(Vector2, Vector2, Vector2)>
            {
                (new Vector2(0, 0), new Vector2(100, -48), size),
                (new Vector2(0, -48), new Vector2(100, 0), size),
                (new Vector2(0, -24), new Vector2(100, -24), size),
            };
            var placed = LabelLayout.PlaceAlong(edges, null);
            Assert.AreEqual(3, System.Array.FindAll(placed, p => p.HasValue).Length, "beside the line there is room for all three");
            var rects = new List<Rect>();
            for (int i = 0; i < placed.Length; i++)
                if (placed[i].HasValue) rects.Add(new Rect(placed[i].Value - size * 0.5f, size));
            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                    Assert.IsFalse(rects[i].Overlaps(rects[j]), $"labels {i} and {j} overlap");
        }

        [Test]
        public void ALabelSteppedOffItsLineStaysBesideIt()
        {
            var size = new Vector2(40, 12);
            var edges = new List<(Vector2, Vector2, Vector2)>
            {
                (new Vector2(0, 0), new Vector2(100, 0), size),
                (new Vector2(0, 0), new Vector2(100, 0), size),
                (new Vector2(0, 0), new Vector2(100, 0), size),
            };
            var placed = LabelLayout.PlaceAlong(edges, null);
            Assert.AreEqual(new Vector2(50, 0), placed[0].Value);
            Assert.AreEqual(50f, placed[1].Value.x, 1e-4f);
            Assert.AreEqual(size.y + 2 * LabelLayout.Gap, Mathf.Abs(placed[1].Value.y), 1e-4f, "one step to the side of the line");
            Assert.AreEqual(-placed[1].Value.y, placed[2].Value.y, 1e-4f, "then the other side");
        }

        [Test]
        public void AnEdgeLabelWithNoFreeStopIsOmitted()
        {
            // Four labels on one line, kept to the line's band: t = 0.5, then 0.25 and 0.75; nothing is left for the
            // fourth.
            var size = new Vector2(20, 12);
            var edges = new List<(Vector2, Vector2, Vector2)>();
            for (int i = 0; i < 4; i++) edges.Add((new Vector2(0, 0), new Vector2(100, 0), size));
            var placed = LabelLayout.PlaceAlong(edges, null, new Rect(0, -7, 100, 14));
            Assert.AreEqual(new Vector2(50, 0), placed[0].Value);
            Assert.AreEqual(new Vector2(25, 0), placed[1].Value);
            Assert.AreEqual(new Vector2(75, 0), placed[2].Value);
            Assert.IsFalse(placed[3].HasValue);
        }

        [Test]
        public void EdgeLabelsStayOffOccupiedBoxes()
        {
            var size = new Vector2(40, 12);
            var box = new Rect(30, -60, 40, 20); // covers the midpoint (50, -50)
            var edges = new List<(Vector2, Vector2, Vector2)> { (new Vector2(0, 0), new Vector2(100, -100), size) };
            var placed = LabelLayout.PlaceAlong(edges, new[] { box });
            Assert.IsTrue(placed[0].HasValue);
            Assert.IsFalse(new Rect(placed[0].Value - size * 0.5f, size).Overlaps(box));
        }

        [Test]
        public void TextThatFitsIsKept()
        {
            Assert.AreEqual("hips · n1", LabelLayout.Ellipsize("hips · n1", 100f, t => t.Length * 7f));
        }

        [Test]
        public void LongTextIsCutWithAnEllipsisInsideTheWidth()
        {
            System.Func<string, float> measure = t => t.Length * 7f;
            string cut = LabelLayout.Ellipsize("upperChest · n12 · \"J_Bip_C_UpperChest\"", 140f, measure);
            Assert.AreEqual("upperChest · n12 ...", cut);
            Assert.LessOrEqual(measure(cut), 140f);
        }

        [Test]
        public void NoRoomLeavesOnlyTheEllipsis()
        {
            Assert.AreEqual("...", LabelLayout.Ellipsize("abcdef", 10f, t => t.Length * 7f));
        }
    }
}
