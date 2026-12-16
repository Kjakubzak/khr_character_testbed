using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Samples.Editor
{
    /// <summary>
    /// Once per editor session, sets every open Game view to Scale 1x with "Low Resolution Aspect Ratios" off. On a
    /// Retina display Unity otherwise opens the Game view at Scale 2x. Changes made afterwards in the Game view are kept
    /// until the editor restarts.
    /// </summary>
    [InitializeOnLoad]
    internal static class GameViewDefaults
    {
        private const string AppliedKey = "Samples.GameViewDefaults.Applied";
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static double _nextCheck;

        static GameViewDefaults()
        {
            if (Application.isBatchMode || SessionState.GetBool(AppliedKey, false)) return;
            EditorApplication.update += ApplyWhenGameViewExists;
        }

        private static void ApplyWhenGameViewExists()
        {
            // FindObjectsOfTypeAll scans every loaded object, so look for a Game view about once a second.
            if (EditorApplication.timeSinceStartup < _nextCheck) return;
            _nextCheck = EditorApplication.timeSinceStartup + 1.0;

            // GameView is internal, so this goes through reflection. If a Unity version renames these members, the
            // script does nothing rather than fail.
            var gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gameViewType == null)
            {
                Finish();
                return;
            }
            var views = Resources.FindObjectsOfTypeAll(gameViewType);
            if (views.Length == 0) return; // no Game view yet; try again next editor update

            var lowResolution = gameViewType.GetProperty("lowResolutionForAspectRatios", Members);
            var snapZoom = gameViewType.GetMethod("SnapZoom", Members, null, new[] { typeof(float) }, null);
            foreach (var view in views)
            {
                try
                {
                    if (lowResolution != null && lowResolution.CanWrite) lowResolution.SetValue(view, false);
                    snapZoom?.Invoke(view, new object[] { 1f });
                    (view as EditorWindow)?.Repaint();
                }
                catch (Exception)
                {
                    // Internal API mismatch: leave this view as Unity set it.
                }
            }
            Finish();
        }

        private static void Finish()
        {
            SessionState.SetBool(AppliedKey, true);
            EditorApplication.update -= ApplyWhenGameViewExists;
        }
    }
}
