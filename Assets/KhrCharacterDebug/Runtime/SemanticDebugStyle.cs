using System.Collections.Generic;
using UnityEngine;

namespace KhrCharacterDebug
{
    /// <summary>The nine visual classes of the shared debug vocabulary.</summary>
    public enum DebugClass { File, SpecCalc, Derived, Policy, Violation, Warning, Absent, Host, Credit }

    /// <summary>
    /// C# copy of <c>Shared~/debug-tokens.json</c> (<see cref="Version"/>). Edit the JSON first, then this
    /// class. A test compares the two. The word gives the meaning. Colour and shape give the same information again.
    /// </summary>
    public static class SemanticDebugStyle
    {
        public const string Version = "khr-debug-tokens/1";
        public const string SpecRevision = "d854c22f";

        public sealed class ClassToken
        {
            public string Legend, Badge, Fill, Text, TextOnFill, Shape, Line, Layer, Glyph, AsciiGlyph, FillStyle;
            public bool Italic;
        }

        private static readonly Dictionary<DebugClass, ClassToken> Classes = new Dictionary<DebugClass, ClassToken>
        {
            [DebugClass.File] = new ClassToken { Legend = "In the file", Badge = "FILE", Fill = "#0072B2", Text = "#56B4E9", TextOnFill = "#FFFFFF", Shape = "circle", Line = "solid", Layer = "file" },
            [DebugClass.SpecCalc] = new ClassToken { Legend = "Spec formula (inputs: ...)", Badge = "SPEC-CALC", Fill = "#0072B2", Text = "#56B4E9", TextOnFill = "#FFFFFF", Shape = "dashed-circle", Line = "dashed", Layer = "spec-calc", Italic = true, FillStyle = "outline" },
            [DebugClass.Derived] = new ClassToken { Legend = "Made by {tool}", Badge = "{TOOL}", Fill = "#CC79A7", Text = "#CC79A7", TextOnFill = "#000000", Shape = "square", Line = "solid", Layer = "derived" },
            [DebugClass.Policy] = new ClassToken { Legend = "Chosen by this app", Badge = "POLICY", Fill = "#E69F00", Text = "#E69F00", TextOnFill = "#000000", Shape = "triangle", Line = "solid", Layer = "policy" },
            [DebugClass.Violation] = new ClassToken { Legend = "Does not obey a spec MUST", Badge = "SPEC", Fill = "#D55E00", Text = "#D55E00", TextOnFill = "#FFFFFF", Shape = "octagon", Line = "solid", Glyph = "✖", AsciiGlyph = "[X]" },
            [DebugClass.Warning] = new ClassToken { Legend = "{tool} says ...", Badge = "{TOOL}", Fill = "#CC79A7", Text = "#CC79A7", TextOnFill = "#000000", Shape = "outlined-square", Line = "solid", Glyph = "⚠", AsciiGlyph = "[!]", FillStyle = "outline" },
            [DebugClass.Absent] = new ClassToken { Legend = "Not in the file, or ignored", Badge = "n/a", Fill = "#8C8C8C", Text = "#8C8C8C", TextOnFill = "#000000", Shape = "none", Line = "dotted", Italic = true, Glyph = "—", AsciiGlyph = "-" },
            [DebugClass.Host] = new ClassToken { Legend = "The host decides ({ref})", Badge = "HOST-DEFINED", Fill = "#999999", Text = "#999999", TextOnFill = "#000000", Shape = "none", Line = "dotted" },
            [DebugClass.Credit] = new ClassToken { Legend = "Credit", Badge = "CREDIT", Fill = "#FFFFFF", Text = "#FFFFFF", TextOnFill = "#000000", Shape = "none", Line = "none" },
        };

        public static ClassToken For(DebugClass c) => Classes[c];

        public const string ToolTag = "UNITY";
        public const string ToolLegend = "Made by Unity";
        public const string PolicyLegend = "Chosen by this app";

