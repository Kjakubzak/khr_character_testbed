using System.Collections.Generic;
using System.Linq;

namespace KhrCharacterDebug
{
    public enum CardColumn { File, Unity, Policy }

    public sealed class CardRow
    {
        public CardColumn Column;
        public DebugClass Class;
        public string Text;

        public CardRow(CardColumn column, DebugClass cls, string text)
        {
            Column = column;
            Class = cls;
            Text = text;
        }
    }

    /// <summary>What UnityGLTF built for one subject, copied out of its components so the card logic needs no engine.</summary>
    public sealed class RuntimeFacts
    {
        public bool HasHub;
        public List<(string Capability, string Status)> Capabilities = new List<(string, string)>();
        public bool HasSkeletonMap;
        public int ResolvedBones;
        public bool MappingReportValid = true;
        public List<string> MappingWarnings = new List<string>();
        public List<string> MissingRequiredRoles = new List<string>();
        public string SelectedRig;
        public bool HasResponseSet;
        public bool HasExpressionController;
        public List<string> ValidationIncompleteReasons = new List<string>();
        public bool AvatarBuilt;
    }

    /// <summary>What the importing app chose for the subject, as it reports it; null fields were not reported.</summary>
    public sealed class PolicyFacts
    {
        public string HostPolicy;
        public string Rig;
        public bool? CreateExpressionController;
        public bool? SuppressAutoPlay;
        public bool FromBytes;
        public bool HasExpressionController;
    }

    /// <summary>One capability's status, the reasons for it and the file fact it comes from (expanded card).</summary>
    public sealed class WhyChain
    {
        public string Capability;
        public string Status;
        public List<CardRow> Steps = new List<CardRow>();
    }

    public sealed class ExpandedCard
    {
        public List<CardRow> Card;
        public List<WhyChain> Chains;
        public List<CardRow> MissingRoles;
    }

    public enum DegradedCause { MissingNode, NoBonesResolved, HumanoidRoleMissing, ResolutionInvalid }

    public sealed class DegradedExplanation
    {
        public DegradedCause Cause;
        public DebugClass Class;
        public string Text;
    }

    /// <summary>Names why a skeleton mapping reads "Degraded" (<c>KhrCharacter.SkeletonMappingDegraded</c>), by layer.</summary>
    public static class DegradedCauses
    {
        public static List<DegradedExplanation> Explain(FileFacts file, RuntimeFacts unity)
        {
            var result = new List<DegradedExplanation>();
            if (file != null)
                foreach (var set in file.SkeletonSets)
                    foreach (var role in set.Roles)
                    {
                        if (role.Node.HasValue && role.Node.Value >= 0 && role.Node.Value < file.NodeCount) continue;
                        string what = role.Node.HasValue ? $"names node {role.Node.Value}, which does not exist" : "has no node index";
                        result.Add(new DegradedExplanation
                        {
                            Cause = DegradedCause.MissingNode,
                            Class = DebugClass.Violation,
                            Text = $"role '{role.Role}' in '{set.Set}' {what}. node is a required index into nodes (SK:63). An invalid index is a core glTF error",
                        });
                    }
            if (unity == null || !unity.HasSkeletonMap) return result;
            bool missingNode = result.Count > 0;
            if (unity.ResolvedBones == 0)
                result.Add(new DegradedExplanation
                {
                    Cause = DegradedCause.NoBonesResolved,
                    Class = DebugClass.Warning,
                    Text = "UnityGLTF says no bones resolved from the skeleton mapping",
                });
            if (unity.MissingRequiredRoles.Count > 0)
                result.Add(new DegradedExplanation
                {
                    Cause = DegradedCause.HumanoidRoleMissing,
                    Class = DebugClass.Warning,
                    Text = $"Unity Humanoid adapter needs {string.Join(", ", unity.MissingRequiredRoles)}. The spec requires no role (SK:68)",
                });
            if (!unity.MappingReportValid && !missingNode)
                result.Add(new DegradedExplanation
                {
                    Cause = DegradedCause.ResolutionInvalid,
                    Class = DebugClass.Warning,
                    Text = "UnityGLTF says the association resolution is invalid" +
                           (unity.MappingWarnings.Count > 0 ? ": " + string.Join("; ", unity.MappingWarnings) : string.Empty),
                });
            return result;
        }
    }

    /// <summary>
    /// U-D1: three columns that never mix. FILE is the glTF JSON, UNITY is what UnityGLTF built, POLICY is what this
    /// sample chose. Red appears only for a spec MUST the file breaks, with its spec line.
    /// </summary>
    public static partial class ProvenanceCard
    {
        public const string WhatThisIs =
            "Shows the file data, what Unity made from it and what this app chose. It does not validate the file.";

