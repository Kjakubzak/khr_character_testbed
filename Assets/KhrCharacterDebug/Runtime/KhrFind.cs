using UnityEngine;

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

        /// <summary>Destroy that also works in Edit mode, where <see cref="Object.Destroy(Object)"/> is an error.</summary>
        public static void Destroy(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
