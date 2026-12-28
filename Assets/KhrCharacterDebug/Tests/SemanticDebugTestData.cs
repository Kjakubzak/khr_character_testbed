using System.IO;
using System.Linq;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using KhrCharacterDebug;

namespace KhrCharacterDebug.Tests
{
    /// <summary>
    /// Files the debug-core tests read: the vendored shared foundation in the core's <c>Shared~</c> folder (wherever
    /// the core folder lives) and the testbed fixtures. Paths are relative to the project folder, which is the
    /// editor's working directory. A test that needs a missing file is ignored, not failed.
    /// </summary>
    public static class SemanticDebugTestData
    {
        public static string ProjectRoot => Directory.GetCurrentDirectory();

        private static string _shared;

        public static string SharedFolder
        {
            get
            {
                if (_shared != null) return _shared;
                string direct = Path.Combine(ProjectRoot, "Assets", "KhrCharacterDebug", "Shared~");
                if (File.Exists(Path.Combine(direct, "debug-tokens.json"))) return _shared = direct;
                foreach (var top in new[] { "Assets", "Packages", Path.Combine("Library", "PackageCache") })
                {
                    string root = Path.Combine(ProjectRoot, top);
                    if (!Directory.Exists(root)) continue;
                    var found = Directory.GetDirectories(root, "Shared~", SearchOption.AllDirectories)
                        .FirstOrDefault(d => File.Exists(Path.Combine(d, "debug-tokens.json")));
                    if (found != null) return _shared = found;
                }
                return null;
            }
        }

        public static string SharedPath(string relative)
        {
            if (SharedFolder == null) Assert.Ignore("The debug core's Shared~ folder was not found.");
            return Path.Combine(SharedFolder, relative);
        }

        public static JObject Golden(string name) =>
            JObject.Parse(File.ReadAllText(SharedPath(Path.Combine("goldens", name + ".semantics.json"))));

        public static JObject Tokens() => JObject.Parse(File.ReadAllText(SharedPath("debug-tokens.json")));

        /// <summary>Testbed fixture path for a golden name.</summary>
        public static string FixturePath(string name)
        {
            string assets = Path.Combine(ProjectRoot, "Assets", "SampleAssets");
            switch (name)
            {
                case "pubchar":
                case "pubchar_arkit":
                case "proxy":
                case "goblin":
                    return Path.Combine(assets, "Characters", name, name + ".glb");
                default:
                    return Path.Combine(assets, "Synthetic", name + ".glb");
            }
        }

        /// <summary>FileFacts for a fixture; ignores the test when the file is absent or an un-fetched LFS pointer.</summary>
        public static FileFacts Facts(string name)
        {
            string path = FixturePath(name);
            if (!File.Exists(path)) Assert.Ignore($"{name}.glb is not in this checkout.");
            var facts = FileFacts.FromGlb(File.ReadAllBytes(path), Path.GetFileName(path));
            if (facts == null) Assert.Ignore($"{name}.glb has no glTF JSON (LFS pointer?).");
            return facts;
        }

        /// <summary>
        /// A golden may list paths (dotted, <c>[]</c> for every array item) whose values it stores as null, to keep a
        /// source rig's joint names out of plain-text files. The same values are nulled in the actual summary.
        /// </summary>
        public const string RedactedKey = "_redacted";

        public static void ApplyRedactions(JObject golden, JObject actual)
        {
            if (!(golden[RedactedKey] is JArray paths)) return;
            foreach (var path in paths.Values<string>())
                Null(actual, path.Split('.'), 0);
        }

        private static void Null(JToken token, string[] parts, int index)
        {
            if (token == null || index >= parts.Length) return;
            string part = parts[index];
            bool each = part.EndsWith("[]");
            string key = each ? part.Substring(0, part.Length - 2) : part;
            if (!(token is JObject obj) || !obj.ContainsKey(key)) return;
            if (index == parts.Length - 1 && !each)
            {
                obj[key] = JValue.CreateNull();
                return;
            }
            if (each && obj[key] is JArray items)
                foreach (var item in items) Null(item, parts, index + 1);
            else
                Null(obj[key], parts, index + 1);
        }

        /// <summary>A minimal glTF JSON document with the given top-level members spliced in.</summary>
        public static FileFacts Json(string members) =>
            FileFacts.Parse("{\"asset\":{\"version\":\"2.0\"}" + (string.IsNullOrEmpty(members) ? "" : "," + members) + "}", "inline.gltf");
    }
}