        /// <param name="sourceError">Why a supplied source gave no facts; shown instead of "not supplied".</param>
        /// <param name="degradedCauses">False for the expanded card, whose why chains carry the causes.</param>
        public static List<CardRow> Build(FileFacts file, RuntimeFacts unity, PolicyFacts policy, string sourceError = null,
            bool degradedCauses = true)
        {
            var rows = new List<CardRow>();
            unity = unity ?? new RuntimeFacts();
            policy = policy ?? new PolicyFacts();

            if (file == null && !string.IsNullOrEmpty(sourceError))
            {
                rows.Add(new CardRow(CardColumn.File, DebugClass.Warning, "source JSON did not parse: " + sourceError));
            }
            else if (file == null)
            {
                rows.Add(new CardRow(CardColumn.File, DebugClass.Absent, "No source JSON supplied: the FILE layer needs the glTF JSON (KhrSourceJson on the imported root)"));
            }
            else
            {
                rows.Add(new CardRow(CardColumn.File, DebugClass.File,
                    "File: " + (file.FileName ?? "(imported from memory, no file name)")));
                if (file.Listed)
                    rows.Add(new CardRow(CardColumn.File, DebugClass.File,
                        "KHR_character in extensionsUsed: listing-only designation (CH:37)"));
                else if (!file.LegacyObject)
                    rows.Add(new CardRow(CardColumn.File, DebugClass.File,
                        "not designated a character: KHR_character is not in extensionsUsed (CH:37)"));
                if (file.LegacyObject)
                    rows.Add(new CardRow(CardColumn.File, DebugClass.Violation,
                        "KHR_CHARACTER_LEGACY_OBJECT (CH:39,62): a root KHR_character object" +
                        (file.Listed ? " beside the listing" : " without the extensionsUsed listing")));
                foreach (var (hint, specRef) in FileFacts.HintNotRequired)
                    if (file.ExtensionsRequired.Contains(hint))
                        rows.Add(new CardRow(CardColumn.File, DebugClass.Violation,
                            $"PROHIBITED_EXTENSION_REQUIRED: {hint} is in extensionsRequired ({specRef})"));
                foreach (var extension in file.ExtensionsUsed)
                {
                    if (extension == "KHR_character") continue;   // the designation row above states the listing
                    int n = file.ExtensionObjectCount(extension);
                    string required = file.ExtensionsRequired.Contains(extension) ? ", required" : string.Empty;
                    rows.Add(new CardRow(CardColumn.File, DebugClass.File,
                        $"{extension}: {n} object{(n == 1 ? "" : "s")}{required}"));
                }
                var a = file.Animations;
                rows.Add(new CardRow(CardColumn.File, DebugClass.File,
                    $"Animations: {a.Total} ({a.Expression.Count} expression, {a.ReferencePose.Count} reference pose, {a.Other.Count} other)"));
            }

            if (!unity.HasHub)
                rows.Add(new CardRow(CardColumn.Unity, DebugClass.Derived,
                    "No KhrCharacter hub. UnityGLTF adds a hub only for a designated file. Hint components work without it."));
            else if (file != null && file.LegacyObject && !file.Listed)
                rows.Add(new CardRow(CardColumn.Unity, DebugClass.Derived,
                    "UnityGLTF accepts a legacy root object as the designation (lenient, not spec)"));
            foreach (var (capability, status) in unity.Capabilities)
            {
                rows.Add(new CardRow(CardColumn.Unity, DebugClass.Derived, $"{capability}: {status}"));
                if (degradedCauses && capability == "SkeletonMapping" && status == "Degraded")
                    foreach (var cause in DegradedCauses.Explain(file, unity))
                        rows.Add(new CardRow(cause.Class == DebugClass.Violation ? CardColumn.File : CardColumn.Unity,
                            cause.Class, cause.Text));
            }
            if (!string.IsNullOrEmpty(unity.SelectedRig))
                rows.Add(new CardRow(CardColumn.Unity, DebugClass.Derived,
                    $"Humanoid adapter selected '{unity.SelectedRig}' (UnityGLTF choice)"));
            if (unity.ValidationIncompleteReasons.Count > 0)
                rows.Add(new CardRow(CardColumn.Unity, DebugClass.Absent,
                    "UnityGLTF could not fully validate: " + string.Join("; ", unity.ValidationIncompleteReasons)));
            else if (unity.HasResponseSet)
                rows.Add(new CardRow(CardColumn.Unity, DebugClass.Derived, "UnityGLTF validated the expression data completely"));

            rows.Add(new CardRow(CardColumn.Policy, DebugClass.Policy, "Host policy: " + DescribeHostPolicy(policy.HostPolicy)));
            if (policy.HostPolicy == null && policy.HasExpressionController)
                rows.Add(new CardRow(CardColumn.Policy, DebugClass.Policy,
                    "An ExpressionController is attached. It writes the expression results to the scene."));
            if (!string.IsNullOrEmpty(policy.Rig))
                rows.Add(new CardRow(CardColumn.Policy, DebugClass.Policy, "Rig import: " + policy.Rig));
            rows.Add(new CardRow(CardColumn.Policy, DebugClass.Policy,
                "Plugin: create ExpressionController: " + OnOff(policy.CreateExpressionController)));
            rows.Add(new CardRow(CardColumn.Policy, DebugClass.Policy,
                "Plugin: auto-play suppression: " + OnOff(policy.SuppressAutoPlay)));
            if (policy.FromBytes)
                rows.Add(new CardRow(CardColumn.Policy, DebugClass.Policy, "Imported from bytes in memory (no file on disk)"));
            rows.Add(new CardRow(CardColumn.Policy, DebugClass.Policy, "Avatar built: " + (unity.AvatarBuilt ? "yes" : "no")));
            return rows;
        }

