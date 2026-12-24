using UnityEngine;

namespace Samples.Shared.SemanticDebug
{
    /// <summary>
    /// The Sample Hub's "Semantic debug tools" switch. It resets every Play session, like the character pick, so a
    /// recording session always starts with Debug mode off.
    /// </summary>
    public static class SemanticDebugMode
    {
        public static bool Enabled { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForPlaySession() => Enabled = false;
    }
}
