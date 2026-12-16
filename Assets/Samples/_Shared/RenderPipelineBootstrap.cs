using UnityEngine;
using UnityEngine.Rendering;

namespace Samples.Shared
{
    /// <summary>
    /// Gives a sample scene a three-light character rig (key, fill and rim directional lights), a sky-to-ground
    /// ambient gradient and a skybox reflection probe, so it renders the same whether the project uses the Built-in
    /// render pipeline or a Scriptable Render Pipeline (e.g. URP). Render-pipeline-agnostic and idempotent: it only
    /// adds lights if the scene has no directional light.
    /// </summary>
    [DisallowMultipleComponent]
    public class RenderPipelineBootstrap : MonoBehaviour
    {
        // The demo cameras sit on the world -Z side looking +Z, with the character turned to face them, so a light
        // whose direction points +Z lights the side the camera sees.
        [Tooltip("Euler rotation of the key light: above the camera, to screen right.")]
        public Vector3 LightEuler = new Vector3(35f, -35f, 0f);

        [Tooltip("Intensity of the key light.")]
        public float LightIntensity = 1.25f;

        [Tooltip("Euler rotation of the fill light: low, from screen left.")]
        public Vector3 FillEuler = new Vector3(12f, 40f, 0f);

        [Tooltip("Intensity of the fill light.")]
        public float FillIntensity = 0.55f;

        [Tooltip("Euler rotation of the rim light: above and behind the character.")]
        public Vector3 RimEuler = new Vector3(30f, 200f, 0f);

        [Tooltip("Intensity of the rim light.")]
        public float RimIntensity = 0.8f;

        [Tooltip("Ambient colour at the horizon (the middle of the gradient).")]
        public Color AmbientColor = new Color(0.5f, 0.51f, 0.55f, 1f);

        [Tooltip("Ambient colour from above.")]
        public Color AmbientSkyColor = new Color(0.62f, 0.65f, 0.72f, 1f);

        [Tooltip("Ambient colour from below.")]
        public Color AmbientGroundColor = new Color(0.3f, 0.29f, 0.28f, 1f);

        [Tooltip("Cubemap size of the skybox reflection probe; 0 turns the probe off.")]
        public int ReflectionResolution = 128;

        /// <summary>True when a Scriptable Render Pipeline asset is active (URP/HDRP), false for Built-in.</summary>
        public static bool IsScriptableRenderPipelineActive =>
            GraphicsSettings.defaultRenderPipeline != null || GraphicsSettings.currentRenderPipeline != null;

        private void Awake() => Configure();

        /// <summary>Ensures the light rig exists and sets the ambient gradient. Safe to call repeatedly.</summary>
        public void Configure()
        {
            EnsureLightRig();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = AmbientSkyColor;
            RenderSettings.ambientEquatorColor = AmbientColor;
            RenderSettings.ambientGroundColor = AmbientGroundColor;
            EnsureReflectionProbe();
        }

        private void EnsureLightRig()
        {
            foreach (var existing in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (existing != null && existing.type == LightType.Directional)
                    return;

            var key = AddLight("Key Light (Bootstrap)", LightEuler, LightIntensity, new Color(1f, 0.97f, 0.92f));
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.6f;
            AddLight("Fill Light (Bootstrap)", FillEuler, FillIntensity, new Color(0.86f, 0.91f, 1f));
            AddLight("Rim Light (Bootstrap)", RimEuler, RimIntensity, Color.white);
        }

        private Light AddLight(string name, Vector3 euler, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(euler);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        // The scenes carry no baked lighting, so metallic and glossy materials (pubchar's suit) have nothing to
        // reflect and render nearly black. A probe that captures only the skybox (culling mask 0) gives them an
        // environment. Skipped when there is no graphics device (batch mode with -nographics).
        private void EnsureReflectionProbe()
        {
            if (ReflectionResolution <= 0 || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (GetComponentInChildren<ReflectionProbe>() != null) return;

            var go = new GameObject("Skybox Reflection Probe (Bootstrap)");
            go.transform.SetParent(transform, false);
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.cullingMask = 0;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.resolution = ReflectionResolution;
            probe.size = new Vector3(1000f, 1000f, 1000f);
            probe.RenderProbe();
        }
    }
}
