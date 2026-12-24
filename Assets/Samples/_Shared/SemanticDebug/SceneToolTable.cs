using System.Collections.Generic;
using KhrCharacterDebug;

namespace Samples.Shared.SemanticDebug
{
    /// <summary>
    /// Per hub scene: which tool is open when Debug mode is on (the card plus one primary tool) and
    /// which is one click away. A scene not in the catalogue (a test scene) offers every tool.
    /// </summary>
    public static class SceneToolTable
    {
        // D1..D7: L legend only, ● on by default, ○ one click away, — not offered.
        private static readonly Dictionary<string, string> Rows = new Dictionary<string, string>
        {
            { "SampleHub", "L——————" },
            { "CharacterShowcase", "●○○●○○○" },
            { "GlbViewer", "●○○○○○○" },
            { "Expressions", "●●○———○" },
            { "GazeAndCamera", "●○○○●—○" },
            { "RigAndPose", "●○——○●○" },
            { "RoundTrip", "●——○—○—" },
            { "Health", "●○———○○" },
            { "VisibilityHints", "●——○——○" },
            { "HumanoidAnimation", "●————●○" },
            { "AnimationRigging", "●———○●○" },
            { "AnimationSandbox", "●————○○" },
        };

        private const string DefaultRow = "●○○○○○○";

        private static readonly Dictionary<(string, DebugTool), string> Notes = new Dictionary<(string, DebugTool), string>
        {
            { ("GlbViewer", DebugTool.ExpressionTable), "file-only" },
            { ("GlbViewer", DebugTool.Gaze), "marker" },
            { ("GazeAndCamera", DebugTool.ExpressionTable), "look rows" },
            { ("RigAndPose", DebugTool.ExpressionTable), "file-only" },
            { ("RigAndPose", DebugTool.Gaze), "marker" },
            { ("Health", DebugTool.Provenance), "expanded" },
            { ("Health", DebugTool.ExpressionTable), "file-only" },
            { ("Health", DebugTool.SkeletonRoles), "missing roles" },
            { ("VisibilityHints", DebugTool.Provenance), "no KHR_character needed" },
        };

        private static readonly Dictionary<string, string> NoSubjectHints = new Dictionary<string, string>
        {
            { "AnimationSandbox", "click Load character" },
        };

        /// <summary>What the Debug panel tells the user to do while the scene has no character, or null.</summary>
        public static string NoSubjectHint(string scene) =>
            scene != null && NoSubjectHints.TryGetValue(scene, out var hint) ? hint : null;

        public static ToolAvailability Get(string scene, DebugTool tool)
        {
            string row = scene != null && Rows.TryGetValue(scene, out var r) ? r : DefaultRow;
            switch (row[(int)tool - 1])
            {
                case 'L': return ToolAvailability.LegendOnly;
                case '●': return ToolAvailability.OnByDefault;
                case '○': return ToolAvailability.Offered;
                default: return ToolAvailability.NotOffered;
            }
        }

        public static string Note(string scene, DebugTool tool) =>
            scene != null && Notes.TryGetValue((scene, tool), out var note) ? note : null;

        /// <summary>The scene's one primary tool besides the card (the card itself for Health), or null when its primary is a later tier.</summary>
        public static DebugTool? Primary(string scene)
        {
            for (var tool = DebugTool.ExpressionTable; tool <= DebugTool.Writers; tool++)
                if (Get(scene, tool) == ToolAvailability.OnByDefault) return tool;
            return scene == "Health" ? DebugTool.Provenance : (DebugTool?)null;
        }

        /// <summary>False for the hub, which only shows the switch and the legend.</summary>
        public static bool HasPanel(string scene) => Get(scene, DebugTool.Provenance) != ToolAvailability.LegendOnly;

        public static bool IsOffered(string scene, DebugTool tool)
        {
            var availability = Get(scene, tool);
            return availability == ToolAvailability.Offered || availability == ToolAvailability.OnByDefault;
        }
    }
}
