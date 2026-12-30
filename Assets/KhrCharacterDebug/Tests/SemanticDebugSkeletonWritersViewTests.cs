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
    /// <summary>U-D6 and U-D7 views in a bare scene.</summary>
    public class SemanticDebugSkeletonWritersViewTests
    {
        private Scene _scene;
        private Scene _previous;
        private HashSet<UnityEngine.EventSystems.EventSystem> _eventSystemsBefore;
        private readonly Dictionary<KhrCharacterImportPlugin, bool> _saved = new Dictionary<KhrCharacterImportPlugin, bool>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _eventSystemsBefore = SemanticDebugTestCleanup.EventSystems();
            _previous = SceneManager.GetActiveScene();
            _scene = SceneManager.CreateScene("KhrDebugRig" + System.Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(_scene);
            foreach (var plugin in GLTFSettings.GetOrCreateSettings().ImportPlugins)
                if (plugin is KhrCharacterImportPlugin character)
                {
                    _saved[character] = character.Enabled;
                    character.Enabled = true;
                }
            var cam = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" };
            cam.transform.position = new Vector3(0f, 1f, 3f);
            cam.transform.LookAt(new Vector3(0f, 1f, 0f));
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
            foreach (var entry in _saved) entry.Key.Enabled = entry.Value;
            _saved.Clear();
            SemanticDebugTestCleanup.DestroyDebugObjects(_eventSystemsBefore);
        }

        private static IEnumerator Import(string name, List<GameObject> result)
        {
            string path = SemanticDebugTestData.FixturePath(name);
            if (!File.Exists(path)) Assert.Ignore($"{name}.glb is not in this checkout.");
            var bytes = File.ReadAllBytes(path);
            var host = new GameObject("ImportHost");
            var importer = new GLTFSceneImporter(new MemoryStream(bytes), new ImportOptions { AsyncCoroutineHelper = host.AddComponent<AsyncCoroutineHelper>() });
            var task = importer.LoadSceneAsync();
            float deadline = Time.realtimeSinceStartup + 30f;
            while (!task.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            if (task.Exception != null) throw task.Exception;
            var root = importer.LastLoadedScene;
            root.AddComponent<KhrSourceJson>().SetSourceBytes(bytes, name + ".glb");
            result.Add(root);
            importer.Dispose();
            Object.Destroy(host);
        }

        // Panel text only: the roles overlay labels each node with the same text as its table row.
        private static List<string> Texts(KhrCharacterSemanticDebug debug) =>
            debug.Panel.GetComponentsInChildren<Text>(true)
                .Where(t => debug.Panel.WorldLabels == null || !t.transform.IsChildOf(debug.Panel.WorldLabels))
                .Select(t => t.text).ToList();

        [UnityTest]
        public IEnumerator SkeletonRolesListTheFileRolesAndLabelTheNodes()
        {
            var imported = new List<GameObject>();
            yield return Import("SC-Body", imported);
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(imported[0]);
            debug.Panel.SetOpen(DebugTool.SkeletonRoles, true);
            yield return null;
            yield return null;
            var texts = Texts(debug);
            Assert.IsTrue(texts.Any(t => t == "adapter selected 'unity_humanoid_v1' (most associations): UnityGLTF choice"));
            Assert.IsTrue(texts.Any(t => t == "hips · n1 · \"Hips\""));
            Assert.IsTrue(debug.ShowRoles);
            Assert.GreaterOrEqual(debug.Panel.Draw.LabelsRequested, 19, "one label per associated node");
        }

        [UnityTest]
        public IEnumerator MissingRolesNoteListsOnlyRolesTheAdapterDidNotUse()
        {
            var imported = new List<GameObject>();
            yield return Import("SC-Body", imported);
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.SetAvailability(DebugTool.SkeletonRoles, ToolAvailability.Offered, "missing roles");
            debug.Show();
            debug.Panel.SelectSubject(imported[0]);
            debug.Panel.SetOpen(DebugTool.SkeletonRoles, true);
            yield return null;
            var texts = Texts(debug);
            Assert.IsFalse(texts.Any(t => t == "hips · n1 · \"Hips\""), "a role the adapter used is not listed");
            Assert.IsTrue(texts.Any(t => t.StartsWith("missing roles only:")));
        }

        [UnityTest]
        public IEnumerator ExpandedCardShowsTheWhyChainAndMissingRoles()
        {
            var imported = new List<GameObject>();
            yield return Import("SC-Degraded", imported);
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.SetAvailability(DebugTool.Provenance, ToolAvailability.OnByDefault, ProvenanceView.ExpandedNote);
            debug.Show();
            debug.Panel.SelectSubject(imported[0]);
            yield return null;
            var texts = Texts(debug);
            Assert.IsTrue(texts.Any(t => t.StartsWith("Why each capability has its status")));
            int status = texts.IndexOf("SkeletonMapping: Degraded", texts.IndexOf(texts.First(t => t.StartsWith("Why each capability"))));
            Assert.Greater(status, 0, "the skeleton chain starts with its status");
            Assert.IsTrue(texts.Skip(status).Take(6).Any(t => t == ProvenanceCard.RoleGapsBelow), "then its cause");
            Assert.IsTrue(texts.Skip(status).Take(8).Any(t => t.StartsWith("from the file: KHR_character_skeleton_mapping in extensionsUsed")), "then the file fact");
            int missing = texts.IndexOf("Missing roles");
            Assert.Greater(missing, status);
            Assert.AreEqual(1, texts.Count(t => t.Contains("leftFoot") && t.Contains("SK:68")), "the role gap is stated once, under Missing roles");
            Assert.Greater(texts.FindIndex(t => t.Contains("leftFoot") && t.Contains("SK:68")), missing);
        }

        [UnityTest]
        public IEnumerator MissingHumanoidRolesAreToolWarnings()
        {
            var imported = new List<GameObject>();
            yield return Import("SC-Degraded", imported);
            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(imported[0]);
            debug.Panel.SetOpen(DebugTool.SkeletonRoles, true);
            yield return null;
            var texts = Texts(debug);
            Assert.IsTrue(texts.Any(t => t.Contains("leftFoot") && t.Contains("SK:68")));
        }

        [UnityTest]
        public IEnumerator WritersStripFollowsPlaybackAndCanStopIt()
        {
            var subject = new GameObject("Subject");
            subject.AddComponent<KhrCharacter>();
            var animation = subject.AddComponent<Animation>();
            var clip = new AnimationClip { name = "CMU_02_01", legacy = true, wrapMode = WrapMode.Loop };
            clip.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 10f, 1f));
            animation.AddClip(clip, clip.name);
            animation.clip = clip;
            animation.Play(clip.name);

            var debug = new GameObject("SemanticDebug").AddComponent<KhrCharacterSemanticDebug>();
            debug.Show();
            debug.Panel.SelectSubject(subject);
            debug.Panel.SetOpen(DebugTool.Writers, true);
            yield return null;
            var texts = Texts(debug);
            Assert.IsTrue(texts.Any(t => t.Contains(WritersStrip.Banner)));
            Assert.IsTrue(texts.Any(t => t == "playing: CMU_02_01 (this scene keeps it)"));
            Assert.IsTrue(texts.Any(t => t == DebugCredits.CmuMotion));

            var stop = debug.Panel.GetComponentsInChildren<Button>(true)
                .Single(b => b.GetComponentInChildren<Text>(true).text.StartsWith("Stop auto-play"));
            Assert.AreEqual("Stop auto-play: Animation.Stop() (app action)", stop.GetComponentInChildren<Text>(true).text,
                "a button that changes the scene ends with \"(app action)\"");
            stop.onClick.Invoke();
            Assert.IsFalse(animation.isPlaying);
            float until = Time.realtimeSinceStartup + 1.3f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(Texts(debug).Any(t => t == WritersStrip.NotPlaying));
            Assert.IsFalse(stop.gameObject.activeSelf, "nothing is playing, so there is nothing to stop");
        }
    }
}
