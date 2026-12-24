using UnityEngine;
using UnityEngine.SceneManagement;

namespace KhrCharacterDebug
{
    /// <summary>Scene queries that compile without deprecation warnings from Unity 2022.2 to Unity 6.5.</summary>
    public static class KhrFind
    {
        public static T[] All<T>(bool includeInactive = false) where T : Object
        {
#if UNITY_6000_5_OR_NEWER
            return includeInactive ? Object.FindObjectsByType<T>(FindObjectsInactive.Include) : Object.FindObjectsByType<T>();
#else
            return Object.FindObjectsByType<T>(
                includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude, FindObjectsSortMode.None);
#endif
        }

        public static T Any<T>() where T : Object => Object.FindAnyObjectByType<T>();

        /// <summary>
        /// Keeps <paramref name="current"/> while it is alive and qualifies, without scanning. Otherwise scans and
        /// returns the first live candidate that qualifies, else <paramref name="current"/> if alive, else the first
        /// live candidate. Keeping the current pick means two qualifying candidates never alternate.
        /// </summary>
        public static T Prefer<T>(T current, System.Func<System.Collections.Generic.IReadOnlyList<T>> scan, System.Func<T, bool> qualifies, System.Func<T, bool> alive) where T : class
        {
            bool currentAlive = current != null && alive(current);
            if (currentAlive && qualifies(current)) return current;
            T first = null;
            foreach (var candidate in scan())
            {
                if (candidate == null || !alive(candidate)) continue;
                if (qualifies(candidate)) return candidate;
                if (first == null) first = candidate;
            }
            return currentAlive ? current : first;
        }

        /// <summary>Destroy that also works in Edit mode, where <see cref="Object.Destroy(Object)"/> is an error.</summary>
        public static void Destroy(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        /// <summary>
        /// Removes a UI object from its layout at once: Destroy waits for the end of the frame, and until then the
        /// object would still take space in its parent's layout.
        /// </summary>
        public static void Discard(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying)
            {
                go.SetActive(false);
                go.transform.SetParent(null, false);
            }
            Destroy(go);
        }

        /// <summary>Puts a root object in the scene of <paramref name="anchor"/>, including the DontDestroyOnLoad scene.</summary>
        public static void PlaceInSceneOf(GameObject go, GameObject anchor)
        {
            if (go == null || anchor == null) return;
            var scene = anchor.scene;
            if (!scene.IsValid() || go.scene == scene) return;
            // That scene cannot be a MoveGameObjectToScene target.
            if (Application.isPlaying && scene.buildIndex == -1 && scene.name == "DontDestroyOnLoad") Object.DontDestroyOnLoad(go);
            else SceneManager.MoveGameObjectToScene(go, scene);
        }
    }
}
