using UnityEngine;
#if !ENABLE_LEGACY_INPUT_MANAGER && ENABLE_INPUT_SYSTEM && KHR_DEBUG_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KhrCharacterDebug
{
    /// <summary>
    /// Key presses from whichever input backend the project uses: the Input Manager when it is enabled, else the
    /// Input System package when it is installed. With neither, no key is ever reported.
    /// </summary>
    public static class KhrDebugInput
    {
        public static bool KeyDown(KeyCode key)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(key);
#elif ENABLE_INPUT_SYSTEM && KHR_DEBUG_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            var mapped = Map(key);
            return keyboard != null && mapped != Key.None && keyboard[mapped].wasPressedThisFrame;
#else
            return false;
#endif
        }

#if !ENABLE_LEGACY_INPUT_MANAGER && ENABLE_INPUT_SYSTEM && KHR_DEBUG_INPUT_SYSTEM
        private static Key Map(KeyCode key)
        {
            if (key >= KeyCode.A && key <= KeyCode.Z) return Key.A + (key - KeyCode.A);
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9) return key == KeyCode.Alpha0 ? Key.Digit0 : Key.Digit1 + (key - KeyCode.Alpha1);
            if (key >= KeyCode.F1 && key <= KeyCode.F12) return Key.F1 + (key - KeyCode.F1);
            switch (key)
            {
                case KeyCode.Tab: return Key.Tab;
                case KeyCode.Space: return Key.Space;
                case KeyCode.Escape: return Key.Escape;
                case KeyCode.Return: return Key.Enter;
                case KeyCode.BackQuote: return Key.Backquote;
                default: return Key.None;
            }
        }
#endif
    }
}
