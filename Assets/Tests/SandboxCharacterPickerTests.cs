using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityGLTF.KhrCharacter;
using Samples.Shared;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// The shared <see cref="CharacterPicker"/> as each demo controller consumes it. A picked source-list path is what
    /// the controller loads; a picked path that cannot load (an un-smudged Git-LFS pointer) falls back to the demo
    /// default with an on-screen notice and no logged error. Each controller is added to a fresh GameObject by its
    /// <see cref="DemoCatalog"/> type name, so its Start runs as it does in the demo scene.
    /// </summary>
    public class SandboxCharacterPickerTests
    {
        // Every demo whose controller loads a character in Start, a non-default Synthetic fixture to pick there, and
        // how many characters the controller loads (Gaze & Camera adds its SC-Body camera-hint companion).
        private static readonly Dictionary<string, (string Pick, int Characters)> Demos =
            new Dictionary<string, (string Pick, int Characters)>
            {
                { "CharacterShowcase", ("SC-Body", 1) },
                { "GlbViewer", ("SC-Body", 1) },
                { "Expressions", ("SC-Body", 1) },
                { "GazeAndCamera", ("SC-FacePlus", 2) },
                { "RigAndPose", ("SC-FacePlus", 1) },
                { "RoundTrip", ("SC-FacePlus", 1) },
                { "Health", ("SC-FacePlus", 1) },
                { "VisibilityHints", ("SC-FacePlus", 1) },
                { "HumanoidAnimation", ("SC-FacePlus", 1) },
                { "AnimationRigging", ("SC-FacePlus", 1) },
            };

        public static string[] DemoNames()
        {
            var names = new List<string>(Demos.Keys);
            names.Sort(System.StringComparer.Ordinal);
            return names.ToArray();
        }

        private readonly List<GameObject> _rootsBefore = new List<GameObject>();
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            CharacterPicker.Selected = null;
            CharacterLoader.ForceSyntheticForTests = true;
            _rootsBefore.Clear();
            _rootsBefore.AddRange(SceneManager.GetActiveScene().GetRootGameObjects());
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            CharacterPicker.Selected = null;
            CharacterLoader.ForceSyntheticForTests = false;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_rootsBefore.Contains(go)) Object.Destroy(go);
            if (_tempDir != null && Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
            _tempDir = null;
            yield return null;
        }

        [Test]
        public void Demos_CoverEveryCatalogDemoThatLoadsACharacter()
        {
            foreach (var d in DemoCatalog.HubDemos)
                if (d.SceneName != "AnimationSandbox")
                    Assert.IsTrue(Demos.ContainsKey(d.SceneName), $"{d.SceneName} has no character-picker test entry.");
        }

        [Test]
        public void Entries_ListTheCatalogSourcesWithSourceLabels()
        {
            var entries = CharacterPicker.Entries();
            foreach (var (source, path) in CharacterLoader.AssetSourceCatalog.EnumerateAll())
                Assert.IsTrue(entries.Contains(($"{source.Label}: {Path.GetFileNameWithoutExtension(path)}", path)),
                    $"{path} is missing from the picker entries.");
        }

        [Test]
        public void ResolvePath_PrefersALoadableSelection_ElseTheExplicitPathWithANotice()
        {
            Assert.AreEqual("explicit.glb", CharacterPicker.ResolvePath("explicit.glb", out var none));
            Assert.IsNull(none);

            string real = EntryPath("Synthetic: SC-Body");
            CharacterPicker.Selected = real;
            Assert.AreEqual(real, CharacterPicker.ResolvePath("explicit.glb", out none));
            Assert.IsNull(none);

            CharacterPicker.Selected = WritePointer();
            Assert.IsNull(CharacterPicker.ResolvePath(null, out var notice));
            StringAssert.Contains("Git-LFS pointer", notice);
        }

        [Test]
        public void Picker_ShowsAnUnloadableSelection_SoPickingTheDefaultClearsIt()
        {
            string pointer = WritePointer();
            CharacterPicker.Selected = pointer;
            var dropdown = CharacterPicker.AddPicker(DemoUiBuilder.Create("Picker test"), null, null);
            Assert.AreEqual("(unavailable) pointer", dropdown.options[dropdown.value].text);

            dropdown.value = 0;
            Assert.IsNull(CharacterPicker.Selected, "picking the default should clear the selection.");
        }

        [UnityTest]
        public IEnumerator Controller_LoadsThePickedSourceListCharacter([ValueSource(nameof(DemoNames))] string demo)
        {
            string pick = EntryPath("Synthetic: " + Demos[demo].Pick);
            CharacterPicker.Selected = pick;
            var controller = AddController(demo);
            yield return WaitForCharacters(controller, Demos[demo].Characters, 60f);

            Assert.AreEqual(Demos[demo].Characters, CharacterCount(controller), $"{demo}: characters loaded.");
            if (demo == "GazeAndCamera")
                Assert.IsTrue(AnyTextContains($"Character: {Demos[demo].Pick}."), "Gaze & Camera should name the picked face.");
            else
                Assert.AreEqual(pick, CharacterLoader.LastLoadedSourcePath, $"{demo} should load the picked character.");
        }

        [UnityTest]
        public IEnumerator Controller_FallsBackToItsDefault_WhenThePickIsAnLfsPointer([ValueSource(nameof(DemoNames))] string demo)
        {
            string pointer = WritePointer();
            CharacterPicker.Selected = pointer;
            var controller = AddController(demo);
            // Visibility Hints' default is its procedural figure, which is not a loaded character.
            int expected = demo == "VisibilityHints" ? 0 : Demos[demo].Characters;
            yield return WaitForCharacters(controller, expected, 60f);
            yield return null;

            Assert.AreEqual(expected, CharacterCount(controller), $"{demo}: characters loaded.");
            Assert.AreNotEqual(pointer, CharacterLoader.LastLoadedSourcePath, $"{demo} must not import the pointer.");
            Assert.IsTrue(AnyTextContains("Git-LFS pointer"), $"{demo} should explain why the pick was not used.");
            if (demo == "VisibilityHints")
                Assert.IsNotNull(controller.transform.Find("LoadedContent/VisibilityHintsFigure"), "the procedural figure");
        }

        [UnityTest]
        [Category("Characters")]
        public IEnumerator Controller_LoadsASampleCharacter(
            [ValueSource(nameof(DemoNames))] string demo, [Values("pubchar", "goblin")] string character)
        {
            string path = EntryPath(CharacterLoader.CharactersSourceLabel + ": " + character, required: false);
            if (path == null) Assert.Ignore($"{character} is not in the Characters source (no LFS content).");
            CharacterPicker.Selected = path;
            var controller = AddController(demo);
            yield return WaitForCharacters(controller, Demos[demo].Characters, 180f);
            yield return null;

            Assert.AreEqual(Demos[demo].Characters, CharacterCount(controller), $"{demo}: characters loaded.");
            if (demo == "GazeAndCamera")
                Assert.IsTrue(AnyTextContains($"Character: {character}."), "Gaze & Camera should name the picked face.");
            else
                Assert.AreEqual(path, CharacterLoader.LastLoadedSourcePath, $"{demo} should load {character}.");
        }

        private static GameObject AddController(string demo)
        {
            var descriptor = DemoCatalog.Find(demo);
            Assert.IsTrue(descriptor.HasValue, $"{demo} is not in the DemoCatalog.");
            var type = System.Type.GetType(descriptor.Value.ControllerTypeName);
            Assert.IsNotNull(type, $"controller type '{descriptor.Value.ControllerTypeName}' did not resolve.");
            var go = new GameObject(demo + "Controller");
            go.AddComponent(type);
            return go;
        }

        private static IEnumerator WaitForCharacters(GameObject controller, int count, float timeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (Time.realtimeSinceStartup < deadline && CharacterCount(controller) < count) yield return null;
            yield return null;
        }

        private static int CharacterCount(GameObject controller)
            => controller.GetComponentsInChildren<KhrCharacter>(true).Length;

        private static bool AnyTextContains(string fragment)
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var text in root.GetComponentsInChildren<Text>(true))
                    if (text.text != null && text.text.Contains(fragment)) return true;
            return false;
        }

        private static string EntryPath(string label, bool required = true)
        {
            foreach (var (entryLabel, path) in CharacterPicker.Entries())
                if (entryLabel == label) return path;
            if (required) Assert.Fail($"no picker entry '{label}'.");
            return null;
        }

        private string WritePointer()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "khr-picker-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            string path = Path.Combine(_tempDir, "pointer.glb");
            File.WriteAllText(path, "version https://git-lfs.github.com/spec/v1\noid sha256:0000\nsize 12\n");
            return path;
        }
    }
}
