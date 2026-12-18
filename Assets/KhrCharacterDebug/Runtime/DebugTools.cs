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
}
