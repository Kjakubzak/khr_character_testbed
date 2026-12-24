using System.Collections.Generic;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityEngine;
using KhrCharacterDebug;

namespace KhrCharacterDebug.Tests
{
    /// <summary>
    /// <see cref="SemanticDebugStyle"/> is the C# copy of the vendored <c>Shared~/debug-tokens.json</c>;
    /// every value must match it so Unity, three.js, Blender and the validator share one visual vocabulary.
    /// </summary>
    public class SemanticDebugStyleTests
    {
        private static readonly Dictionary<string, DebugClass> ClassKeys = new Dictionary<string, DebugClass>
        {
            { "file", DebugClass.File }, { "specCalc", DebugClass.SpecCalc }, { "derived", DebugClass.Derived },
            { "policy", DebugClass.Policy }, { "violation", DebugClass.Violation }, { "warning", DebugClass.Warning },
            { "absent", DebugClass.Absent }, { "host", DebugClass.Host }, { "credit", DebugClass.Credit },
        };

        [Test]
        public void VersionAndSpecRevisionMatchTheVendoredTokens()
        {
            var json = SemanticDebugTestData.Tokens();
            Assert.AreEqual((string)json["version"], SemanticDebugStyle.Version);
            Assert.AreEqual("khr-debug-tokens/1", SemanticDebugStyle.Version);
            Assert.AreEqual((string)json["specRevision"], SemanticDebugStyle.SpecRevision);
        }

        [Test]
        public void EveryClassMatchesTheVendoredTokens()
        {
            var classes = (JObject)SemanticDebugTestData.Tokens()["classes"];
            Assert.AreEqual(classes.Count, ClassKeys.Count, "a class was added to the tokens file");
            foreach (var property in classes.Properties())
            {
                var expected = (JObject)property.Value;
                var token = SemanticDebugStyle.For(ClassKeys[property.Name]);
                string where = property.Name;
                Assert.AreEqual((string)expected["legend"], token.Legend, where);
                Assert.AreEqual((string)expected["badge"], token.Badge, where);
                Assert.AreEqual((string)expected["fill"], token.Fill, where);
                Assert.AreEqual((string)expected["text"], token.Text, where);
                Assert.AreEqual((string)expected["textOnFill"], token.TextOnFill, where);
                Assert.AreEqual((string)expected["shape"], token.Shape, where);
                Assert.AreEqual((string)expected["line"], token.Line, where);
                Assert.AreEqual((string)expected["layer"], token.Layer, where);
                Assert.AreEqual((string)expected["glyph"], token.Glyph, where);
                Assert.AreEqual((string)expected["asciiGlyph"], token.AsciiGlyph, where);
                Assert.AreEqual((bool?)expected["italic"] ?? false, token.Italic, where);
                Assert.AreEqual((string)expected["fillStyle"], token.FillStyle, where);
            }
        }

        [Test]
        public void PanelThemeMatchesTheVendoredTokens()
        {
            var panel = (JObject)SemanticDebugTestData.Tokens()["panel"];
            Assert.AreEqual((string)panel["background"], SemanticDebugStyle.Panel.Background);
            Assert.AreEqual((float)panel["backgroundAlpha"], SemanticDebugStyle.Panel.BackgroundAlpha, 1e-6f);
            Assert.AreEqual((string)panel["surface"], SemanticDebugStyle.Panel.Surface);
            Assert.AreEqual((string)panel["surfaceRaised"], SemanticDebugStyle.Panel.SurfaceRaised);
            Assert.AreEqual((string)panel["border"], SemanticDebugStyle.Panel.Border);
            Assert.AreEqual((string)panel["textPrimary"], SemanticDebugStyle.Panel.TextPrimary);
            Assert.AreEqual((string)panel["textSecondary"], SemanticDebugStyle.Panel.TextSecondary);
            Assert.AreEqual((string)panel["textMuted"], SemanticDebugStyle.Panel.TextMuted);
            Assert.AreEqual((string)panel["accent"], SemanticDebugStyle.Panel.Accent);
            Assert.AreEqual((int)panel["radius"], SemanticDebugStyle.Panel.Radius);
            Assert.AreEqual((int)panel["rowHeight"], SemanticDebugStyle.Panel.RowHeight);
            Assert.AreEqual((int)panel["fontSize"], SemanticDebugStyle.Panel.FontSize);
            Assert.AreEqual((int)panel["fontSizeSmall"], SemanticDebugStyle.Panel.FontSizeSmall);
        }

