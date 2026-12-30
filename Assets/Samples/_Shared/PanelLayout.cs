using System;
using UnityEngine;

namespace Samples.Shared
{
    /// <summary>The fallback step the solver needed, in the order it takes them.</summary>
    public enum LayoutStep
    {
        None = 0,
        /// <summary>The left column shrinks to <see cref="PanelLayout.LeftMinWidth"/>.</summary>
        NarrowLeft = 1,
        /// <summary>The right column shrinks to <see cref="PanelLayout.RightFallbackWidth"/>.</summary>
        NarrowRight = 2,
        /// <summary>The scene panel collapses to a <see cref="PanelLayout.RailWidth"/> rail.</summary>
        LeftRail = 3,
        /// <summary>The Debug panel overlays the free centre; the framing rect ignores it.</summary>
        DebugOverlay = 4,
    }

    /// <summary>
    /// One rect per screen region, in logical units measured from the screen's top-left (as in a screenshot).
    /// </summary>
    public struct PanelRegions
    {
        public Rect Screen;
        /// <summary>The scene panel's column (the Hub card on the Hub uses <see cref="Hub"/>); the rail at step 3.</summary>
        public Rect Left;
        /// <summary>The Debug panel's column; zero width while the Debug panel is closed.</summary>
        public Rect Right;
        /// <summary>Between the columns. At step 4 it runs under the Debug panel.</summary>
        public Rect FreeCentre;
        /// <summary>Reserved at the top centre of the free centre for the View bar.</summary>
        public Rect ViewBar;
        /// <summary>The View bar's "More" block directly under the bar, inside its width; zero height while More is closed.</summary>
        public Rect More;
        /// <summary>The free centre below the View bar (and the open More block) and above the credit strip: where the
        /// character is framed.</summary>
        public Rect Framing;
        /// <summary>The motion credit strip's row at the bottom centre of the free centre.</summary>
        public Rect Credit;
        /// <summary>The help overlay's column, centred in the free centre.</summary>
        public Rect Help;
        /// <summary>The Hub card's column.</summary>
        public Rect Hub;
        public LayoutStep Step;
        public bool DebugOpen;

        public bool HasRight => DebugOpen;
        public bool LeftRail => Step >= LayoutStep.LeftRail;
        public bool DebugOverlays => Step == LayoutStep.DebugOverlay;
        public float FreeFraction => Screen.width > 0f ? FreeCentre.width / Screen.width : 0f;
    }

    /// <summary>
    /// The sample app's layout solver: a left column for the scene panel, a right column for the Semantic debug panel
    /// and a free centre between them, with the View bar region reserved at its top. Engine-free: it reads no screen,
    /// scene or component, so the same inputs always give the same regions.
    /// </summary>
    public static class PanelLayout
    {
        public const float Margin = 10f;
        public const float LeftWidth = 340f;
        public const float LeftMinWidth = 300f;
        public const float RailWidth = 44f;
        public const float RightMinWidth = 480f;
        public const float RightMaxWidth = 520f;
        public const float RightFraction = 0.26f;
        public const float RightFallbackWidth = 460f;
        public const float ViewBarMaxWidth = 640f;
        public const float ViewBarHeight = 124f;
        public const float MoreGap = 4f;
        public const float MoreHeight = 94f;
        public const float CreditHeight = 24f;
        public const float CreditBottom = 6f;
        public const float HelpWidth = 420f;
        public const float HubMaxWidth = 720f;

        /// <summary>Below this share of the width the solver takes steps 1 and 2.</summary>
        public const float NarrowBelow = 0.45f;
        /// <summary>Below this share of the width the solver takes steps 3 and 4.</summary>
        public const float RailBelow = 0.40f;

        /// <summary>The Debug column at width <paramref name="screenWidth"/> before any fallback step.</summary>
        public static float RightWidth(float screenWidth) =>
            Mathf.Clamp((float)Math.Floor(RightFraction * screenWidth + 0.5f), RightMinWidth, RightMaxWidth);

        public static PanelRegions Solve(float width, float height, bool debugOpen, bool moreOpen = false)
        {
            float left = LeftWidth;
            float right = debugOpen ? RightWidth(width) : 0f;
            // Four margins with the Debug column, three without it.
            float margins = Margin * (debugOpen ? 4f : 3f);
            float Free() => width - margins - left - right;

            var step = LayoutStep.None;
            if (Free() < NarrowBelow * width)
            {
                left = LeftMinWidth;
                step = LayoutStep.NarrowLeft;
                if (debugOpen && Free() < NarrowBelow * width)
                {
                    right = RightFallbackWidth;
                    step = LayoutStep.NarrowRight;
                }
            }
            bool overlay = false;
            if (Free() < RailBelow * width)
            {
                left = RailWidth;
                step = LayoutStep.LeftRail;
                if (debugOpen && Free() < RailBelow * width)
                {
                    overlay = true;
                    step = LayoutStep.DebugOverlay;
                }
            }

            var r = new PanelRegions { Screen = new Rect(0f, 0f, width, height), Step = step, DebugOpen = debugOpen };
            float columnHeight = Mathf.Max(0f, height - 2f * Margin);
            r.Left = new Rect(Margin, Margin, left, columnHeight);
            r.Right = new Rect(width - Margin - right, Margin, right, columnHeight);
            float freeX = r.Left.xMax + Margin;
            float freeRight = debugOpen && !overlay ? r.Right.xMin - Margin : width - Margin;
            r.FreeCentre = new Rect(freeX, Margin, Mathf.Max(0f, freeRight - freeX), columnHeight);

            float centre = r.FreeCentre.center.x;
            float barWidth = Mathf.Clamp(r.FreeCentre.width - 2f * Margin, 0f, ViewBarMaxWidth);
            r.ViewBar = new Rect(centre - barWidth * 0.5f, Margin, barWidth, ViewBarHeight);
            r.More = moreOpen ? new Rect(r.ViewBar.x, r.ViewBar.yMax + MoreGap, barWidth, MoreHeight) : new Rect(r.ViewBar.x, r.ViewBar.yMax, barWidth, 0f);
            float framingTop = (moreOpen ? r.More.yMax : r.ViewBar.yMax) + Margin;
            float creditTop = height - CreditBottom - CreditHeight;
            r.Credit = new Rect(r.FreeCentre.x, creditTop, r.FreeCentre.width, CreditHeight);
            r.Framing = new Rect(r.FreeCentre.x, framingTop, r.FreeCentre.width, Mathf.Max(0f, creditTop - Margin - framingTop));
            float helpWidth = Mathf.Min(HelpWidth, r.FreeCentre.width);
            r.Help = new Rect(centre - helpWidth * 0.5f, r.Framing.y, helpWidth, r.Framing.height);
            r.Hub = new Rect(Margin, Margin, Mathf.Max(0f, Mathf.Min(HubMaxWidth, width - 2f * Margin)), columnHeight);
            return r;
        }

        /// <summary>
        /// Whether UI size <paramref name="scale"/> fits a screen of <paramref name="screenWidth"/> x
        /// <paramref name="screenHeight"/> pixels: with the Debug panel open the solver needs neither the rail nor the
        /// overlay. A size that does not fit is dimmed on the Hub.
        /// </summary>
        public static bool ScaleFits(float screenWidth, float screenHeight, float scale)
        {
            if (scale <= 0f) return false;
            return Solve(screenWidth / scale, screenHeight / scale, true).Step < LayoutStep.LeftRail;
        }
    }
}
