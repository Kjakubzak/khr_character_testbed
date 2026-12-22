using System;
using System.Collections.Generic;
using System.Linq;

namespace KhrCharacterDebug
{
    public sealed class RoleRow
    {
        public string Role;
        public int? Node;
        public string NodeName;
        public bool Selected;
        public bool Excluded;
        public string HumanoidBone;
        public string FileText;
        public string UnityText;
    }

    /// <summary>
    /// U-D6: file role → node, beside what UnityGLTF's optional Humanoid adapter did with it. The spec requires no role;
    /// the 25-role Humanoid table and the eye/jaw exclusion are UnityGLTF choices.
    /// </summary>
    public static class SkeletonRoles
    {
        private static readonly string[] HumanoidRoles =
        {
            "hips", "spine", "chest", "upperChest", "neck", "head", "jaw", "leftEye", "rightEye",
            "leftShoulder", "rightShoulder", "leftUpperArm", "leftLowerArm", "leftHand", "rightUpperArm", "rightLowerArm",
            "rightHand", "leftUpperLeg", "leftLowerLeg", "leftFoot", "leftToes", "rightUpperLeg", "rightLowerLeg", "rightFoot",
            "rightToes",
        };

        private static readonly HashSet<string> Excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "leftEye", "rightEye", "jaw" };