        public static class Panel
        {
            public const string Background = "#15171C";
            public const float BackgroundAlpha = 0.92f;
            public const string Surface = "#1E2128";
            public const string SurfaceRaised = "#272B34";
            public const string Border = "#343A46";
            public const string TextPrimary = "#E8EAED";
            public const string TextSecondary = "#C8C8C8";
            public const string TextMuted = "#8C8C8C";
            public const string Accent = "#56B4E9";
            public const int Radius = 8;
            public const int RowHeight = 22;
            public const int FontSize = 13;
            public const int FontSizeSmall = 11;
        }

        public const string BarLegend = "outline = u (host input), fill = v (after suppression)";
        public const string DiagnosticBanner = "Diagnostic view: this shows content that the hints hide. You turned it on.";

        public static readonly string[] Rules =
        {
            "Use vermillion only for file data that does not obey a spec MUST. The source must be a validator report, or a check that a tested table maps to a cited spec line.",
            "Load failures, incomplete validation, Humanoid Degraded, unbound projections and free-text importer errors are tool warnings. Show them in purple, worded '<tool> says ...'.",
            "A live value changes brightness or thickness. It does not change hue.",
            "A shape always means the same class. The text label names the feature.",
            "The index identifies an item. A name is only a label.",
            "Display names follow the spec: camera hint label > node.name > role; node visibility hint label > node.name > roles; primitive visibility hint label > roles. Names come from the file.",
            "Each SPEC-CALC value lists its inputs and who chose them.",
            "Each section starts with one plain line that says what it is and what it is not.",
            "A diagnostic view shows a banner.",
            "Show file names only. Do not show absolute paths.",
            "If a glyph does not render, use the ASCII tag in the same colour.",
        };

        /// <summary>
        /// The Unicode glyphs may render as boxes in <c>LegacyRuntime.ttf</c>; the ASCII tags carry the same colours.
        /// </summary>
        public static bool UseUnicodeGlyphs = false;

        public static string Glyph(DebugClass c)
        {
            var token = For(c);
            return UseUnicodeGlyphs ? token.Glyph : token.AsciiGlyph;
        }

        /// <summary>The chip text: the badge word with the tool tag filled in, prefixed by the class glyph if any.</summary>
        public static string BadgeText(DebugClass c)
        {
            string badge = For(c).Badge.Replace("{TOOL}", ToolTag);
            string glyph = c == DebugClass.Absent ? null : Glyph(c);
            return string.IsNullOrEmpty(glyph) ? badge : glyph + " " + badge;
        }

        public static string LegendText(DebugClass c)
        {
            switch (c)
            {
                case DebugClass.Derived: return ToolLegend;
                case DebugClass.Policy: return PolicyLegend;
                case DebugClass.Warning: return "Unity says ...";
                default: return For(c).Legend;
            }
        }

        public static Color Fill(DebugClass c) => ToColor(For(c).Fill);
        public static Color TextColor(DebugClass c) => ToColor(For(c).Text);
        public static Color TextOnFill(DebugClass c) => ToColor(For(c).TextOnFill);

        /// <summary>Parses <c>#RRGGBB</c> without the engine (ColorUtility is native).</summary>
        public static Color ToColor(string hex, float alpha = 1f)
        {
            if (string.IsNullOrEmpty(hex) || hex.Length != 7 || hex[0] != '#') return new Color(1f, 0f, 1f, alpha);
            int value = System.Convert.ToInt32(hex.Substring(1), 16);
            return new Color(((value >> 16) & 0xFF) / 255f, ((value >> 8) & 0xFF) / 255f, (value & 0xFF) / 255f, alpha);
        }

        /// <summary>Wraps text in a uGUI rich-text colour tag for the class.</summary>
        public static string Rich(DebugClass c, string text)
        {
            string body = "<color=" + For(c).Text + ">" + text + "</color>";
            return For(c).Italic ? "<i>" + body + "</i>" : body;
        }
    }
}
