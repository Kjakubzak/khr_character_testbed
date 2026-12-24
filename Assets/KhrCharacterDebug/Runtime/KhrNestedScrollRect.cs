using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KhrCharacterDebug
{
    /// <summary>
    /// A vertical list inside another scroll view. Wheel and drag movement it cannot use (at its top or bottom, when
    /// its content fits, or sideways) goes to the enclosing <see cref="ScrollRect"/>, so the outer panel still scrolls.
    /// </summary>
    public class KhrNestedScrollRect : ScrollRect
    {
        private bool _dragGoesToParent;

        /// <param name="towardTop">Positive to move toward the top of the list, negative toward the bottom, 0 sideways.</param>
        public static bool ShouldForward(bool contentFits, float verticalNormalized, float towardTop, float epsilon = 0.001f)
        {
            if (contentFits || towardTop == 0f) return true;
            return towardTop > 0f ? verticalNormalized >= 1f - epsilon : verticalNormalized <= epsilon;
        }

        private ScrollRect Parent => transform.parent != null ? transform.parent.GetComponentInParent<ScrollRect>() : null;

        private bool ContentFits =>
            content == null || content.rect.height <= (viewport != null ? viewport.rect.height : ((RectTransform)transform).rect.height) + 0.5f;

        public override void OnScroll(PointerEventData data)
        {
            var parent = Parent;
            if (parent != null && ShouldForward(ContentFits, verticalNormalizedPosition, data.scrollDelta.y)) parent.OnScroll(data);
            else base.OnScroll(data);
        }

        public override void OnInitializePotentialDrag(PointerEventData data)
        {
            base.OnInitializePotentialDrag(data);
            var parent = Parent;
            if (parent != null) parent.OnInitializePotentialDrag(data);
        }

        public override void OnBeginDrag(PointerEventData data)
        {
            var parent = Parent;
            float towardTop = Mathf.Abs(data.delta.x) > Mathf.Abs(data.delta.y) ? 0f : -data.delta.y;
            _dragGoesToParent = parent != null && ShouldForward(ContentFits, verticalNormalizedPosition, towardTop);
            if (_dragGoesToParent) parent.OnBeginDrag(data);
            else base.OnBeginDrag(data);
        }

        public override void OnDrag(PointerEventData data)
        {
            var parent = Parent;
            if (_dragGoesToParent && parent != null) parent.OnDrag(data);
            else base.OnDrag(data);
        }

        public override void OnEndDrag(PointerEventData data)
        {
            var parent = Parent;
            if (_dragGoesToParent && parent != null) parent.OnEndDrag(data);
            else base.OnEndDrag(data);
            _dragGoesToParent = false;
        }
    }
}