        /// <summary>The expanded card: the card without its Degraded causes, the why chains, then the missing roles.</summary>
        public static ExpandedCard Expanded(FileFacts file, RuntimeFacts unity, PolicyFacts policy, string sourceError = null) =>
            new ExpandedCard
            {
                Card = Build(file, unity, policy, sourceError, degradedCauses: false),
                Chains = WhyChains(file, unity ?? new RuntimeFacts()),
                MissingRoles = MissingRoles(file, unity),
            };

        /// <summary>The skeleton chain's pointer to the Missing roles block, which lists the role causes once.</summary>
        public const string RoleGapsBelow = "role gaps: listed under Missing roles";

        /// <summary>
        /// The expanded card (Health): per capability, its status, the reason UnityGLTF gives it, and the file fact it
        /// rests on, in that order.
        /// </summary>
        public static List<WhyChain> WhyChains(FileFacts file, RuntimeFacts unity)
        {
            var chains = new List<WhyChain>();
            if (unity == null) return chains;
            foreach (var (capability, status) in unity.Capabilities)
            {
                var chain = new WhyChain { Capability = capability, Status = status };
                chain.Steps.Add(new CardRow(CardColumn.Unity, DebugClass.Derived, $"{capability}: {status}"));
                foreach (var cause in Causes(capability, status, file, unity)) chain.Steps.Add(cause);
                chain.Steps.Add(FileFact(capability, file));
                chains.Add(chain);
            }
            return chains;
        }

        /// <summary>Roles the Unity Humanoid adapter lacks and file roles whose node does not exist.</summary>
        public static List<CardRow> MissingRoles(FileFacts file, RuntimeFacts unity)
        {
            var rows = new List<CardRow>();
            if (unity != null)
                foreach (var role in unity.MissingRequiredRoles)
                    rows.Add(new CardRow(CardColumn.Unity, DebugClass.Warning, $"Unity Humanoid adapter needs {role}. The spec requires no role (SK:68)"));
            foreach (var cause in DegradedCauses.Explain(file, null))
                rows.Add(new CardRow(CardColumn.File, cause.Class, cause.Text));
            if (rows.Count == 0) rows.Add(new CardRow(CardColumn.Unity, DebugClass.Derived, "missing roles: none"));
            return rows;
        }

        private static IEnumerable<CardRow> Causes(string capability, string status, FileFacts file, RuntimeFacts unity)
        {
            if (status == "Degraded" && capability == "SkeletonMapping")
            {
                bool roleGaps = false;
                foreach (var cause in DegradedCauses.Explain(file, unity))
                {
                    if (cause.Cause == DegradedCause.MissingNode || cause.Cause == DegradedCause.HumanoidRoleMissing) roleGaps = true;
                    else yield return new CardRow(CardColumn.Unity, cause.Class, cause.Text);
                }
                if (roleGaps) yield return new CardRow(CardColumn.Unity, DebugClass.Derived, RoleGapsBelow);
                yield break;
            }
            string component = ComponentOf(capability);
            if (capability == "Character")
                yield return new CardRow(CardColumn.Unity, DebugClass.Derived, "UnityGLTF reports the KhrCharacter hub as always Active");
            else if (capability == "ReferencePose")
                yield return new CardRow(CardColumn.Unity, DebugClass.Derived, status == "Active"
                    ? "UnityGLTF found a usable reference pose in the SkeletonMap"
                    : "UnityGLTF found no usable reference pose" + (unity.HasSkeletonMap ? " in the SkeletonMap" : " (no SkeletonMap)"));
            else if (component == "ExpressionResponseSet")
                yield return new CardRow(CardColumn.Unity, DebugClass.Derived, ExpressionCause(status, unity));
            else if (status == "Active" && capability == "SkeletonMapping")
                yield return new CardRow(CardColumn.Unity, DebugClass.Derived, $"UnityGLTF built the SkeletonMap and resolved {unity.ResolvedBones} bone{(unity.ResolvedBones == 1 ? "" : "s")}");
            else
                yield return new CardRow(CardColumn.Unity, DebugClass.Derived, status == "Active"
                    ? $"UnityGLTF built the {component}" : $"UnityGLTF built no {component}");
        }

