using System.Collections.Generic;
using UnityEngine;

namespace Samples.Shared
{
    /// <summary>
    /// Engine-free math for framing the character into the layout's framing rect (<see cref="PanelRegions.Framing"/>):
    /// a camera-space view offset that moves the camera, never the projection, and a fit for the rect's shorter side.
    /// Viewports are in Unity screen space: 0..1, origin bottom-left, y up.
    /// </summary>
    public static class FramingMath
    {
        public static readonly Rect FullScreen = new Rect(0f, 0f, 1f, 1f);

        /// <summary>
        /// The framing rect as a viewport. While Main Camera uses a file lens the framing rect is not used, so the
        /// viewport is the whole screen and the offset is zero.
        /// </summary>
        public static Rect Viewport(PanelRegions regions, bool fileLens = false)
        {
            var screen = regions.Screen;
            if (fileLens || screen.width <= 0f || screen.height <= 0f) return FullScreen;
            var f = regions.Framing;
            return new Rect(f.x / screen.width, 1f - f.yMax / screen.height, f.width / screen.width, f.height / screen.height);
        }

        /// <summary>(viewport centre − screen centre) ÷ half the screen, in normalized device units, y up.</summary>
        public static Vector2 ViewOffset(Rect viewport) =>
            new Vector2(viewport.center.x * 2f - 1f, viewport.center.y * 2f - 1f);

        /// <summary>The offset in world units at <paramref name="distance"/> for a perspective camera.</summary>
        public static Vector2 WorldOffset(Vector2 ndc, float distance, float fovDeg, float aspect)
        {
            float t = Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad);
            return new Vector2(ndc.x * distance * t * aspect, ndc.y * distance * t);
        }

        /// <summary>The offset in world units for an orthographic camera of half height <paramref name="size"/>.</summary>
        public static Vector2 WorldOffsetOrthographic(Vector2 ndc, float size, float aspect) =>
            new Vector2(ndc.x * size * aspect, ndc.y * size);

        /// <summary>
        /// The camera position relative to the pivot, before the orbit rotation. The sign is negative because moving
        /// the camera one way moves the image the other way.
        /// </summary>
        public static Vector3 CameraLocalPosition(Vector2 ndc, float distance, float fovDeg, float aspect)
        {
            var o = WorldOffset(ndc, distance, fovDeg, aspect);
            return new Vector3(-o.x, -o.y, -distance);
        }

        /// <summary>The share of the screen's half height the framed sphere may fill: the viewport's shorter side.</summary>
        public static float FitScale(Rect viewport, float aspect) =>
            Mathf.Max(0.01f, Mathf.Min(viewport.height, viewport.width * aspect));

        /// <summary>The orbit distance that fits a sphere of <paramref name="radius"/> into <paramref name="viewport"/>.</summary>
        public static float FitDistance(float radius, float fovDeg, float aspect, Rect viewport, float padding)
        {
            float t = Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad);
            return radius / (t * FitScale(viewport, aspect)) * padding;
        }

        /// <summary>A sphere around the character's sphere and every point (the box centre of all of them).</summary>
        public static void Enclose(Vector3 centre, float radius, IReadOnlyList<Vector3> points, out Vector3 enclosingCentre, out float enclosingRadius)
        {
            enclosingCentre = centre;
            enclosingRadius = radius;
            if (points == null || points.Count == 0) return;
            var box = new Bounds(centre, Vector3.one * (2f * radius));
            for (int i = 0; i < points.Count; i++) box.Encapsulate(points[i]);
            enclosingCentre = box.center;
            enclosingRadius = Vector3.Distance(box.center, centre) + radius;
            for (int i = 0; i < points.Count; i++)
                enclosingRadius = Mathf.Max(enclosingRadius, Vector3.Distance(box.center, points[i]));
        }
    }
}