        [Test]
        public void SentencesTagsAndRulesMatchTheVendoredTokens()
        {
            var json = SemanticDebugTestData.Tokens();
            Assert.AreEqual((string)json["barLegend"], SemanticDebugStyle.BarLegend);
            Assert.AreEqual((string)json["diagnosticBanner"], SemanticDebugStyle.DiagnosticBanner);
            Assert.AreEqual((string)json["toolTags"]["unity"], SemanticDebugStyle.ToolTag);
            Assert.AreEqual((string)json["toolLegends"]["unity"], SemanticDebugStyle.ToolLegend);
            Assert.AreEqual((string)json["policyLegends"]["unity"], SemanticDebugStyle.PolicyLegend);
            CollectionAssert.AreEqual(((JArray)json["rules"]).ToObject<string[]>(), SemanticDebugStyle.Rules);
        }

        [Test]
        public void MotionCreditsMatchTheVendoredTokens()
        {
            var credits = SemanticDebugTestData.Tokens()["motionCredits"];
            Assert.AreEqual((string)credits["CMU_"], DebugCredits.CmuMotion);
            Assert.AreEqual((string)credits["Neutral_"], DebugCredits.HundredStyleMotion);
        }

        [Test]
        public void BadgesNameUnityForToolMadeValues()
        {
            Assert.AreEqual("UNITY", SemanticDebugStyle.BadgeText(DebugClass.Derived));
            Assert.AreEqual("[!] UNITY", SemanticDebugStyle.BadgeText(DebugClass.Warning));
            Assert.AreEqual("[X] SPEC", SemanticDebugStyle.BadgeText(DebugClass.Violation));
            Assert.AreEqual("POLICY", SemanticDebugStyle.BadgeText(DebugClass.Policy));
            Assert.AreEqual("SPEC-CALC", SemanticDebugStyle.BadgeText(DebugClass.SpecCalc));
            Assert.AreEqual("Made by Unity", SemanticDebugStyle.LegendText(DebugClass.Derived));
            Assert.AreEqual("Chosen by this sample", SemanticDebugStyle.LegendText(DebugClass.Policy));
        }

        [Test]
        public void AsciiGlyphsAreTheDefault()
        {
            Assert.IsFalse(SemanticDebugStyle.UseUnicodeGlyphs);
            Assert.AreEqual("[X]", SemanticDebugStyle.Glyph(DebugClass.Violation));
            Assert.AreEqual("[!]", SemanticDebugStyle.Glyph(DebugClass.Warning));
            Assert.AreEqual("-", SemanticDebugStyle.Glyph(DebugClass.Absent));
        }

        [TestCase("#0072B2", 0f, 114f / 255f, 178f / 255f)]
        [TestCase("#E69F00", 230f / 255f, 159f / 255f, 0f)]
        [TestCase("#FFFFFF", 1f, 1f, 1f)]
        public void HexColoursParseWithoutTheEngine(string hex, float r, float g, float b)
        {
            var c = SemanticDebugStyle.ToColor(hex);
            Assert.AreEqual(r, c.r, 1e-6f);
            Assert.AreEqual(g, c.g, 1e-6f);
            Assert.AreEqual(b, c.b, 1e-6f);
            Assert.AreEqual(1f, c.a, 1e-6f);
        }

        private static double Luminance(Color c)
        {
            double Channel(float v) => v <= 0.03928 ? v / 12.92 : System.Math.Pow((v + 0.055) / 1.055, 2.4);
            return 0.2126 * Channel(c.r) + 0.7152 * Channel(c.g) + 0.0722 * Channel(c.b);
        }

        private static double Contrast(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (System.Math.Max(la, lb) + 0.05) / (System.Math.Min(la, lb) + 0.05);
        }

        [Test]
        public void HintTextIsReadableOnTheSectionSurfaceAndStaysBelowSecondaryText()
        {
            double hint = Contrast(KhrDebugTheme.HintText, KhrDebugTheme.Surface);
            Assert.GreaterOrEqual(hint, 6.0, "small italic hint lines need more than the 4.8:1 of the n/a grey");
            Assert.Less(hint, Contrast(KhrDebugTheme.TextSecondary, KhrDebugTheme.Surface), "hints stay a step below secondary text");
        }

        [TestCase(null, "No subject loaded")]
        [TestCase("", "No subject loaded")]
        [TestCase("click Load character", "No subject loaded — click Load character")]
        public void TheNoSubjectLineTakesTheHostsHint(string hint, string expected)
        {
            Assert.AreEqual(expected, DebugText.NoSubject(hint));
        }

        [Test]
        public void TheSharedMutedGreyStaysOnTheToken()
        {
            var token = SemanticDebugStyle.ToColor(SemanticDebugStyle.Panel.TextMuted);
            Assert.AreEqual(token, KhrDebugTheme.TextMuted, "the sample panels' grip and placeholders do not change with the Debug panel's hint grey");
        }
    }
}
