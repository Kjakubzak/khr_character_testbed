using UnityEngine;

namespace KhrCharacterDebug
{
    /// <summary>
    /// Scrolling an opened section's top to the top of the panel's viewport. The last section is often shorter than
    /// the viewport, so the content gets bottom padding that lets its top get there.
    /// </summary>
    public static class PanelScroll
    {
        public const float Margin = 4f;

        /// <summary>Padding to add below the content so <see cref="ScrollTo"/> is not clamped short of the section.</summary>
        public static float TailPadding(float sectionTop, float viewportHeight, float contentHeightWithoutPadding)
        {
            float target = sectionTop - Margin;
            return target <= 0f ? 0f : Mathf.Max(0f, target + viewportHeight - contentHeightWithoutPadding);
        }

        /// <summary>The content offset that puts the section's top just below the viewport's top, as far as the content allows.</summary>
        public static float ScrollTo(float sectionTop, float viewportHeight, float contentHeight) =>
            Mathf.Clamp(sectionTop - Margin, 0f, Mathf.Max(0f, contentHeight - viewportHeight));
    }
}
