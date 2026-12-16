using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace KhrCharacterDebug
{
    /// <summary>Helpers for the U-D2 expression table.</summary>
    public static class ExpressionTable
    {
        public const int PageSize = 40;

        /// <summary>Indices matching <paramref name="query"/>: an exact index (<c>70</c> or <c>[70]</c>) first, then names containing it.</summary>
        public static List<int> Filter(IReadOnlyList<ExpressionFact> expressions, string query)
        {
            var result = new List<int>();
            if (expressions == null) return result;
            query = query?.Trim();
            if (string.IsNullOrEmpty(query))
            {
                for (int i = 0; i < expressions.Count; i++) result.Add(i);
                return result;
            }
            bool bracketed = query.StartsWith("[") && query.EndsWith("]");
            string number = bracketed ? query.Substring(1, query.Length - 2) : query;
            if (int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int index) && index < expressions.Count)
                result.Add(index);
            if (bracketed) return result;
            for (int i = 0; i < expressions.Count; i++)
                if (!result.Contains(i) && expressions[i].Name != null &&
                    expressions[i].Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    result.Add(i);
            return result;
        }

        public static (int Start, int End) Page(int count, int page)
        {
            if (count <= 0) return (0, 0);
            int last = (count - 1) / PageSize;
            page = Math.Max(0, Math.Min(page, last));
            return (page * PageSize, Math.Min(count, (page + 1) * PageSize));
        }

        /// <summary>SPEC-CALC sample time <c>t = v·T</c>.</summary>
        public static double? SampleTime(double v, double? duration) => duration.HasValue ? v * duration.Value : (double?)null;

        public static bool TryParseNodeProperty(string property, out int node, out string path)
        {
            node = -1;
            path = null;
            const string prefix = "/nodes/";
            if (property == null || !property.StartsWith(prefix, StringComparison.Ordinal)) return false;
            int slash = property.IndexOf('/', prefix.Length);
            if (slash < 0 || !int.TryParse(property.Substring(prefix.Length, slash - prefix.Length), NumberStyles.None,
                    CultureInfo.InvariantCulture, out node)) return false;
            path = property.Substring(slash + 1);
            return true;
        }

        public static string KindLetters(IReadOnlyList<string> kinds)
        {
            var letters = new List<string>();
            if (kinds != null)
            {
                if (kinds.Contains("morphtarget")) letters.Add("M");
                if (kinds.Contains("joint")) letters.Add("J");
                if (kinds.Contains("texture_transform")) letters.Add("T");
            }
            return letters.Count == 0 ? "-" : string.Join(" ", letters);
        }

        /// <summary>Who supplies the row's <c>u</c> (POLICY).</summary>
        public static string DriverSource(string expressionName, string mappedSet, ICollection<string> gazeOutputs)
        {
            if (expressionName != null && gazeOutputs != null && gazeOutputs.Contains(expressionName)) return "GazeSolver";
            return string.IsNullOrEmpty(mappedSet) ? "direct" : "mapped set " + mappedSet;
        }

        public static string ChannelSummary(int listed, int unlisted) =>
            unlisted > 0 ? $"{listed} listed · {unlisted} unlisted" : $"{listed} listed";
    }
}
