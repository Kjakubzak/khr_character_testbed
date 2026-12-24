using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace KhrCharacterDebug.Tests
{
    public static class SemanticDebugTestCleanup
    {
        public static HashSet<EventSystem> EventSystems() => new HashSet<EventSystem>(KhrFind.All<EventSystem>(true));

        /// <summary>Removes every Debug canvas, the overlay line root and the EventSystems a test added.</summary>
        public static void DestroyDebugObjects(HashSet<EventSystem> before)
        {
            foreach (var panel in KhrFind.All<KhrDebugPanel>(true)) KhrFind.Destroy(panel.gameObject);
            var lines = GameObject.Find(KhrDebugDraw.LineRootName);
            if (lines != null) KhrFind.Destroy(lines);
            foreach (var es in KhrFind.All<EventSystem>(true))
                if (before == null || !before.Contains(es)) KhrFind.Destroy(es.gameObject);
        }
    }
}
