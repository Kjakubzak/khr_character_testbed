using System.Collections.Generic;
using UnityEngine;
using UnityGLTF.KhrCharacter;
using UnityGLTF.VisibilityHints;

namespace KhrCharacterDebug
{
    /// <summary>
    /// Finds debug subjects by component: every object carrying a UnityGLTF <see cref="KhrCharacter"/> hub or one of the
    /// hint sets an importer adds without a character (camera hints, look-at markers, visibility hints).
    /// </summary>
    public static class KhrDebugSubjects
    {
        public static List<GameObject> Find()
        {
            var subjects = new List<GameObject>();
            Add<KhrCharacter>(subjects);
            Add<CameraHintSet>(subjects);
            Add<LookAtTargetSet>(subjects);
            Add<NodeVisibilityHintSet>(subjects);
            Add<PrimitiveVisibilityHintSet>(subjects);
            subjects.Sort((a, b) => string.CompareOrdinal(Label(a), Label(b)));
            return subjects;
        }

        /// <summary>The subject's source file name when known, else its object name.</summary>
        public static string Label(GameObject subject)
        {
            if (subject == null) return "(none)";
            var source = subject.GetComponent<KhrSourceJson>();
            if (source != null && source.FileName != null) return source.FileName;
            if (source != null && source.FromMemory) return subject.name + " (from memory)";
            return subject.name;
        }

        private static void Add<T>(List<GameObject> subjects) where T : Component
        {
            foreach (var component in KhrFind.All<T>())
                if (component != null && component.gameObject.activeInHierarchy && !subjects.Contains(component.gameObject))
                    subjects.Add(component.gameObject);
        }
    }

    public static partial class ProvenanceCard
    {
        /// <summary>The card for a live subject: its <see cref="KhrSourceJson"/>, its UnityGLTF components and the host's report.</summary>
        public static List<CardRow> Build(GameObject subject)
        {
            var source = subject != null ? subject.GetComponent<KhrSourceJson>() : null;
            var policy = source != null && source.Policy != null ? source.Policy : new PolicyFacts();
            policy.HasExpressionController = subject != null && subject.GetComponentInChildren<ExpressionController>(true) != null;
            var facts = source != null ? source.Facts : null;
            return Build(facts, RuntimeFactsReader.From(subject), policy, source != null ? source.ParseError : null);
        }

        /// <summary>The expanded card for a live subject.</summary>
        public static ExpandedCard Expanded(GameObject subject)
        {
            var source = subject != null ? subject.GetComponent<KhrSourceJson>() : null;
            var policy = source != null && source.Policy != null ? source.Policy : new PolicyFacts();
            policy.HasExpressionController = subject != null && subject.GetComponentInChildren<ExpressionController>(true) != null;
            var facts = source != null ? source.Facts : null;
            return Expanded(facts, RuntimeFactsReader.From(subject), policy, source != null ? source.ParseError : null);
        }
    }

    /// <summary>Copies what UnityGLTF built for a subject into <see cref="RuntimeFacts"/>.</summary>
    public static class RuntimeFactsReader
    {
        public static RuntimeFacts From(GameObject subject)
        {
            var facts = new RuntimeFacts();
            if (subject == null) return facts;
            var hub = subject.GetComponent<KhrCharacter>();
            facts.HasHub = hub != null;
            if (hub != null)
                foreach (var capability in hub.GetHealth().Capabilities)
                    facts.Capabilities.Add((capability.Capability.ToString(), capability.Status.ToString()));

            var skeleton = hub != null && hub.Skeleton != null ? hub.Skeleton : subject.GetComponent<SkeletonMap>();
            if (skeleton != null)
            {
                facts.HasSkeletonMap = true;
                var result = skeleton.Result;
                facts.ResolvedBones = result?.Bones?.Count ?? 0;
                facts.SelectedRig = result?.SelectedRig;
                var report = result?.Report;
                if (report != null)
                {
                    facts.MappingReportValid = report.IsValid;
                    facts.MissingRequiredRoles.AddRange(report.MissingRequiredBones);
                    foreach (var warning in report.Warnings)
                        if (!warning.Contains("adapter health")) facts.MappingWarnings.Add(warning);
                }
            }

            facts.HasExpressionController = hub != null && hub.Expressions != null;
            var responses = hub != null && hub.ExpressionResponses != null ? hub.ExpressionResponses : subject.GetComponent<ExpressionResponseSet>();
            if (responses != null)
            {
                facts.HasResponseSet = true;
                facts.ValidationIncompleteReasons.AddRange(responses.Validation.IncompleteReasons);
            }

            var animator = subject.GetComponentInChildren<Animator>(true);
            facts.AvatarBuilt = animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman;
            return facts;
        }
    }
}
