using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityGLTF.KhrCharacter;
using KhrCharacterDebug;
using Samples.Shared;
using Samples.Shared.SemanticDebug;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// App-placed move handles in the 3D view: the handle is POLICY orange, and while the Debug panel is open the host
    /// labels each handle the core does not label already (through the core's HostDraw hook). The gaze target keeps
    /// the core's one label.
    /// </summary>
    public class SemanticDebugAppTargetLabelTests
    {
        private Scene _loaded;
        private SemanticDebugHost _host;
        private HashSet<UnityEngine.EventSystems.EventSystem> _eventSystemsBefore;

        [SetUp]
        public void SetUp()
        {
            SemanticDebugMode.ResetForPlaySession();
            DemoShortcuts.ResetHiddenState();
            _eventSystemsBefore = new HashSet<UnityEngine.EventSystems.EventSystem>(KhrFind.All<UnityEngine.EventSystems.EventSystem>(true));
        }

        [TearDown]
        public void DestroyDebugObjects()
        {
            foreach (var panel in KhrFind.All<KhrDebugPanel>(true)) Object.Destroy(panel.gameObject);
            var lines = GameObject.Find(KhrDebugDraw.LineRootName);
            if (lines != null) Object.Destroy(lines);
            foreach (var es in KhrFind.All<UnityEngine.EventSystems.EventSystem>(true))
                if (!_eventSystemsBefore.Contains(es)) Object.Destroy(es.gameObject);
        }

        [UnityTearDown]
        public IEnumerator UnloadScene()
        {
            SemanticDebugMode.ResetForPlaySession();
            DemoShortcuts.ResetHiddenState();
            DemoUiBuilder.DebugTint = false;
            CharacterLoader.ForceSyntheticForTests = false;
            if (_loaded.IsValid() && _loaded.isLoaded) yield return SceneManager.UnloadSceneAsync(_loaded);
            _loaded = default;
            yield return null;
        }

        [Test]
        public void AMoveHandleIsPolicyOrange()
        {
            var go = new GameObject("Target");
            try
            {
                Assert.AreEqual(SemanticDebugStyle.Fill(DebugClass.Policy), go.AddComponent<RuntimeMoveWidget>().HandleColor);
            }
            finally
            {
                Object.Destroy(go);
            }
        }

        private T InScene<T>() where T : Component
        {
            foreach (var root in _loaded.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }
            return null;
        }

        private IEnumerator Load(string scene)
        {
            CharacterLoader.ForceSyntheticForTests = true;
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Additive);
            _loaded = SceneManager.GetSceneByName(scene);
            Assert.IsTrue(_loaded.IsValid() && _loaded.isLoaded, $"{scene} should be in Build Settings");
            _host = SemanticDebugInstaller.EnsureHost(_loaded);
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        private List<string> Labels() => _host.Panel.Draw.LabelTexts.ToList();

        [UnityTest]
        public IEnumerator TheAimTargetGetsTheHostLabelWhileThePanelIsOpen()
        {
            yield return Load("AnimationRigging");
            float end = Time.realtimeSinceStartup + 60f;
            while (InScene<RuntimeMoveWidget>() == null && Time.realtimeSinceStartup < end) yield return null;
            if (InScene<RuntimeMoveWidget>() == null) Assert.Ignore("AnimationRigging: no aim target (no head bone in this character).");

            _host.HandleTab();
            yield return Wait(1.2f);
            Assert.IsTrue(_host.Core.Shown);
            Assert.AreEqual(1, Labels().Count(t => t == SemanticDebugHost.AppTargetLabel), "one label at the aim target");

            _host.HandleTab();
            yield return null;
            yield return null;
            Assert.IsFalse(_host.Core.Shown);
            Assert.IsFalse(Labels().Contains(SemanticDebugHost.AppTargetLabel), "only while the Debug panel is open");
        }

        [UnityTest]
        public IEnumerator TheGazeTargetHasOneLabelNotTwo()
        {
            yield return Load("GazeAndCamera");
            float end = Time.realtimeSinceStartup + 60f;
            while (InScene<GazeSolver>() == null && Time.realtimeSinceStartup < end) yield return null;
            var gaze = InScene<GazeSolver>();
            if (gaze == null) Assert.Ignore("GazeAndCamera: no gaze adapter (the character has no expressions here).");

            var add = _loaded.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true))
                .FirstOrDefault(b => b.GetComponentInChildren<Text>(true)?.text == "Add movable target");
            Assert.IsNotNull(add, "the demo panel offers a movable gaze target");
            add.onClick.Invoke();
            Assert.IsNotNull(gaze.Target);
            Assert.IsNotNull(gaze.Target.GetComponent<RuntimeMoveWidget>(), "the handle moves the gaze target");

            _host.HandleTab();
            yield return null;
            var subject = gaze.GetComponentInParent<KhrCharacter>();
            if (subject != null) _host.Panel.SelectSubject(subject.gameObject);
            if (!_host.Core.ShowGaze) _host.Core.HandleKey(_host.Core.GazeKey);
            yield return Wait(1.2f);
            var labels = Labels();
            Assert.AreEqual(1, labels.Count(t => t.Contains("gaze target")), string.Join(" | ", labels));
            Assert.IsFalse(labels.Contains(SemanticDebugHost.AppTargetLabel), "the core already labels the gaze target");
        }
    }
}
