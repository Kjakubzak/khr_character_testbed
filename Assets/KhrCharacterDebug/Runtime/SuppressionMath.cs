using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace KhrCharacterDebug
{
    /// <summary>One <c>KHR_character_expression_suppression</c> rule: the containing entry suppresses <see cref="Target"/>.</summary>
    public sealed class SuppressionEdge
    {
        public int Source;
        public int Target;
        public string Type;
        public double Amount = 1;
        public double Threshold;
        public bool HasThreshold;
    }

    public sealed class SuppressionTerm
    {
        public SuppressionEdge Edge;
        public double SourceU;
        public double Value;
    }

    public sealed class SuppressionTarget
    {
        public int Target;
        public double U;
        public readonly List<SuppressionTerm> Terms = new List<SuppressionTerm>();
        public double Sum;
        public double Clamped => Math.Min(1d, Math.Max(0d, Sum));
        public double V => U * (1d - Clamped);

        /// <summary>The SPEC-CALC line with its inputs, e.g. <c>v[78] = u[78]·(1 - clamp(Σ)) = 0.80·(1 - 1.00) = 0.00</c>.</summary>
        public string Formula() =>
            $"v[{Target}] = u[{Target}]·(1 - clamp(Σ)) = {SuppressionMath.F2(U)}·(1 - {SuppressionMath.F2(Clamped)}) = {SuppressionMath.F2(V)}";
    }

    /// <summary>
    /// Suppression as the spec defines it, recomputed per term so the graph can show each one:
    /// <c>v[t] = u[t]·(1 − clamp(Σ terms))</c>. Every term reads the source's <c>u</c>, never a suppressed value; a block
    /// counts only when <c>u</c> is strictly above its threshold; the sum is clamped once; custom types add 0.
    /// </summary>
    public static class SuppressionMath
    {
        public const string IgnoredThresholdCode = "KHR_CHARACTER_SUPPRESSION_IGNORED_THRESHOLD";

        public static List<SuppressionEdge> EdgesFrom(FileFacts file)
        {
            var edges = new List<SuppressionEdge>();
            if (file == null) return edges;
            foreach (var expression in file.Expressions)
                foreach (var s in expression.Suppressions)
                {
                    if (!s.Target.HasValue) continue;
                    edges.Add(new SuppressionEdge
                    {
                        Source = expression.Index,
                        Target = s.Target.Value,
                        Type = string.IsNullOrEmpty(s.Type) ? "blend" : s.Type,
                        Amount = s.Amount ?? 1d,
                        Threshold = s.Threshold ?? 0d,
                        HasThreshold = s.Threshold.HasValue,
                    });
                }
            return edges;
        }

        public static bool IsCustom(SuppressionEdge edge) => edge.Type != "block" && edge.Type != "blend";

        /// <summary>A threshold authored on a blend has no effect; validators warn about it, it is not an error.</summary>
        public static bool IgnoredThreshold(SuppressionEdge edge) => edge.Type == "blend" && edge.HasThreshold;

        public static double Term(SuppressionEdge edge, double sourceU)
        {
            switch (edge.Type)
            {
                case "blend": return edge.Amount * sourceU;
                case "block": return sourceU > edge.Threshold ? edge.Amount : 0d;
                default: return 0d;
            }
        }

        public static Dictionary<int, SuppressionTarget> Evaluate(IReadOnlyList<double> u, IEnumerable<SuppressionEdge> edges)
        {
            var targets = new Dictionary<int, SuppressionTarget>();
            foreach (var edge in edges)
            {
                if (edge.Target < 0 || edge.Target >= u.Count || edge.Source < 0 || edge.Source >= u.Count) continue;
                if (!targets.TryGetValue(edge.Target, out var target))
                    targets[edge.Target] = target = new SuppressionTarget { Target = edge.Target, U = u[edge.Target] };
                double value = Term(edge, u[edge.Source]);
                target.Terms.Add(new SuppressionTerm { Edge = edge, SourceU = u[edge.Source], Value = value });
                target.Sum += value;
            }
            return targets;
        }

        public static double[] V(IReadOnlyList<double> u, IEnumerable<SuppressionEdge> edges)
        {
            var v = u.ToArray();
            foreach (var target in Evaluate(u, edges).Values) v[target.Target] = target.V;
            return v;
        }

        /// <summary>The edge label: <c>block &gt;thr</c> (with <c>×amount</c> when not 1) or <c>blend ×amount</c>.</summary>
        public static string Label(SuppressionEdge edge)
        {
            switch (edge.Type)
            {
                case "block": return "block >" + G(edge.Threshold) + (edge.Amount == 1d ? string.Empty : " ×" + G(edge.Amount));
                case "blend": return "blend ×" + G(edge.Amount);
                default: return edge.Type + " (custom, adds 0)";
            }
        }

        internal static string F2(double value) => value.ToString("0.00", CultureInfo.InvariantCulture);
        private static string G(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
