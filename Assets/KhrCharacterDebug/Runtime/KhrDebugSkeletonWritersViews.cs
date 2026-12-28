using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityGLTF.KhrCharacter;

namespace KhrCharacterDebug
{
    /// <summary>
    /// UnityGLTF reports Humanoid build failures only to the console, prefixed <c>[KHR_character]</c>; this keeps the
    /// recent ones so the skeleton view can show them as tool warnings. The hook is installed on the first Show; a
    /// host that wants messages from imports before that calls <see cref="EnsureInstalled"/> earlier.
    /// </summary>
    public static class KhrDebugLog
    {
        private const int Capacity = 50;
        private const string Prefix = "[KHR_character]";
        private static readonly List<string> Messages = new List<string>();

        public static IReadOnlyList<string> Recent => Messages;
        public static bool Installed { get; private set; }

        public static void EnsureInstalled()
        {
            if (Installed) return;
            Application.logMessageReceived += OnLog;
            Installed = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Uninstall()
        {
            Application.logMessageReceived -= OnLog;
            Installed = false;
            Messages.Clear();
        }

        private static void OnLog(string message, string stackTrace, LogType type)
        {
            if (message == null || !message.StartsWith(Prefix, System.StringComparison.Ordinal)) return;
            if (Messages.Count == Capacity) Messages.RemoveAt(0);
            Messages.Add(message);
        }
    }

    /// <summary>U-D6: each file role and its node, beside what UnityGLTF's Humanoid adapter selected.</summary>
    public sealed class SkeletonRolesView : KhrDebugView
    {
        public override DebugTool Tool => DebugTool.SkeletonRoles;
        public override string Title => "Skeleton roles";
        public override string WhatThisIs =>
            "Which node the file gives each role, and which of them Unity's optional Humanoid adapter uses. The spec requires no role.";
        public override DebugClass[] Badges => new[] { DebugClass.File, DebugClass.Derived };

        private const float RoleColumnWidth = 200f;

        public override void Build(RectTransform body, GameObject subject, KhrCharacterSemanticDebug owner, string note)
        {
            var file = KhrSourceJson.FactsFor(subject);
            var skeleton = subject.GetComponentInChildren<SkeletonMap>(true);
            var result = skeleton != null ? skeleton.Result : null;
            var unity = RuntimeFactsReader.From(subject);
            if ((file == null || file.SkeletonSets.Count == 0) && result == null)
            {
                ClassRow(body, DebugClass.Absent, "No skeleton mapping in this subject");
                return;
            }
            ClassRow(body, DebugClass.Derived, SkeletonRoles.SelectionLine(result?.SelectedRig));
            ClassRow(body, DebugClass.Derived, unity.AvatarBuilt ? "Unity Humanoid Avatar: built" : "Unity Humanoid Avatar: not built");
            foreach (var role in unity.MissingRequiredRoles)
                ClassRow(body, DebugClass.Warning, $"Unity Humanoid adapter needs {role}; the spec requires no role (SK:68)");
            foreach (var message in KhrDebugLog.Recent.Where(m => m.Contains("Humanoid") && !m.Contains("adapter health")).Distinct().Take(3))
                ClassRow(body, DebugClass.Warning, "UnityGLTF says " + message.Substring("[KHR_character]".Length).Trim());
            if (file == null)
            {
                ClassRow(body, DebugClass.Absent, "No source JSON: the file's role list is not available");
                return;
            }
            bool missingOnly = note == "missing roles";
            foreach (var set in file.SkeletonSets)
            {
                ClassRow(body, DebugClass.File, $"set '{set.Set}': {set.Roles.Count} roles");
                ClassRow(body, DebugClass.Derived, SkeletonRoles.SetLine(set, result?.SelectedRig, unity.AvatarBuilt));
                var rows = SkeletonRoles.Rows(set, result?.SelectedRig, Resolved(result), unity.AvatarBuilt);
                if (missingOnly)
                {
                    rows = rows.Where(r => !r.Selected && !r.Excluded).ToList();
                    Note(body, $"missing roles only: {rows.Count} of {set.Roles.Count} roles are not used by the Humanoid adapter");
                }
                foreach (var row in rows)
                {
                    var line = KhrDebugPanel.Row(body, "Role", 8f);
                    var left = KhrDebugTheme.Label(line, row.FileText, SemanticDebugStyle.Panel.FontSizeSmall, SemanticDebugStyle.TextColor(DebugClass.File));
                    var leftLayout = left.gameObject.AddComponent<LayoutElement>();
                    leftLayout.minWidth = leftLayout.preferredWidth = RoleColumnWidth;
                    leftLayout.flexibleWidth = 0f;
                    left.text = LabelLayout.Ellipsize(row.FileText, RoleColumnWidth, t => { left.text = t; return left.preferredWidth; });
                    var cls = row.Selected || row.Excluded ? DebugClass.Derived : DebugClass.Absent;
                    var right = KhrDebugTheme.Label(line, row.UnityText, SemanticDebugStyle.Panel.FontSizeSmall, SemanticDebugStyle.TextColor(cls));
                    right.horizontalOverflow = HorizontalWrapMode.Wrap;
                    right.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                }
            }
        }

