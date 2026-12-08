using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityGLTF.KhrCharacter;
using Samples.Shared;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// Universal-import gate. Iterates every fixture across every registered
    /// <see cref="CharacterLoader.AssetSourceCatalog"/> source (Synthetic + FromBlender + any
    /// user-added folder) and asserts each imports without exception. New fixtures show up
    /// automatically — the discovery mechanism is the same catalog the GlbViewer's preset
    /// dropdown reads, so adding an SC-*/VH-*/user-registered `.glb` makes it flow into this
    /// suite with zero test-file edits.
    ///
    /// Complements the deep-per-fixture assertion suites (<see cref="SandboxSchemaConformanceTests"/>,
    /// <see cref="SandboxFromBlenderTests"/>). Those test specific KHR shapes; this test just
    /// asserts nothing catches fire on load — a crash-safe gate over the full corpus.
    /// </summary>
    public class SandboxAllFixturesTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null) Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ValueSource pulls the fixture list from the catalog at test-collection time. If the
        // catalog is empty (no fixtures generated yet), NUnit reports "no cases" for this test
        // rather than failing — no fixtures = nothing to gate.
        [UnityTest]
        public IEnumerator Load_EveryCatalogFixture_Succeeds(
            [ValueSource(typeof(SandboxTestUtil), nameof(SandboxTestUtil.AllCatalogFixturePaths))]
            string absolutePath)
        {
            var load = SandboxTestUtil.LoadFromAbsolutePath(absolutePath, _created);
            yield return load;
            Assert.IsNotNull(load.Current,
                $"{System.IO.Path.GetFileName(absolutePath)}: import returned null. Source path: {absolutePath}");
            // Assertion is deliberately soft: "no crash + scene root non-null." Detailed KHR
            // shape assertions live in the per-fixture suites; this gate is about universal
            // survival across the full corpus. A hub component MAY be absent (e.g. a plain
            // .glb dropped into a user-registered folder that has no KHR content).
        }

        // Anti-hollow floor for the [ValueSource] above: an empty catalog yields "no cases" (NOT a failure), so a
        // separate lower-bound assertion is needed to fail LOUDLY when fixture discovery collapses (deleted fixtures
        // or a mis-detected asset-source dir). Counts discovered PATHS (un-smudged LFS pointers included), so it
        // guards discovery — not smudge state — and therefore holds on a no-LFS checkout too. The committed corpus is
        // Synthetic (>=10) + FromBlender (11) = >=21; 15 sits above any single source so losing a whole source trips it.
        [Test]
        public void Catalog_DiscoversFixtures_AboveLowerBound()
        {
            var paths = SandboxTestUtil.AllCatalogFixturePaths();
            Assert.GreaterOrEqual(paths.Length, 15,
                $"Fixture catalog discovered only {paths.Length} .glb/.gltf file(s) — expected the committed " +
                "Synthetic + FromBlender corpus (>=21). A near-empty catalog means fixtures were deleted or an " +
                "asset-source directory wasn't detected, which would silently hollow out the universal-import gate.");
        }

        [Test]
        public void CharactersSource_MissingDirectory_CreatesNoSourceAndListsNothing()
        {
            string missing = Path.Combine(Path.GetTempPath(), "khr-characters-missing-" + System.Guid.NewGuid().ToString("N"));
            Assert.IsNull(CharacterLoader.CreateCharactersSource(missing));
            CollectionAssert.IsEmpty(CharacterLoader.CharacterGlbPaths(missing));
            var orphan = new CharacterLoader.AssetSource { Label = "orphan", Directory = missing, OneFolderPerAsset = true };
            CollectionAssert.IsEmpty(new List<string>(orphan.EnumerateAssets()));
        }

        [Test]
        public void CharactersSource_ListsManifestGlbs_SkipsLfsPointersHiddenFoldersAndBadManifests()
        {
            string root = Path.Combine(Path.GetTempPath(), "khr-characters-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                string real = WriteCharacter(root, "real", "real", "real.glb", Glb);
                string renamed = WriteCharacter(root, "renamed", "renamed", "body.glb", Glb);
                WriteCharacter(root, "pointer", "pointer", "pointer.glb", System.Text.Encoding.ASCII.GetBytes(
                    "version https://git-lfs.github.com/spec/v1\noid sha256:0000\nsize 12\n"));
                WriteCharacter(root, "clips~", "clips", "clips.glb", Glb);
                WriteCharacter(root, ".hidden", "hidden", "hidden.glb", Glb);
                WriteCharacter(root, "missing", "missing", "missing.glb", null);
                WriteCharacter(root, "escape", "escape", Path.Combine("..", "real", "real.glb"), null);
                WriteFile(root, Path.Combine("nomanifest", "nomanifest.glb"), Glb);
                WriteFile(root, Path.Combine("badjson", "character.json"), System.Text.Encoding.UTF8.GetBytes("{ not json"));
                WriteFile(root, Path.Combine("badjson", "badjson.glb"), Glb);
                Directory.CreateDirectory(Path.Combine(root, "empty"));

                var source = CharacterLoader.CreateCharactersSource(root);
                Assert.IsNotNull(source);
                Assert.AreEqual(CharacterLoader.CharactersSourceLabel, source.Label);
                CollectionAssert.AreEqual(new[] { real, renamed }, new List<string>(source.EnumerateAssets()));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        [Test]
        public void CharactersSource_HonoursTheKhrCharactersNameFilter()
        {
            string root = Path.Combine(Path.GetTempPath(), "khr-characters-" + System.Guid.NewGuid().ToString("N"));
            string previous = System.Environment.GetEnvironmentVariable("KHR_CHARACTERS");
            try
            {
                WriteCharacter(root, "a", "alpha", "a.glb", Glb);
                string b = WriteCharacter(root, "b", "beta", "b.glb", Glb);
                System.Environment.SetEnvironmentVariable("KHR_CHARACTERS", " beta ,gamma");
                CollectionAssert.AreEqual(new[] { b }, CharacterLoader.CharacterGlbPaths(root));
            }
            finally
            {
                System.Environment.SetEnvironmentVariable("KHR_CHARACTERS", previous);
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        // On CI the Characters tree exists without its GLBs: the source must still register (and list nothing).
        [Test]
        public void Catalog_RegistersTheCharactersSource_ExactlyWhenItsDirectoryExists()
        {
            string dir = System.Environment.GetEnvironmentVariable("KHR_CHARACTERS_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Application.dataPath, "SampleAssets", "Characters");
            int registered = 0;
            foreach (var source in CharacterLoader.AssetSourceCatalog.Sources)
                if (source.AutoDetected && source.Label == CharacterLoader.CharactersSourceLabel)
                {
                    registered++;
                    Assert.IsTrue(source.OneFolderPerAsset, "the Characters source lists one folder per character.");
                    Assert.AreEqual(Path.GetFullPath(dir), Path.GetFullPath(source.Directory));
                }
            Assert.AreEqual(Directory.Exists(dir) ? 1 : 0, registered, $"Characters source registrations for '{dir}'.");
        }

        [UnityTest]
        [Category("Characters")]
        public IEnumerator Load_EveryCharactersSourceAsset_Succeeds(
            [ValueSource(typeof(SandboxTestUtil), nameof(SandboxTestUtil.CharactersSourceAssetPaths))]
            string absolutePath)
        {
            var task = CharacterLoader.LoadAsync(absolutePath, null);
            yield return SandboxTestUtil.WaitFor(task, 180f);
            var scene = SandboxTestUtil.ResolveScene(task, _created);
            Assert.IsNotNull(scene.GetComponent<KhrCharacter>(),
                $"{Path.GetFileName(absolutePath)}: imported without a KhrCharacter hub.");
        }

        private static readonly byte[] Glb = { 0x67, 0x6C, 0x54, 0x46, 2, 0, 0, 0, 12, 0, 0, 0 };

        // Writes <root>/<folder>/character.json naming glbFile, plus the GLB itself when bytes is not null; returns
        // the GLB path.
        private static string WriteCharacter(string root, string folder, string name, string glbFile, byte[] bytes)
        {
            string json = "{\"schema\": \"khr-character-unity-test/1\", \"name\": \"" + name + "\", \"glb\": \""
                          + glbFile.Replace("\\", "\\\\") + "\"}";
            WriteFile(root, Path.Combine(folder, "character.json"), System.Text.Encoding.UTF8.GetBytes(json));
            string glb = Path.Combine(root, folder, glbFile);
            if (bytes != null) WriteFile(root, Path.Combine(folder, glbFile), bytes);
            return glb;
        }

        private static string WriteFile(string root, string relativePath, byte[] bytes)
        {
            string path = Path.Combine(root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, bytes);
            return path;
        }
    }
}
