using System.Collections.Generic;
using UnityEngine;

namespace KhrCharacterDebug
{
    /// <summary>Which overlay labels to show: given screen rectangles nearest first, each one that does not overlap
    /// an already placed label, an occupied rectangle (an on-screen panel) or the screen edge is placed, up to
    /// <c>max</c>. A skipped label's marker is still drawn.</summary>
    public static class LabelLayout
    {
        public const float Gap = 2f;

        /// <summary>Where along an edge a label may sit, tried in this order.</summary>
        public static readonly float[] EdgeStops = { 0.5f, 0.35f, 0.65f, 0.25f, 0.75f };

        public static bool[] Place(IList<Rect> rects, int max, IList<Rect> occupied = null, Rect? bounds = null)
        {
            var placed = new bool[rects.Count];
            var taken = new List<Rect>();
            for (int i = 0; i < rects.Count && taken.Count < max; i++)
            {
                if (!Free(rects[i], taken, occupied, bounds)) continue;
                taken.Add(rects[i]);
                placed[i] = true;
            }
            return placed;
        }

        /// <summary>
        /// The centre of each edge's label, or null when no candidate is free: first the <see cref="EdgeStops"/> on
        /// the line, then the same stops one label height (plus gaps) to either side of it. Edges are placed in order,
        /// each against the labels already placed and the occupied rectangles.
        /// </summary>
        public static Vector2?[] PlaceAlong(IList<(Vector2 A, Vector2 B, Vector2 Size)> edges, IList<Rect> occupied, Rect? bounds = null)
        {
            var centres = new Vector2?[edges.Count];
            var taken = new List<Rect>();
            for (int i = 0; i < edges.Count; i++)
            {
                var (a, b, size) = edges[i];
                var along = b - a;
                var side = along.sqrMagnitude > 0f ? new Vector2(-along.y, along.x).normalized * (size.y + 2 * Gap) : Vector2.zero;
                foreach (var offset in new[] { Vector2.zero, side, -side })
                {
                    foreach (float t in EdgeStops)
                    {
                        var centre = Vector2.Lerp(a, b, t) + offset;
                        var rect = new Rect(centre - size * 0.5f, size);
                        if (!Free(rect, taken, occupied, bounds)) continue;
                        taken.Add(rect);
                        centres[i] = centre;
                        break;
                    }
                    if (centres[i].HasValue) break;
                }
            }
            return centres;
        }

        /// <summary>
        /// The text as is when it fits <paramref name="maxWidth"/>, else its longest prefix that fits with " ..."
        /// appended (uGUI Text has no ellipsis of its own).
        /// </summary>
        public static string Ellipsize(string text, float maxWidth, System.Func<string, float> measure)
        {
            if (string.IsNullOrEmpty(text) || measure(text) <= maxWidth) return text;
            int lo = 1, hi = text.Length - 1, best = 0;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (measure(Cut(text, mid)) <= maxWidth) { best = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return best == 0 ? "..." : Cut(text, best);
        }

        private static string Cut(string text, int length) => text.Substring(0, length).TrimEnd() + " ...";

        private static bool Free(Rect rect, List<Rect> taken, IList<Rect> occupied, Rect? bounds)
        {
            if (bounds.HasValue)
            {
                var b = bounds.Value;
                if (rect.xMin < b.xMin || rect.yMin < b.yMin || rect.xMax > b.xMax || rect.yMax > b.yMax) return false;
            }
            if (occupied != null)
                foreach (var other in occupied)
                    if (rect.Overlaps(other)) return false;
            var padded = new Rect(rect.x - Gap, rect.y - Gap, rect.width + 2 * Gap, rect.height + 2 * Gap);
            foreach (var other in taken)
                if (padded.Overlaps(other)) return false;
            return true;
        }
    }
}
