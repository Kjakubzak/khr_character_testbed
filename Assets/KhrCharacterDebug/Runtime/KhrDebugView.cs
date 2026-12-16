using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace KhrCharacterDebug
{
    /// <summary>One tool section of the Debug panel, plus any 3D overlay it draws.</summary>
    public abstract class KhrDebugView
    {
        public abstract DebugTool Tool { get; }
        public abstract string Title { get; }

        /// <summary>The plain "what this is / is not" line every section opens with.</summary>
        public abstract string WhatThisIs { get; }

        public virtual DebugClass[] Badges => null;

        public abstract void Build(RectTransform body, GameObject subject, KhrCharacterSemanticDebug owner, string note);

        /// <summary>About 10 Hz, unless the readouts are frozen.</summary>
        public virtual void LiveRefresh() { }

        /// <summary>About once a second.</summary>
        public virtual void SlowRefresh() { }

        public virtual void DrawWorld(KhrDebugDraw draw, GameObject subject, KhrCharacterSemanticDebug owner) { }

        public virtual void Dispose() { }

        // ── Row helpers ────────────────────────────────────────────────

        /// <summary>
        /// One fact in its class colour. FILE facts sit in a blue-framed cell; violations, warnings and absent values
        /// lead with their badge, so the meaning never rests on colour alone.
        /// </summary>
        public static Text ClassRow(Transform parent, DebugClass cls, string text)
        {
            var row = KhrDebugPanel.Row(parent, "Row", 6f);
            if (cls == DebugClass.File)
            {
                KhrDebugTheme.AddOutline(row, new Color(0f, 114f / 255f, 178f / 255f, 0.75f), 4);
                row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(6, 6, 2, 2);
            }
            if (cls == DebugClass.Violation || cls == DebugClass.Warning || cls == DebugClass.Absent ||
                cls == DebugClass.Host || cls == DebugClass.SpecCalc)
                KhrDebugTheme.Chip(row, cls);
            var color = cls == DebugClass.Credit ? KhrDebugTheme.TextSecondary : SemanticDebugStyle.TextColor(cls);
            var style = SemanticDebugStyle.For(cls).Italic ? FontStyle.Italic : FontStyle.Normal;
            return KhrDebugTheme.WrappingLabel(row, text, SemanticDebugStyle.Panel.FontSize, color, style);
        }

        /// <summary>A column heading: the class chip and its legend words.</summary>
        public static void ColumnHeading(Transform parent, DebugClass cls, string legend)
        {
            var row = KhrDebugPanel.Row(parent, "Heading", 6f);
            KhrDebugTheme.Chip(row, cls);
            var t = KhrDebugTheme.Label(row, legend, SemanticDebugStyle.Panel.FontSizeSmall, KhrDebugTheme.TextSecondary, FontStyle.Bold);
            t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        public static Text Note(Transform parent, string text) =>
            KhrDebugTheme.WrappingLabel(parent, text, SemanticDebugStyle.Panel.FontSizeSmall, KhrDebugTheme.TextMuted, FontStyle.Italic);

        protected static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--) KhrFind.Destroy(parent.GetChild(i).gameObject);
        }
    }

    /// <summary>U-D1: FILE | UNITY | POLICY columns with the reason chain for each status.</summary>
    public sealed class ProvenanceView : KhrDebugView
    {
        public override DebugTool Tool => DebugTool.Provenance;
        public override string Title => "Provenance card";
        public override string WhatThisIs => ProvenanceCard.WhatThisIs;

        private RectTransform _body;
        private GameObject _subject;
        private string _key;

        public override void Build(RectTransform body, GameObject subject, KhrCharacterSemanticDebug owner, string note)
        {
            _body = body;
            _subject = subject;
            Render(ProvenanceCard.Build(subject));
        }

        public override void SlowRefresh()
        {
            if (_body == null) return;
            var rows = ProvenanceCard.Build(_subject);
            if (Key(rows) != _key) Render(rows);
        }

        private static string Key(List<CardRow> rows) => string.Join("\n", rows.Select(r => (int)r.Class + r.Text));

        private void Render(List<CardRow> rows)
        {
            _key = Key(rows);
            Clear(_body);
            Section(rows, CardColumn.File, DebugClass.File, SemanticDebugStyle.LegendText(DebugClass.File));
            Section(rows, CardColumn.Unity, DebugClass.Derived, SemanticDebugStyle.LegendText(DebugClass.Derived));
            Section(rows, CardColumn.Policy, DebugClass.Policy, SemanticDebugStyle.LegendText(DebugClass.Policy));
        }

        private void Section(List<CardRow> rows, CardColumn column, DebugClass heading, string legend)
        {
            ColumnHeading(_body, heading, legend);
            foreach (var row in rows.Where(r => r.Column == column))
                ClassRow(_body, row.Class, row.Text);
        }
    }
}
