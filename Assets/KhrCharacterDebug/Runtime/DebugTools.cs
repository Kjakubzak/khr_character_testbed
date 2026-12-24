namespace KhrCharacterDebug
{
    /// <summary>The debug tools; the value is the number shown on their buttons (D1 to D7).</summary>
    public enum DebugTool
    {
        Provenance = 1,
        ExpressionTable = 2,
        SuppressionGraph = 3,
        CameraHints = 4,
        Gaze = 5,
        SkeletonRoles = 6,
        Writers = 7,
    }

    public enum ToolAvailability { NotOffered, Offered, OnByDefault, LegendOnly }

    public static class DebugText
    {
        /// <summary>The n/a line an open tool shows while the scene has no subject, with the host's hint if any.</summary>
        public static string NoSubject(string hint) =>
            string.IsNullOrEmpty(hint) ? "No subject loaded" : "No subject loaded — " + hint;
    }
}