        private static HashSet<string> Resolved(SkeletonMappingResult result) =>
            result?.Bones != null ? new HashSet<string>(result.Bones.Keys) : new HashSet<string>();

        public override void DrawWorld(KhrDebugDraw draw, GameObject subject, KhrCharacterSemanticDebug owner)
        {
            if (owner == null || !owner.ShowRoles) return;
            var file = KhrSourceJson.FactsFor(subject);
            var skeleton = subject.GetComponentInChildren<SkeletonMap>(true);
            var result = skeleton != null ? skeleton.Result : null;
            if (result?.MappingSets == null) return;
            var setResult = result.MappingSets.FirstOrDefault(s => s != null && s.Identifier == result.SelectedRig) ?? result.MappingSets.FirstOrDefault();
            if (setResult?.Associations == null) return;
            var setFact = file?.SkeletonSets.FirstOrDefault(s => s.Set == setResult.Identifier);
            var resolved = Resolved(result);
            foreach (var pair in setResult.Associations)
            {
                if (pair.Value == null) continue;
                var position = pair.Value.position;
                var roleFact = setFact?.Roles.FirstOrDefault(r => r.Role == pair.Key);
                string label = roleFact != null ? SkeletonRoles.FileText(roleFact) : pair.Key;
                draw.Circle(position, 0.02f, DebugColors.File, 0.003f);
                if (SkeletonRoles.ExcludedFromHumanoid(pair.Key))
                    label += SemanticDebugStyle.UseUnicodeGlyphs ? "  ⊘" : "  [-]";
                else if (setResult.Identifier == result.SelectedRig && resolved.Contains(pair.Key))
                    draw.Square(position, 0.011f, DebugColors.Unity, 0.003f);
                draw.Label(position, label, DebugColors.File);
            }
        }
    }

    /// <summary>U-D7: everything that writes the subject, and who chose it.</summary>
    public sealed class WritersView : KhrDebugView
    {
        public override DebugTool Tool => DebugTool.Writers;
        public override string Title => "Writers and auto-play";
        public override string WhatThisIs =>
            "What moves this subject each frame and who decided it. Playback is the app's business, not the extension's.";
        public override DebugClass[] Badges => new[] { DebugClass.Derived, DebugClass.Policy };

        private GameObject _subject;
        private RectTransform _rows;
        private GameObject _stop;
        private string _key;

        public override void Build(RectTransform body, GameObject subject, KhrCharacterSemanticDebug owner, string note)
        {
            _subject = subject;
            var banner = KhrDebugPanel.Row(body, "Banner", 4f);
            KhrDebugTheme.Chip(banner, DebugClass.Derived);
            KhrDebugTheme.Chip(banner, DebugClass.Policy);
            KhrDebugTheme.WrappingLabel(banner, WritersStrip.Banner, SemanticDebugStyle.Panel.FontSizeSmall, KhrDebugTheme.TextSecondary);
            _rows = KhrDebugPanel.Column(body, "Writers", 2f);
            if (subject.GetComponentInChildren<Animation>(true) != null)
                _stop = CameraHintsView.ActionButton(body, "Stop auto-play (app action): Animation.Stop()", () =>
                {
                    var animation = _subject != null ? _subject.GetComponentInChildren<Animation>(true) : null;
                    if (animation != null) animation.Stop();
                    SlowRefresh();
                });
            SlowRefresh();
        }

