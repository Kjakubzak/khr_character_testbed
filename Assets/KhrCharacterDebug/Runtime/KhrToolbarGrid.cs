using UnityEngine;
using UnityEngine.UI;

namespace KhrCharacterDebug
{
    /// <summary>
    /// A grid whose cells share the available width: as many columns as fit at <see cref="MinCellWidth"/>, up to
    /// <see cref="MaxColumns"/>, so the toolbar fits any panel width down to the drag minimum.
    /// </summary>
    public class KhrToolbarGrid : GridLayoutGroup
    {
        public float MinCellWidth = 96f;
        public int MaxColumns = 4;

        public static (int Columns, float CellWidth) Fit(float width, float minCell, int maxColumns, float spacing)
        {
            int columns = Mathf.Clamp(Mathf.FloorToInt((width + spacing) / (minCell + spacing)), 1, Mathf.Max(1, maxColumns));
            float cell = Mathf.Max(1f, (width - (columns - 1) * spacing) / columns);
            return (columns, cell);
        }

        // One column is the least it needs; the panel gives it the rest of the width.
        public override void CalculateLayoutInputHorizontal()
        {
            base.CalculateLayoutInputHorizontal();
            float min = padding.horizontal + MinCellWidth;
            SetLayoutInputForAxis(min, min, -1f, 0);
        }

        public override void SetLayoutHorizontal()
        {
            ApplyFit();
            base.SetLayoutHorizontal();
        }

        public override void CalculateLayoutInputVertical()
        {
            ApplyFit();
            base.CalculateLayoutInputVertical();
        }

        // The fields, not the properties: the properties mark the layout dirty, which is not allowed mid-rebuild.
        private void ApplyFit()
        {
            float width = rectTransform.rect.width - padding.horizontal;
            if (width <= 0f) return;
            var (columns, cell) = Fit(width, MinCellWidth, MaxColumns, m_Spacing.x);
            m_Constraint = Constraint.FixedColumnCount;
            m_ConstraintCount = columns;
            m_CellSize = new Vector2(cell, m_CellSize.y);
        }
    }
}
