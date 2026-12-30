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
        /// One fact in its class colour. FILE facts sit in a cell framed in the FILE rule colour; violations, warnings
        /// and absent values lead with their badge, so the meaning never rests on colour alone.
        /// </summary>
        public static Text ClassRow(Transform parent, DebugClass cls, string text)
        {
            var row = KhrDebugPanel.Row(parent, "Row", 6f);
            if (cls == DebugClass.File)
            {
                var frame = KhrDebugTheme.FileRule;
                KhrDebugTheme.AddOutline(row, new Color(frame.r, frame.g, frame.b, 0.75f), 4);
                row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(6, 6, 2, 2);
            }
            if (cls == DebugClass.Violation) ViolationRule(row);
            if (cls == DebugClass.Violation || cls == DebugClass.Warning || cls == DebugClass.Absent ||
                cls == DebugClass.Host || cls == DebugClass.SpecCalc)
                KhrDebugTheme.Chip(row, cls);
            // Vermillion text is 4.17:1 on the card; the rule and the chip carry the colour instead.
            var color = cls == DebugClass.Credit ? KhrDebugTheme.TextSecondary
                : cls == DebugClass.Violation ? KhrDebugTheme.TextPrimary
                : SemanticDebugStyle.TextColor(cls);
            var style = SemanticDebugStyle.For(cls).Italic ? FontStyle.Italic : FontStyle.Normal;
            return KhrDebugTheme.WrappingLabel(row, text, KhrDebugTheme.BodyFontSize, color, style);
        }

        // A 3 px vermillion rule down the row's left edge.
        private static void ViolationRule(RectTransform row)
        {
            var go = new GameObject("Rule", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            var rt = (RectTransform)go.transform;
            rt.SetParent(row, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(3f, 0f);
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            var image = go.GetComponent<Image>();
            image.color = SemanticDebugStyle.Fill(DebugClass.Violation);
            image.raycastTarget = false;
            row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(8, 0, 1, 1);
        }

        /// <summary>A column heading: the class chip and its legend words.</summary>
        public static void ColumnHeading(Transform parent, DebugClass cls, string legend)
        {
            var row = KhrDebugPanel.Row(parent, "Heading", 6f);
            KhrDebugTheme.Chip(row, cls);
            var t = KhrDebugTheme.Label(row, legend, KhrDebugTheme.SmallFontSize, KhrDebugTheme.TextSecondary, FontStyle.Bold);
            t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        /// <summary>A help line or note: upright 12 px hint text (italic is only for SPEC-CALC and n/a).</summary>
        public static Text Note(Transform parent, string text) =>
            KhrDebugTheme.WrappingLabel(parent, text, KhrDebugTheme.SmallFontSize, KhrDebugTheme.HintText);

        internal static void ClearBody(Transform parent) => Clear(parent);

        protected static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--) KhrFind.Discard(parent.GetChild(i).gameObject);
        }
    }

    /// <summary>U-D1: FILE | UNITY | POLICY columns with the reason chain for each status.</summary>
    public sealed class ProvenanceView : KhrDebugView
    {
        public override DebugTool Tool => DebugTool.Provenance;
        public override string Title => "Provenance card";
        public override string WhatThisIs => ProvenanceCard.WhatThisIs;

        /// <summary>A scene note: add the per-capability "why" chains and the missing roles.</summary>
        public const string ExpandedNote = "expanded";

        private RectTransform _body;
        private GameObject _subject;
        private string _key;
        private bool _expanded;

        public override void Build(RectTransform body, GameObject subject, KhrCharacterSemanticDebug owner, string note)
        {
            _body = body;
            _subject = subject;
            _expanded = note == ExpandedNote;
            Render(Rows());
        }

        public override void SlowRefresh()
        {
            if (_body == null) return;
            var rows = Rows();
            if (Key(rows) != _key) Render(rows);
        }

        // The expanded chains ride along in the change key, so they refresh with the card.
        private List<CardRow> Rows()
        {
            if (!_expanded) return ProvenanceCard.Build(_subject);
            _card = ProvenanceCard.Expanded(_subject);
            return _card.Card.Concat(_card.Chains.SelectMany(c => c.Steps)).Concat(_card.MissingRoles).ToList();
        }

        private ExpandedCard _card;

        private static string Key(List<CardRow> rows) => string.Join("\n", rows.Select(r => (int)r.Class + r.Text));

        private void Render(List<CardRow> rows)
        {
            _key = Key(rows);
            Clear(_body);
            var card = _expanded ? _card.Card : rows;
            Section(card, CardColumn.File, DebugClass.File, SemanticDebugStyle.LegendText(DebugClass.File));
            Section(card, CardColumn.Unity, DebugClass.Derived, SemanticDebugStyle.LegendText(DebugClass.Derived));
            Section(card, CardColumn.Policy, DebugClass.Policy, SemanticDebugStyle.LegendText(DebugClass.Policy));
            if (!_expanded) return;
            ColumnHeading(_body, DebugClass.Derived, "Why each capability has its status: status, cause, file fact");
            if (_card.Chains.Count == 0) ClassRow(_body, DebugClass.Absent, "No KhrCharacter capabilities on this subject");
            foreach (var chain in _card.Chains)
            {
                var block = KhrDebugPanel.Column(_body, "Why" + chain.Capability, 1f);
                block.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 0, 2, 4);
                for (int i = 0; i < chain.Steps.Count; i++)
                {
                    var step = chain.Steps[i];
                    var text = ClassRow(block, step.Class, step.Text);
                    // Causes and the file fact sit under their status line.
                    if (i > 0) text.transform.parent.GetComponent<HorizontalLayoutGroup>().padding.left = 16;
                }
            }
            ColumnHeading(_body, DebugClass.Derived, "Missing roles");
            foreach (var row in _card.MissingRoles) ClassRow(_body, row.Class, row.Text);
        }

        private void Section(List<CardRow> rows, CardColumn column, DebugClass heading, string legend)
        {
            ColumnHeading(_body, heading, legend);
            foreach (var row in rows.Where(r => r.Column == column))
                ClassRow(_body, row.Class, row.Text);
        }
    }
}
