using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityGLTF;
using UnityGLTF.KhrCharacter;
using KhrCharacterDebug;

namespace KhrCharacterDebug.Tests
{
    /// <summary>
    /// U-D2 and U-D3 against UnityGLTF itself: the re-implemented suppression terms give UnityGLTF's v, and the live
    /// table and graph follow the controller in a bare scene.
    /// </summary>
    public class SemanticDebugExpressionViewTests
    {
        private Scene _scene;
        private Scene _previous;
        private HashSet<UnityEngine.EventSystems.EventSystem> _eventSystemsBefore;
        private readonly List<(KhrCharacterImportPlugin Plugin, bool Enabled, bool Controller)> _saved =
            new List<(KhrCharacterImportPlugin, bool, bool)>();

        [Test]
        public void SuppressionMathEqualsUnityGltfApplySuppressions()
        {
            var edges = new List<SuppressionEdge>
            {
                new SuppressionEdge { Source = 0, Target = 2, Type = "block", Threshold = 0.5, Amount = 0.75, HasThreshold = true },
                new SuppressionEdge { Source = 1, Target = 2, Type = "blend", Amount = 0.5 },
                new SuppressionEdge { Source = 2, Target = 0, Type = "blend", Amount = 1 },
                new SuppressionEdge { Source = 3, Target = 1, Type = "ACME_custom", Amount = 1 },
                new SuppressionEdge { Source = 0, Target = 3, Type = "block", Threshold = 0, Amount = 1, HasThreshold = true },
            };
            var lists = new List<IReadOnlyList<SuppressionEntry>> { new List<SuppressionEntry>(), new List<SuppressionEntry>(), new List<SuppressionEntry>(), new List<SuppressionEntry>() };
            foreach (var e in edges)
                ((List<SuppressionEntry>)lists[e.Source]).Add(new SuppressionEntry
                {
                    SourceIndex = e.Source,
                    TargetIndex = e.Target,
                    Type = e.Type == "block" ? SuppressionType.Block : e.Type == "blend" ? SuppressionType.Blend : SuppressionType.Identity,
                    Amount = e.Amount,
                    Threshold = e.Threshold,
                });
            var random = new System.Random(7);
            var cases = new List<double[]> { new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { 0.5, 1.0, 1.0, 1.0 }, new[] { 0.5000001, 0.3, 0.9, 0.2 } };
            for (int i = 0; i < 20; i++) cases.Add(Enumerable.Range(0, 4).Select(_ => random.NextDouble()).ToArray());
            foreach (var u in cases)
                CollectionAssert.AreEqual(ExpressionDriverPipeline.ApplySuppressions(u, lists), SuppressionMath.V(u, edges),
                    string.Join(", ", u));
        }

        [Test]
        public void OmittedTypeMatchesUnityGltfBlend()
        {
            var edges = SuppressionMath.EdgesFrom(SemanticDebugTestData.Json(SemanticDebugExpressionTests.OmittedTypeJson));
            var lists = new List<IReadOnlyList<SuppressionEntry>>
            {
                new List<SuppressionEntry>(),
                edges.Select(e => new SuppressionEntry { SourceIndex = 1, TargetIndex = 0, Type = SuppressionType.Blend, Amount = e.Amount }).ToList(),
            };
            foreach (var u in new[] { new[] { 1.0, 1.0 }, new[] { 0.4, 0.8 }, new[] { 0.0, 1.0 } })
                CollectionAssert.AreEqual(ExpressionDriverPipeline.ApplySuppressions(u, lists), SuppressionMath.V(u, edges), string.Join(", ", u));
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _eventSystemsBefore = SemanticDebugTestCleanup.EventSystems();
            _previous = SceneManager.GetActiveScene();
            _scene = SceneManager.CreateScene("KhrDebugExpr" + System.Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(_scene);
            foreach (var plugin in GLTFSettings.GetOrCreateSettings().ImportPlugins)
                if (plugin is KhrCharacterImportPlugin character)
                {
                    _saved.Add((character, character.Enabled, character.CreateExpressionController));
                    character.Enabled = true;
                    character.CreateExpressionController = true;
                }
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnloadScene()
        {
            if (_previous.IsValid()) SceneManager.SetActiveScene(_previous);
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
        }

        // Runs even when the test fails, and before UnityTearDown unloads the scene.
        [TearDown]
        public void RestoreSettings()
        {
            foreach (var (plugin, enabled, controller) in _saved)
            {
                plugin.Enabled = enabled;
                plugin.CreateExpressionController = controller;
            }
            _saved.Clear();
            SemanticDebugTestCleanup.DestroyDebugObjects(_eventSystemsBefore);
        }

        private static IEnumerator Import(byte[] glb, List<GameObject> result)
        {
            var host = new GameObject("ImportHost");
            var importer = new GLTFSceneImporter(new MemoryStream(glb), new ImportOptions { AsyncCoroutineHelper = host.AddComponent<AsyncCoroutineHelper>() });
            var task = importer.LoadSceneAsync();
            float deadline = Time.realtimeSinceStartup + 30f;
            while (!task.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            if (task.Exception != null) throw task.Exception;
            result.Add(importer.LastLoadedScene);
            importer.Dispose();
            Object.Destroy(host);
        }

        [UnityTest]
        public IEnumerator TableAndGraphFollowTheController()
        {
            string path = SemanticDebugTestData.FixturePath("SC-FacePlus");
            if (!File.Exists(path)) Assert.Ignore("SC-FacePlus.glb is not in this checkout.");
            var bytes = File.ReadAllBytes(path);
            var imported = new List<GameObject>();
            yield return Import(bytes, imported);
            var root = imported[0];
            root.AddComponent<KhrSourceJson>().SetSourceBytes(bytes, "SC-FacePlus.glb");
            var controller = root.GetComponentInChildren<ExpressionController>();
            Assert.IsNotNull(controller, "CreateExpressionController should add the Unity applicator");

            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(root);
            debug.Panel.SetOpen(DebugTool.ExpressionTable, true);
            debug.Panel.SetOpen(DebugTool.SuppressionGraph, true);
            controller.SetWeight("aa", 1f);
            controller.SetWeight("happy", 1f);
            yield return WaitRefresh();

            var texts = debug.Panel.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList();
            Assert.IsTrue(texts.Any(t => t.Contains(SemanticDebugStyle.BarLegend)), "the bar legend is shown");
            Assert.IsTrue(texts.Any(t => t.Contains("[6] aa")), "row for aa");
            Assert.IsTrue(texts.Any(t => t.Contains("v[6] = u[6]·(1 - clamp(Σ)) = 1.00·(1 - 1.00) = 0.00")),
                string.Join("\n", texts.Where(t => t.StartsWith("v["))));
            Assert.IsTrue(texts.Any(t => t.Contains("blend ×1")));

            controller.SetWeight("happy", 0f);
            yield return WaitRefresh();
            texts = debug.Panel.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList();
            Assert.IsTrue(texts.Any(t => t.Contains("v[6] = u[6]·(1 - clamp(Σ)) = 1.00·(1 - 0.00) = 1.00")));

            debug.ToggleFreeze();
            controller.SetWeight("happy", 1f);
            yield return WaitRefresh();
            texts = debug.Panel.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList();
            Assert.IsTrue(texts.Any(t => t.Contains("= 1.00·(1 - 0.00) = 1.00")), "Z freezes the readouts");
        }

        private static IEnumerator WaitRefresh()
        {
            float until = Time.realtimeSinceStartup + 0.35f;
            while (Time.realtimeSinceStartup < until) yield return null;
        }
    }
}
