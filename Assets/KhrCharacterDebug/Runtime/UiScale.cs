using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KhrCharacterDebug
{
    /// <summary>
    /// One UI size for every runtime canvas: 100% (the default; there is no DPI auto-scale), 115% or 125%. Canvases made
    /// by <see cref="KhrDebugTheme.OverlayCanvas"/> follow it; a host may hand its own scalers to <see cref="Follow"/>.
    /// Layout code works in logical units: a canvas at this scale is <c>Screen.width / Value</c> units wide.
    /// </summary>
    public static class UiScale
    {
        public const float Default = 1f;

        /// <summary>The sizes a user can pick.</summary>
        public static readonly IReadOnlyList<float> Offered = new[] { 1f, 1.15f, 1.25f };

        private static readonly List<CanvasScaler> Scalers = new List<CanvasScaler>();
        private static float _value = Default;

        /// <summary>Raised after <see cref="Value"/> changes.</summary>
        public static event Action Changed;

        /// <summary>The current size; any value snaps to the nearest offered size.</summary>
        public static float Value
        {
            get => _value;
            set
            {
                float snapped = Nearest(value);
                if (snapped == _value) return;
                _value = snapped;
                Scalers.RemoveAll(s => s == null);
                foreach (var scaler in Scalers) scaler.scaleFactor = _value;
                Changed?.Invoke();
            }
        }

        /// <summary>"100%", "115%" or "125%".</summary>
        public static string Label(float scale) => Mathf.RoundToInt(scale * 100f) + "%";

        /// <summary>Makes <paramref name="scaler"/> a constant-pixel-size scaler at <see cref="Value"/>, now and after
        /// every change.</summary>
        public static void Follow(CanvasScaler scaler)
        {
            if (scaler == null) return;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = _value;
            Scalers.RemoveAll(s => s == null);
            if (!Scalers.Contains(scaler)) Scalers.Add(scaler);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForPlaySession() => Value = Default;

        private static float Nearest(float value)
        {
            float best = Offered[0];
            foreach (float offered in Offered)
                if (Math.Abs(offered - value) < Math.Abs(best - value)) best = offered;
            return best;
        }
    }
}
