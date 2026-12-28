using KhrCharacterDebug;
using UnityEngine;
using UnityGLTF.KhrCharacter;

namespace Samples.Shared
{
    /// <summary>
    /// The one character the Inspect panel describes and the visualiser draws. A scene can hold several hubs (Gaze &amp;
    /// Camera loads SC-Body beside the face): the pick prefers a hub with expression data and keeps it while it lives
    /// and still has some. Worked out once per frame, so both readers agree.
    /// </summary>
    public static class InspectedHub
    {
        private static KhrCharacter _current;
        private static int _frame = -1;

        public static KhrCharacter Current
        {
            get
            {
                if (_frame == Time.frameCount) return _current;
                _frame = Time.frameCount;
                _current = KhrFind.Prefer(_current, () => KhrFind.All<KhrCharacter>(),
                    hub => hub.ExpressionResponses != null || hub.Expressions != null, hub => hub != null);
                return _current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            _current = null;
            _frame = -1;
        }
    }
}
