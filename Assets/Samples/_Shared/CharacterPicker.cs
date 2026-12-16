using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Samples.Shared
{
    /// <summary>
    /// The character choice the sample hub and the demo scenes share for the session. <see cref="Selected"/> is an
    /// absolute path from <see cref="Entries"/> (the hero family plus every
    /// <see cref="CharacterLoader.AssetSourceCatalog"/> source), or null for each demo's own default character.
    /// A demo that loads its character once in <c>Start</c> reads the choice through <see cref="ResolvePath"/> and
    /// offers <see cref="AddReloadingPicker"/>, which records the new choice and reloads the scene.
    /// </summary>
    public static class CharacterPicker
    {
        /// <summary>The first picker entry: the demo's own default character.</summary>
        public const string DefaultLabel = "Demo default";

        /// <summary>The picked character's absolute path, or null for each demo's default.</summary>
        public static string Selected { get; set; }

        // Without a domain reload (Enter Play Mode Options) the static would carry a pick into the next play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => Selected = null;

        /// <summary><c>(label, absolutePath)</c> for the pinned characters (pubchar, then pubchar_arkit) when listed, then
        /// the hero family, then every other catalog source's files, labelled <c>"&lt;source&gt;: &lt;file name&gt;"</c>.</summary>
        public static List<(string Label, string Path)> Entries()
        {
            var entries = new List<(string Label, string Path)>();
            foreach (var hero in CharacterLoader.EnumerateHeroFiles())
                entries.Add(hero);
            foreach (var (source, path) in CharacterLoader.AssetSourceCatalog.EnumerateAll())
                entries.Add(($"{source.Label}: {Path.GetFileNameWithoutExtension(path)}", path));
            // The pinned characters go first, in order, so they are one pick away in every demo.
            int next = 0;
            foreach (var relative in CharacterLoader.PinnedCharacterRelativePaths)
            {
                string pinned = Path.GetFullPath(CharacterLoader.CharacterAbsolutePath(relative));
                int at = entries.FindIndex(e => string.Equals(Path.GetFullPath(e.Path), pinned, System.StringComparison.Ordinal));
                if (at < next) continue; // absent, or already placed
                var entry = entries[at];
                entries.RemoveAt(at);
                entries.Insert(next++, entry);
            }
            return entries;
        }

        /// <summary>True when <paramref name="path"/> is one of <see cref="CharacterLoader.PinnedCharacterRelativePaths"/>.</summary>
        public static bool IsPinned(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string full = Path.GetFullPath(path);
            foreach (var relative in CharacterLoader.PinnedCharacterRelativePaths)
                if (string.Equals(full, Path.GetFullPath(CharacterLoader.CharacterAbsolutePath(relative)), System.StringComparison.Ordinal))
                    return true;
            return false;
        }

        /// <summary>
        /// The path a demo should load: <see cref="Selected"/> when it is loadable, else <paramref name="explicitPath"/>
        /// (null or empty means the demo's default). <paramref name="notice"/> explains a selection that could not be
        /// used (missing, or an un-smudged Git-LFS pointer), so the demo can show it instead of failing.
        /// </summary>
        public static string ResolvePath(string explicitPath, out string notice)
        {
            notice = null;
            if (string.IsNullOrEmpty(Selected)) return explicitPath;
            string problem = CharacterLoader.DescribeUnloadable(Selected);
            if (problem == null) return Selected;
            notice = problem + " Showing the demo default instead.";
            return explicitPath;
        }

        /// <summary><see cref="CharacterLoader.DemoCharacterBlurb"/> for a default load, else the picked file's name.
        /// Pass <paramref name="sharedDefault"/> false when the demo's default load bypasses
        /// <see cref="CharacterLoader.LoadDemoCharacterAsync"/>.</summary>
        public static string Blurb(string path, bool usingHero, string fallbackDisplay, bool sharedDefault = true)
            => string.IsNullOrEmpty(path)
                ? CharacterLoader.DemoCharacterBlurb(usingHero, fallbackDisplay, sharedDefault)
                : $"Character: {Path.GetFileNameWithoutExtension(path)}.";

        /// <summary>
        /// Append a "Character" dropdown: <see cref="DefaultLabel"/> followed by <see cref="Entries"/>, showing
        /// <see cref="Selected"/> when set (even if it could not load, so that picking <see cref="DefaultLabel"/> clears
        /// it), else <paramref name="currentPath"/>. A selection missing from the list gets an extra "(unavailable)"
        /// entry. Picking an entry sets <see cref="Selected"/> (null for the default) and then calls
        /// <paramref name="onPicked"/> with it.
        /// </summary>
        public static Dropdown AddPicker(DemoUiBuilder ui, string currentPath, System.Action<string> onPicked)
        {
            string shown = Selected ?? currentPath;
            var options = new List<string> { DefaultLabel };
            var paths = new List<string> { null };
            int value = 0;
            foreach (var (label, path) in Entries())
            {
                if (string.Equals(path, shown, System.StringComparison.Ordinal)) value = options.Count;
                options.Add(label);
                paths.Add(path);
            }
            if (value == 0 && !string.IsNullOrEmpty(Selected))
            {
                value = options.Count;
                options.Add($"(unavailable) {Path.GetFileNameWithoutExtension(Selected)}");
                paths.Add(Selected);
            }
            return ui.AddDropdown("Character", options, i =>
            {
                if (i < 0 || i >= paths.Count) return;
                Selected = paths[i];
                onPicked?.Invoke(paths[i]);
            }, value);
        }

        /// <summary>
        /// <see cref="AddPicker"/> for a demo that loads its character once: picking reloads the active scene, whose
        /// controller then loads the new choice. <paramref name="notice"/> (from <see cref="ResolvePath"/>) is shown
        /// below the dropdown when set.
        /// </summary>
        public static Dropdown AddReloadingPicker(DemoUiBuilder ui, string currentPath, string notice)
        {
            var dropdown = AddPicker(ui, currentPath, _ => ReloadActiveScene());
            if (!string.IsNullOrEmpty(notice)) ui.AddLabel(notice);
            return dropdown;
        }

        private static void ReloadActiveScene()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (Application.CanStreamedLevelBeLoaded(sceneName))
                SceneManager.LoadScene(sceneName);
            else
                Debug.LogWarning($"[Samples] Scene '{sceneName}' is not in Build Settings; the picked character loads the next time it opens.");
        }
    }
}
