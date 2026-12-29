using UnityEngine;
using UnityEngine.EventSystems;

namespace KhrCharacterDebug
{
    /// <summary>
    /// Lets the user move a runtime uGUI panel by dragging its title bar, or resize it by dragging a grip
    /// that sits in the panel's free corner (the one opposite its pivot, so it works for panels docked to any corner).
    /// Sizes are clamped between <see cref="MinSize"/> and the screen; a moved panel keeps its title on screen.
    /// </summary>
    public class KhrPanelDrag : MonoBehaviour, IDragHandler
    {
        public enum DragMode { Move, Resize }

        public static readonly Vector2 MinSize = new Vector2(220f, 160f);
        private const float KeepVisible = 40f;

        private RectTransform _panel;
        private DragMode _mode;
        private Canvas _canvas;

        public void Init(RectTransform panel, DragMode mode)
        {
            _panel = panel;
            _mode = mode;
            _canvas = panel != null ? panel.GetComponentInParent<Canvas>() : null;
        }

        // Callers may re-dock the panel after creation, so the grip follows the current pivot.
        private void LateUpdate()
        {
            if (_mode != DragMode.Resize || _panel == null) return;
            var grip = (RectTransform)transform;
            // Drawn last, so the scroll view never covers the grip or takes its clicks.
            if (grip.GetSiblingIndex() != grip.parent.childCount - 1) grip.SetAsLastSibling();
            var p = _panel.pivot;
            var corner = new Vector2(p.x < 0.5f ? 1f : 0f, p.y < 0.5f ? 1f : 0f);
            if (grip.anchorMin == corner && grip.pivot == corner) return;
            grip.anchorMin = grip.anchorMax = grip.pivot = corner;
            grip.anchoredPosition = new Vector2(corner.x > 0.5f ? -3f : 3f, corner.y > 0.5f ? -3f : 3f);
            // The grip sprite is drawn for the bottom-right corner; mirror it into the others.
            grip.localScale = new Vector3(corner.x > 0.5f ? 1f : -1f, corner.y > 0.5f ? -1f : 1f, 1f);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_panel == null) return;
            float scale = _canvas != null && _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
            Vector2 delta = eventData.delta / scale;

            if (_mode == DragMode.Move)
            {
                _panel.anchoredPosition += delta;
                KeepOnScreen(scale);
                return;
            }

            var p = _panel.pivot;
            // The shown size, not sizeDelta: on a stretched axis (a docked column) sizeDelta is relative to the screen.
            var size = _panel.rect.size;
            size.x += p.x < 0.5f ? delta.x : -delta.x;
            size.y += p.y < 0.5f ? delta.y : -delta.y;
            Vector2 max = _canvas != null ? Room((RectTransform)_canvas.rootCanvas.transform, p.y < 0.5f)
                : new Vector2(Screen.width, Screen.height) / scale;
            size.x = Mathf.Clamp(size.x, MinSize.x, Mathf.Max(MinSize.x, max.x));
            size.y = Mathf.Clamp(size.y, MinSize.y, Mathf.Max(MinSize.y, max.y));
            _panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
            _panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
        }

        // The panel grows away from its pivot edge, so its height may only use the room on that side: the grip stays on
        // the screen.
        private Vector2 Room(RectTransform screen, bool growsUp)
        {
            var corners = new Vector3[4];
            _panel.GetWorldCorners(corners);
            float bottom = screen.InverseTransformPoint(corners[0]).y, top = screen.InverseTransformPoint(corners[1]).y;
            return new Vector2(screen.rect.width, growsUp ? screen.rect.yMax - bottom : top - screen.rect.yMin);
        }

        // Screen-space-overlay world corners are screen pixels. Keep the top edge (the title) on screen and at least
        // KeepVisible pixels of the panel inside the left and right edges.
        private void KeepOnScreen(float scale)
        {
            var corners = new Vector3[4];
            _panel.GetWorldCorners(corners);
            Vector2 min = corners[0], max = corners[2];
            float keep = KeepVisible * scale;
            Vector2 fix = Vector2.zero;
            if (max.x < keep) fix.x = keep - max.x;
            else if (min.x > Screen.width - keep) fix.x = Screen.width - keep - min.x;
            if (max.y > Screen.height) fix.y = Screen.height - max.y;
            else if (max.y < keep) fix.y = keep - max.y;
            _panel.anchoredPosition += fix / scale;
        }
    }
}
