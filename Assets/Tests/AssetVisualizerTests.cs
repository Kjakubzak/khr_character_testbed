using System.Collections;
using System.Collections.Generic;
using System.Linq;
using KhrCharacterDebug;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Samples.Shared;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// PlayMode coverage for <see cref="AssetVisualizer"/> on real imported fixtures: toggling
    /// <see cref="AssetVisualizer.ShowBounds"/> creates/destroys a bounds <see cref="LineRenderer"/> (SC-Face has
    /// renderers), toggling <see cref="AssetVisualizer.ShowSkeleton"/> creates/destroys skeleton lines (SC-Body has
    /// a mapped skeleton), and <see cref="AssetVisualizer.Wireframe"/> flips its flag without throwing. The
    /// LineRenderers draw under both pipelines; only wireframe is pipeline-sensitive (exercised flag-only here).
    /// </summary>
    public class AssetVisualizerTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            GL.wireframe = false; // never leak the global flag between cases
            foreach (var o in _created)
                if (o != null) Object.DestroyImmediate(o);
            _created.Clear();
        }

        private AssetVisualizer NewVisualizer()
        {
            var go = new GameObject("AssetVisualizerUnderTest", typeof(AssetVisualizer));
            _created.Add(go);
            return go.GetComponent<AssetVisualizer>();
        }

        [UnityTest]
        public IEnumerator Wireframe_FlipsFlag_WithoutThrowing()
        {
            var viz = NewVisualizer();
            yield return null;

            viz.Wireframe = true;
            Assert.IsTrue(viz.Wireframe, "Wireframe should report enabled.");
            yield return null;

            viz.Wireframe = false;
            Assert.IsFalse(viz.Wireframe, "Wireframe should report disabled.");
        }

        [UnityTest]
        public IEnumerator ShowBounds_CreatesAndDestroysLine()
        {
            var load = SandboxTestUtil.LoadSynthetic("SC-Face.glb", _created);
            yield return load;

            var viz = NewVisualizer();
            yield return null; // viz.Update binds the character root from the loaded KhrCharacter

            viz.ShowBounds = true;
            yield return null; // LateUpdate builds the bounds box

            Assert.IsNotNull(viz.GetComponentInChildren<LineRenderer>(), "ShowBounds should create a bounds LineRenderer.");

            viz.ShowBounds = false;
            yield return null; // Destroy() resolves at end of frame

            Assert.IsNull(viz.GetComponentInChildren<LineRenderer>(), "clearing ShowBounds should destroy the bounds line.");
        }

        [Test]
        public void TheOverlayColoursAreTheUnityTokenColour()
        {
            var viz = NewVisualizer();
            var unity = SemanticDebugStyle.TextColor(DebugClass.Derived);
            Assert.AreEqual(unity, viz.BoundsColor, "renderer bounds are Unity data, never FILE blue");
            Assert.AreEqual(new Color(unity.r, unity.g, unity.b, viz.SkeletonColor.a), viz.SkeletonColor, "Unity bone lines");
            Assert.Less(viz.SkeletonColor.a, viz.BoundsColor.a, "bones at a lower alpha keep the two apart");
        }

        [UnityTest]
        public IEnumerator InALoadedSceneTheLinesUseTheUnityColourNotTheStoredOnes()
        {
            CharacterLoader.ForceSyntheticForTests = true;
            try
            {
                yield return SceneManager.LoadSceneAsync("CharacterShowcase", LoadSceneMode.Additive);
                var scene = SceneManager.GetSceneByName("CharacterShowcase");
                Assert.IsTrue(scene.IsValid() && scene.isLoaded, "CharacterShowcase should be in Build Settings");
                try
                {
                    var viz = scene.GetRootGameObjects().Select(r => r.GetComponentInChildren<AssetVisualizer>()).FirstOrDefault(v => v != null);
                    Assert.IsNotNull(viz, "the scene carries an AssetVisualizer");
                    float end = Time.realtimeSinceStartup + 60f;
                    while ((InspectedHub.Current == null || !InspectedHub.Current.IsReady) && Time.realtimeSinceStartup < end) yield return null;
                    Assert.IsNotNull(InspectedHub.Current, "the character loaded");
                    viz.ShowBounds = true;
                    viz.ShowSkeleton = true;
                    yield return null;
                    yield return null;
                    var lines = viz.GetComponentsInChildren<LineRenderer>();
                    var bounds = lines.Single(l => l.name == "BoundsBox");
                    var unity = SemanticDebugStyle.TextColor(DebugClass.Derived);
                    Assert.AreEqual((Color32)unity, (Color32)bounds.startColor);
                    Assert.AreEqual((Color32)unity, (Color32)bounds.endColor);
                    // The synthetic showcase character (SC-FacePlus) has no skeleton mapping, so it draws no bone
                    // lines; ShowSkeleton_CreatesAndDestroysLines checks their colour on SC-Body.
                    Assert.AreEqual(new Color(unity.r, unity.g, unity.b, 0.55f), viz.SkeletonColor, "not the colour the scene stores");
                    foreach (var bone in lines.Where(l => l.name == "Bone"))
                        Assert.AreEqual((Color32)viz.SkeletonColor, (Color32)bone.startColor);
                }
                finally
                {
                    SceneManager.UnloadSceneAsync(scene);
                }
                yield return null;
            }
            finally
            {
                CharacterLoader.ForceSyntheticForTests = false;
            }
        }

        // LineRenderer keeps 8-bit colours, so its colours are compared as Color32.
        [UnityTest]
        public IEnumerator ShowSkeleton_CreatesAndDestroysLines()
        {
            var load = SandboxTestUtil.LoadSynthetic("SC-Body.glb", _created);
            yield return load;

            var viz = NewVisualizer();
            yield return null; // viz.Update binds the loaded character (and its SkeletonMap)

            viz.ShowSkeleton = true;
            yield return null;

            var bones = viz.GetComponentsInChildren<LineRenderer>();
            Assert.Greater(bones.Length, 0, "ShowSkeleton should create skeleton LineRenderers for a mapped rig.");
            foreach (var bone in bones)
            {
                Assert.AreEqual((Color32)viz.SkeletonColor, (Color32)bone.startColor, "UNITY at the bone alpha");
                Assert.AreEqual((Color32)viz.SkeletonColor, (Color32)bone.endColor);
            }

            viz.ShowSkeleton = false;
            yield return null;

            Assert.AreEqual(0, viz.GetComponentsInChildren<LineRenderer>().Length,
                "clearing ShowSkeleton should destroy the skeleton lines.");
        }
    }
}
