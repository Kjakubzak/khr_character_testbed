using System.Collections.Generic;
using UnityEngine;

namespace KhrCharacterDebug
{
    /// <summary>Which overlay labels to show: given screen rectangles nearest first, each one that does not overlap
    /// an already placed label is placed, up to <c>max</c>. A skipped label's marker is still drawn.</summary>
    public static class LabelLayout
    {
        public const float Gap = 2f;

        public static bool[] Place(IList<Rect> rects, int max)
        {
            var placed = new bool[rects.Count];
            var taken = new List<Rect>();
            for (int i = 0; i < rects.Count && taken.Count < max; i++)
            {
                var padded = new Rect(rects[i].x - Gap, rects[i].y - Gap, rects[i].width + 2 * Gap, rects[i].height + 2 * Gap);
                bool clear = true;
                foreach (var other in taken)
                    if (padded.Overlaps(other)) { clear = false; break; }
                if (!clear) continue;
                taken.Add(rects[i]);
                placed[i] = true;
            }
            return placed;
        }
    }
}