        /// <summary>The <c>HumanBodyBones</c> name UnityGLTF maps a role to, or null for a role it does not map.</summary>
        public static string HumanoidBone(string role)
        {
            var match = HumanoidRoles.FirstOrDefault(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase));
            return match == null ? null : char.ToUpperInvariant(match[0]) + match.Substring(1);
        }

        public static bool ExcludedFromHumanoid(string role) => role != null && Excluded.Contains(role);

        public static string SelectionLine(string selectedSet) =>
            string.IsNullOrEmpty(selectedSet) ? "no mapping set selected" : $"adapter selected '{selectedSet}' (most associations): UnityGLTF choice";

        /// <summary>What the adapter did with a whole set, stated once above its rows.</summary>
        public static string SetLine(SkeletonSetFact set, string selectedSet, bool avatarBuilt) =>
            set == null || set.Set != selectedSet ? "Humanoid adapter: set not selected"
            : avatarBuilt ? "Humanoid adapter: selected this set (Avatar built)"
            : "Humanoid adapter: selected this set (no Avatar built)";

        public static string FileText(RoleFact role) =>
            $"{role.Role} · n{(role.Node.HasValue ? role.Node.Value.ToString() : "?")} · " +
            (role.NodeName != null ? $"\"{role.NodeName}\"" : "(unnamed)");

        public static List<RoleRow> Rows(SkeletonSetFact set, string selectedSet, ICollection<string> resolvedRoles, bool avatarBuilt)
        {
            var rows = new List<RoleRow>();
            bool isSelected = set != null && set.Set == selectedSet;
            if (set == null) return rows;
            foreach (var role in set.Roles)
            {
                var row = new RoleRow
                {
                    Role = role.Role,
                    Node = role.Node,
                    NodeName = role.NodeName,
                    Selected = isSelected && resolvedRoles != null && resolvedRoles.Contains(role.Role),
                    Excluded = ExcludedFromHumanoid(role.Role),
                    HumanoidBone = HumanoidBone(role.Role),
                    FileText = FileText(role),
                };
                if (!isSelected) row.UnityText = "set not selected";
                else if (row.Excluded) row.UnityText = (SemanticDebugStyle.UseUnicodeGlyphs ? "⊘ " : "[-] ") + "excluded from Unity Humanoid (UNITY choice)";
                else if (!row.Selected) row.UnityText = "not resolved by UnityGLTF";
                else if (row.HumanoidBone == null) row.UnityText = "resolved by UnityGLTF (no Humanoid bone)";
                else if (!avatarBuilt) row.UnityText = "selected";
                else row.UnityText = "selected · HumanBodyBones." + row.HumanoidBone;
                rows.Add(row);
            }
            return rows;
        }
    }

    /// <summary>Everything that writes the subject's transforms or weights, copied out of its components.</summary>
    public sealed class WriterFacts
    {
        public bool HasAnimation;
        public string DefaultClip;
        public List<string> PlayingClips = new List<string>();
        public List<string> NonPlaybackClips = new List<string>();
        public bool? SuppressAutoPlay;
        public bool HasController;
        public string OwnershipMode;
        public string InputMode;
        public int ComposedProperties;
        public bool HasGaze;
        public string GazeMode;
        public bool HasAnimator;
        public bool AnimatorHasController;
        public bool AnimatorHuman;
        public bool HasReferencePose;
        /// <summary>One line per Unity Animation Rigging constraint the app added, naming the bone it writes.</summary>
        public List<string> RigConstraints = new List<string>();
    }

    /// <summary>U-D7: one row per writer, each saying who chose it.</summary>
    public static class WritersStrip
    {
        public const string Banner =
            "UnityGLTF plays clip 0 by default (UNITY); whether it plays is this scene's choice (POLICY). Ordinary playback is outside KHR_character. " +
            "Referencing an animation neither changes nor prevents its playback (EX:121); tagging a pose changes no playback (RP:115).";

        public const string NotPlaying = "not playing: no clip is playing now";

        /// <summary>The Stop action only makes sense while a clip plays.</summary>
        public static bool OffersStop(WriterFacts f) => f.HasAnimation && f.PlayingClips.Count > 0;

        public static List<CardRow> Rows(WriterFacts f)
        {
            var rows = new List<CardRow>();
            if (f.HasAnimation)
            {
                rows.Add(new CardRow(CardColumn.Unity, DebugClass.Derived, f.DefaultClip != null
                    ? $"Animation: default clip 0 '{f.DefaultClip}' set by UnityGLTF"
                    : "Animation component without a default clip"));
                rows.Add(new CardRow(CardColumn.Policy, DebugClass.Policy, f.PlayingClips.Count > 0
                    ? $"playing: {string.Join(", ", f.PlayingClips)} (this scene keeps it)"
                    : NotPlaying));
                // The importer's suppression only touches clips that expressions or reference poses use.
                if (f.SuppressAutoPlay == true && f.DefaultClip != null)
                    rows.Add(new CardRow(CardColumn.Policy, DebugClass.Policy, "auto-play suppression: on; " +
                        (f.NonPlaybackClips.Contains(f.DefaultClip)
                            ? $"clip 0 '{f.DefaultClip}' is an expression or pose clip, so it does not auto-play"
                            : f.PlayingClips.Contains(f.DefaultClip)
                                ? $"clip 0 '{f.DefaultClip}' is an ordinary animation, so it still plays"
                                : $"clip 0 '{f.DefaultClip}' is an ordinary animation, which suppression leaves alone; it is not playing now")));
                else if (f.SuppressAutoPlay == false)
                    rows.Add(new CardRow(CardColumn.Policy, DebugClass.Policy, "auto-play suppression: off"));
                foreach (var credit in f.PlayingClips.Select(DebugCredits.MotionCreditFor).Where(c => c != null).Distinct())
                    rows.Add(new CardRow(CardColumn.Policy, DebugClass.Credit, credit));
            }
            if (f.HasController)
            {
                rows.Add(new CardRow(CardColumn.Policy, DebugClass.Policy, $"ExpressionController: OwnershipMode {f.OwnershipMode}, input {f.InputMode}"));
                rows.Add(new CardRow(CardColumn.Unity, DebugClass.Derived, $"applicator writes {f.ComposedProperties} composed properties"));
            }
            if (f.HasGaze) rows.Add(new CardRow(CardColumn.Policy, DebugClass.Policy, $"GazeSolver: mode {f.GazeMode}"));
            if (f.HasAnimator)
                rows.Add(new CardRow(CardColumn.Unity, DebugClass.Derived,
                    $"Animator: {(f.AnimatorHasController ? "controller" : "no controller")}, {(f.AnimatorHuman ? "humanoid Avatar" : "no humanoid Avatar")}"));
            foreach (var constraint in f.RigConstraints)
                rows.Add(new CardRow(CardColumn.Policy, DebugClass.Policy, constraint));
            if (f.HasReferencePose)
                rows.Add(new CardRow(CardColumn.Policy, DebugClass.Policy, "Reference pose: written only when this app applies it"));
            if (rows.Count == 0) rows.Add(new CardRow(CardColumn.Unity, DebugClass.Absent, "No writer: nothing animates this subject"));
            return rows;
        }
    }
}
