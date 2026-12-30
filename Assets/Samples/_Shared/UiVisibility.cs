using System;
using System.Collections.Generic;
using UnityEngine;

namespace Samples.Shared
{
    /// <summary>
    /// Which sample panels show. Two inputs, kept apart: <see cref="AllHidden"/> (H) and the panels the user hid one by
    /// one. A panel shows only while neither hides it, so H, H gives back exactly what showed before. Every sample
    /// panel reads this through its <see cref="CanvasGroup"/>; the Semantic debug panel reads it through
    /// <c>HiddenByHost</c>. Panels are named by id, so the model holds no scene object.
    /// </summary>
    public static class UiVisibility
    {
        public const string ScenePanel = "Scene";
        public const string CameraPanel = "Camera";
        public const string InspectPanel = "Inspect";
        public const string DebugPanel = "Debug";

        private static readonly string[] Known = { ScenePanel, CameraPanel, InspectPanel, DebugPanel };
        private static readonly HashSet<string> UserHidden = new HashSet<string>();

        /// <summary>True while H hides every panel.</summary>
        public static bool AllHidden { get; private set; }

        /// <summary>Raised after any change.</summary>
        public static event Action Changed;

        public static bool IsUserHidden(string panel) => !string.IsNullOrEmpty(panel) && UserHidden.Contains(panel);

        /// <summary>The panel is hidden: by H, or because the user hid it.</summary>
        public static bool IsHidden(string panel) => AllHidden || IsUserHidden(panel);

        public static void ToggleAllHidden() => SetAllHidden(!AllHidden);

        public static void SetAllHidden(bool hidden)
        {
            if (AllHidden == hidden) return;
            AllHidden = hidden;
            Changed?.Invoke();
        }

        public static void ToggleUserHidden(string panel) => SetUserHidden(panel, !IsUserHidden(panel));

        public static void SetUserHidden(string panel, bool hidden)
        {
            if (string.IsNullOrEmpty(panel)) return;
            bool changed = hidden ? UserHidden.Add(panel) : UserHidden.Remove(panel);
            if (changed) Changed?.Invoke();
        }

        /// <summary>Hides or shows every known panel except <paramref name="keep"/>, as one change.</summary>
        public static void SetOthersHidden(string keep, bool hidden)
        {
            bool changed = false;
            foreach (var panel in Known)
                if (panel != keep) changed |= hidden ? UserHidden.Add(panel) : UserHidden.Remove(panel);
            if (changed) Changed?.Invoke();
        }

        /// <summary>Every known panel except <paramref name="keep"/> is user-hidden.</summary>
        public static bool OthersHidden(string keep)
        {
            foreach (var panel in Known)
                if (panel != keep && !UserHidden.Contains(panel)) return false;
            return true;
        }

        /// <summary>Every panel visible. Each scene starts this way, and so does every Play session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            bool changed = AllHidden || UserHidden.Count > 0;
            AllHidden = false;
            UserHidden.Clear();
            if (changed) Changed?.Invoke();
        }

        /// <summary>Shows or hides <paramref name="group"/>'s panel as the model says, writing only what changes.</summary>
        public static void Apply(CanvasGroup group, string panel)
        {
            if (group == null) return;
            bool shown = !IsHidden(panel);
            float alpha = shown ? 1f : 0f;
            if (group.alpha != alpha) group.alpha = alpha;
            if (group.blocksRaycasts != shown) group.blocksRaycasts = shown;
            if (group.interactable != shown) group.interactable = shown;
        }
    }
}