        // UnityGLTF reports every expression capability Active when either component exists.
        private static string ExpressionCause(string status, RuntimeFacts unity)
        {
            if (status != "Active") return "UnityGLTF built neither an ExpressionResponseSet nor an ExpressionController";
            if (unity.HasResponseSet && unity.HasExpressionController) return "UnityGLTF built the ExpressionResponseSet and an ExpressionController";
            if (unity.HasResponseSet) return "UnityGLTF built the ExpressionResponseSet";
            if (unity.HasExpressionController) return "UnityGLTF built no ExpressionResponseSet. The ExpressionController alone makes this Active";
            return "UnityGLTF reports Active without either component it builds for this";
        }

        private static string ComponentOf(string capability)
        {
            switch (capability)
            {
                case "CameraHint": return "CameraHintSet";
                case "LookAtTarget": return "LookAtTargetSet";
                case "SkeletonMapping": return "SkeletonMap";
                default: return "ExpressionResponseSet";
            }
        }

        private static string ExtensionOf(string capability)
        {
            switch (capability)
            {
                case "Character": return "KHR_character";
                case "Expression": return "KHR_character_expression";
                case "Morphtarget": return "KHR_character_expression_morphtarget";
                case "Joint": return "KHR_character_expression_joint";
                case "TextureTransform": return "KHR_character_expression_texture_transform";
                case "Suppression": return "KHR_character_expression_suppression";
                case "Mapping": return "KHR_character_expression_mapping";
                case "CameraHint": return "KHR_node_camera_hint";
                case "LookAtTarget": return "KHR_node_lookat_target";
                case "SkeletonMapping": return "KHR_character_skeleton_mapping";
                case "ReferencePose": return "KHR_character_reference_pose";
                default: return null;
            }
        }

        private static CardRow FileFact(string capability, FileFacts file)
        {
            string extension = ExtensionOf(capability);
            if (file == null)
                return new CardRow(CardColumn.File, DebugClass.Absent, "file fact unknown: no source JSON supplied");
            if (extension == null)
                return new CardRow(CardColumn.File, DebugClass.Absent, $"file fact unknown: no extension known for {capability}");
            if (!file.ExtensionsUsed.Contains(extension))
                return new CardRow(CardColumn.File, DebugClass.File,
                    capability == "Character" && file.LegacyObject
                        ? "from the file: KHR_character is not in extensionsUsed. A legacy root object is present (CH:39)"
                        : $"from the file: {extension} is not in extensionsUsed");
            return new CardRow(CardColumn.File, DebugClass.File, $"from the file: {extension} in extensionsUsed{Detail(capability, extension, file)}");
        }

        private static string Detail(string capability, string extension, FileFacts file)
        {
            string Count(int n, string noun) => $", {n} {noun}{(n == 1 ? "" : "s")}";
            switch (capability)
            {
                case "Character": return " (listing-only designation, CH:37)";
                case "Expression": return Count(file.Expressions.Count, "expression entry").Replace("entrys", "entries");
                case "Suppression": return Count(file.Expressions.Sum(e => e.Suppressions.Count), "suppression");
                case "Mapping": return Count(file.MappingSetCount, "mapping set");
                case "CameraHint": return Count(file.CameraHints.Count, "hint");
                case "LookAtTarget": return Count(file.LookAtMarkers.Count, "marker");
                case "SkeletonMapping": return Count(file.SkeletonSets.Count, "set") + Count(file.SkeletonSets.Sum(k => k.Roles.Count), "role");
                case "ReferencePose": return Count(file.Animations.ReferencePose.Count, "reference pose animation");
                default: return Count(file.ExtensionObjectCount(extension), "object");
            }
        }

        public static string DescribeHostPolicy(string policy)
        {
            switch (policy)
            {
                case "Passive": return "Passive: no expression writer installed (other writers: D7)";
                case "LegacyController": return "LegacyController: the Unity ExpressionController writes the scene";
                case "LegacyControllerWithAutoPlaySuppression":
                    return "LegacyControllerWithAutoPlaySuppression: the controller writes the scene. The importer stops the auto-play of expression and pose clips.";
                default: return "not reported by the importing app";
            }
        }

        private static string OnOff(bool? value) => value == null ? "not reported" : value.Value ? "on" : "off";
    }
}
