using UnityEngine;
using UnityEngine.SceneManagement;

namespace Samples.Shared.SemanticDebug
{
    /// <summary>Adds one <see cref="SemanticDebugHost"/> to every loaded scene, so no scene file has to change.</summary>
    public static class SemanticDebugInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureHost(scene);

        /// <summary>The scene's host, created on first call.</summary>
        public static SemanticDebugHost EnsureHost(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (var root in scene.GetRootGameObjects())
            {
                var existing = root.GetComponent<SemanticDebugHost>();
                if (existing != null) return existing;
            }
            var go = new GameObject(SemanticDebugHost.ObjectName);
            if (go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
            return go.AddComponent<SemanticDebugHost>();
        }
    }
}