        public override void SlowRefresh()
        {
            if (_rows == null) return;
            var facts = Read(_subject);
            bool offerStop = WritersStrip.OffersStop(facts);
            if (_stop != null && _stop.activeSelf != offerStop) _stop.SetActive(offerStop);
            var rows = WritersStrip.Rows(facts);
            string key = string.Join("\n", rows.Select(r => (int)r.Class + r.Text));
            if (key == _key) return;
            _key = key;
            Clear(_rows);
            foreach (var row in rows) ClassRow(_rows, row.Class, row.Text);
        }

        public static WriterFacts Read(GameObject subject)
        {
            var f = new WriterFacts();
            if (subject == null) return f;
            var animation = subject.GetComponentInChildren<Animation>(true);
            if (animation != null)
            {
                f.HasAnimation = true;
                f.DefaultClip = animation.clip != null ? animation.clip.name : null;
                if (animation.isActiveAndEnabled)
                    foreach (AnimationState state in animation)
                        if (state != null && state.clip != null && animation.IsPlaying(state.name)) f.PlayingClips.Add(state.clip.name);
            }
            var source = subject.GetComponent<KhrSourceJson>();
            var file = source != null ? source.Facts : null;
            if (file != null)
                foreach (int index in file.Animations.Expression.Concat(file.Animations.ReferencePose))
                    f.NonPlaybackClips.Add(file.AnimationName(index) ?? "animation:" + index);
            f.SuppressAutoPlay = source?.Policy?.SuppressAutoPlay;
            var controller = subject.GetComponentInChildren<ExpressionController>(true);
            if (controller != null)
            {
                f.HasController = true;
                f.OwnershipMode = controller.OwnershipMode.ToString();
                f.InputMode = string.IsNullOrEmpty(controller.SelectedInputMappingSet) ? "direct" : "mapped set " + controller.SelectedInputMappingSet;
                f.ComposedProperties = controller.Bindings?.Count ?? 0;
            }
            var gaze = subject.GetComponentInChildren<GazeSolver>(true);
            if (gaze != null)
            {
                f.HasGaze = true;
                f.GazeMode = gaze.Mode.ToString();
            }
            var animator = subject.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                f.HasAnimator = true;
                f.AnimatorHasController = animator.runtimeAnimatorController != null;
                f.AnimatorHuman = animator.avatar != null && animator.avatar.isHuman;
            }
            var skeleton = subject.GetComponent<SkeletonMap>();
            f.HasReferencePose = skeleton != null && skeleton.ReferencePoses.Count > 0;
            ReadRigConstraints(subject, f.RigConstraints);
            return f;
        }

        // Optional package: the asmdef defines KHR_DEBUG_ANIMATION_RIGGING only when com.unity.animation.rigging is installed.
        /// <summary>One row per Animation Rigging constraint under the subject's RigBuilders; none without the package.</summary>
        public static void ReadRigConstraints(GameObject subject, List<string> rows)
        {
#if KHR_DEBUG_ANIMATION_RIGGING
            foreach (var builder in subject.GetComponentsInChildren<UnityEngine.Animations.Rigging.RigBuilder>(true))
                foreach (var layer in builder.layers)
                {
                    if (layer?.rig == null) continue;
                    bool live = builder.isActiveAndEnabled && layer.active;
                    foreach (var constraint in layer.rig.GetComponentsInChildren<UnityEngine.Animations.Rigging.IRigConstraint>(true))
                    {
                        var bone = ConstrainedBone(constraint.data);
                        rows.Add($"Animation Rigging: {constraint.GetType().Name} writes \"{(bone != null ? bone.name : "?")}\" " +
                                 $"(weight {SuppressionMath.F2(constraint.weight * layer.rig.weight)}{(live ? string.Empty : ", layer off")}), added by this app");
                    }
                }
#endif
        }

        // Each constraint's data names its driven transform; most call it constrainedObject, the IK ones tip.
        private static Transform ConstrainedBone(object data)
        {
            if (data == null) return null;
            foreach (var name in new[] { "constrainedObject", "tip" })
                if (data.GetType().GetProperty(name)?.GetValue(data) is Transform t) return t;
            return null;
        }
    }
}
