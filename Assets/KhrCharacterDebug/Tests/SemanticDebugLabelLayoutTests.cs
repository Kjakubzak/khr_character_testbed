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
    }
}
