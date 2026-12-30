using System.Collections.Generic;
using KhrCharacterDebug;
using UnityEngine;
using UnityEngine.UI;

namespace Samples.Shared
{
    /// <summary>
    /// The credit owed to a third-party motion dataset for a clip retargeted from it (see
    /// <c>Assets/SampleAssets/ATTRIBUTION.md</c>, "Characters/clips~"). The pipeline keeps the source clip's name as
    /// the prefix: <c>CMU_*</c> from the CMU database, <c>Neutral_*</c> from 100STYLE.
    /// </summary>
    public static class MotionCredit
    {
        public const string Cmu = "Motion: CMU Graphics Lab Motion Capture Database (mocap.cs.cmu.edu)";
        public const string HundredStyle = "Motion: The 100STYLE Dataset - Ian Mason, CC BY 4.0 (trimmed, resampled, retargeted)";

        /// <summary>The credit line for <paramref name="clipName"/>, or null when it needs none.</summary>
        public static string For(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return null;
            if (clipName.StartsWith("CMU_", System.StringComparison.Ordinal)) return Cmu;
            if (clipName.StartsWith("Neutral_", System.StringComparison.Ordinal)) return HundredStyle;
            return null;
        }
    }

    /// <summary>
    /// A small line at the bottom centre of the free centre naming the motion dataset of any credited clip that is
    /// playing on a legacy <see cref="Animation"/>, whether a demo auto-played it or the user picked it. It stays
    /// visible while H hides the panels. Installed once per play session and kept across scene loads.
    /// </summary>
    public sealed class MotionCreditOverlay : MonoBehaviour
    {
        public const float PollSeconds = 0.5f;

        private static MotionCreditOverlay _instance;
        private Text _text;
        private GameObject _strip;
        private float _nextPoll;
        private readonly List<string> _lines = new List<string>();

        /// <summary>The credit text on screen, or null when none is shown.</summary>
        public static string Current =>
            _instance != null && _instance._strip != null && _instance._strip.activeSelf ? _instance._text.text : null;

        /// <summary>The strip, anchored at the canvas's bottom-left with its pivot at its bottom centre.</summary>
        public static RectTransform Strip => _instance != null && _instance._strip != null ? (RectTransform)_instance._strip.transform : null;

        /// <summary>The strip's centre in canvas units: under the free centre of the current layout, or at the
        /// canvas's centre when no sample host has solved one.</summary>
        public static float StripCentre(PanelRegions? regions, float canvasWidth) =>
            regions.HasValue && regions.Value.Credit.width > 0f ? regions.Value.Credit.center.x : canvasWidth * 0.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install() => Ensure();

        public static MotionCreditOverlay Ensure()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("MotionCreditOverlay");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MotionCreditOverlay>();
            return _instance;
        }

        private void Awake()
        {
            KhrDebugTheme.OverlayCanvas(gameObject, KhrDebugTheme.SortCredit, raycasts: false);

            _strip = new GameObject("Strip", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)_strip.transform;
            rt.SetParent(transform, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0f);
            Place();
            var bg = _strip.GetComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.55f);
            bg.raycastTarget = false;
            var fit = _strip.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var layout = _strip.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 4, 4);

            var label = new GameObject("Text", typeof(RectTransform), typeof(Text));
            label.transform.SetParent(rt, false);
            _text = label.GetComponent<Text>();
            _text.font = KhrDebugTheme.Font;
            _text.fontSize = 12;
            _text.color = new Color(1f, 1f, 1f, 0.9f);
            _text.alignment = TextAnchor.MiddleCenter;
            _text.raycastTarget = false;
            _strip.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        // Re-centred every frame: the free centre moves when the Debug panel opens or the screen changes.
        private void Place()
        {
            var rt = (RectTransform)_strip.transform;
            float width = ((RectTransform)transform).rect.width;
            var position = new Vector2(StripCentre(SemanticDebug.SemanticDebugHost.CurrentRegions, width), PanelLayout.CreditBottom);
            if (rt.anchoredPosition != position) rt.anchoredPosition = position;
        }

        private void Update()
        {
            Place();
            if (Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + PollSeconds;

            _lines.Clear();
            foreach (var animation in KhrFind.All<Animation>())
            {
                if (!animation.isActiveAndEnabled || !animation.isPlaying) continue;
                foreach (AnimationState state in animation)
                {
                    if (state == null || state.clip == null || !animation.IsPlaying(state.name)) continue;
                    string credit = MotionCredit.For(state.clip.name);
                    if (credit != null && !_lines.Contains(credit)) _lines.Add(credit);
                }
            }

            if (_lines.Count == 0)
            {
                if (_strip.activeSelf) _strip.SetActive(false);
                return;
            }
            string text = string.Join("\n", _lines);
            if (_text.text != text) _text.text = text;
            if (!_strip.activeSelf) _strip.SetActive(true);
        }
    }
}
