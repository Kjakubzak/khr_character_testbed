using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace KhrCharacterDebug
{
    /// <summary>One spec issue found in the file JSON alone (X-1 <c>issues[]</c>).</summary>
    public sealed class FileIssue
    {
        public string Code, Severity, Pointer, SpecRef, Message;
    }

    public sealed class AnimationFacts
    {
        public int Total;
        public List<int> Expression = new List<int>();
        public List<int> ReferencePose = new List<int>();
        public List<int> Other = new List<int>();
        public List<string> OtherNames = new List<string>();
    }

    public sealed class SuppressionFact
    {
        public int? Target;
        public string Type;
        public double? Amount, Threshold;
    }

    public sealed class ExpressionFact
    {
        public int Index;
        public string Name;
        public int? Animation;
        public List<string> Kinds = new List<string>();
        public Dictionary<string, int> ChannelCounts = new Dictionary<string, int>();
        public List<SuppressionFact> Suppressions = new List<SuppressionFact>();
        public double? T;
        public string Pointer;
    }

    public sealed class CameraHintFact
    {
        public int Node;
        public string NodeName, Role, Label, DisplayName, Projection, Pointer;
        public int? Camera, TargetNode, NodeCamera;
        /// <summary>The authored <c>camera</c> / <c>targetNode</c> as JSON text, or null when absent.</summary>
        public string CameraToken, TargetNodeToken;
    }

    public sealed class CameraFact
    {
        public string Type;
        public double? Yfov, AspectRatio, Znear, Zfar, Xmag, Ymag;
    }

    public sealed class LookAtFact
    {
        public int Node;
        public string NodeName, Hint, Pointer;
    }

    public sealed class RoleFact
    {
        public string Role, NodeName;
        public int? Node;
    }

    public sealed class SkeletonSetFact
    {
        public string Set, Pointer;
        public List<RoleFact> Roles = new List<RoleFact>();
    }

    /// <summary>
    /// The FILE and SPEC-CALC layers of one glTF document, read once from its JSON with Newtonsoft. <see cref="Summary"/>
    /// is a port of the reference summariser <c>Shared~/x1_summary.py</c> and must equal its goldens; the
    /// typed lists are views of that summary. Names come from the file, never from runtime object names.
    /// </summary>
    public sealed class FileFacts
    {
        public const string Schema = "khr-character-semantics/1";
        private const string Expr = "KHR_character_expression";
        private static readonly string[] Kinds = { "morphtarget", "joint", "texture_transform" };

        /// <summary>Extensions that must not appear in <c>extensionsRequired</c>, with the line saying so.</summary>
        public static readonly (string Extension, string SpecRef)[] HintNotRequired =
        {
            ("KHR_node_camera_hint", "CAM:31"),
            ("KHR_node_visibility_hint", "NVH:34"),
            ("KHR_mesh_primitive_visibility_hint", "PVH:32"),
        };

        public JObject Root { get; }
        public string FileName { get; }
        private Func<string> _sha256Source;
        private string _sha256;

        /// <summary>SHA-256 of the source bytes, computed the first time it is asked for, or null.</summary>
        public string Sha256
        {
            get
            {
                if (_sha256 != null || _sha256Source == null) return _sha256;
                try { _sha256 = _sha256Source(); }
                catch (Exception) { _sha256 = null; }
                _sha256Source = null;
                return _sha256;
            }
        }

        /// <summary>Opens a source file; tests swap it.</summary>
        internal static Func<string, Stream> OpenRead = File.OpenRead;

        /// <summary>How many hashes this process computed; tests check none happens during a load.</summary>
        internal static int HashesComputed;

        public bool Listed { get; private set; }
        public bool Required { get; private set; }
        public bool LegacyObject { get; private set; }
        /// <summary>The designation is the <c>extensionsUsed</c> listing only (CH:37).</summary>
        public bool Designated => Listed;

        public IReadOnlyList<string> ExtensionsUsed { get; private set; }
        public IReadOnlyList<string> ExtensionsRequired { get; private set; }
        public IReadOnlyList<FileIssue> Issues { get; private set; }
        public AnimationFacts Animations { get; private set; }
        public IReadOnlyList<ExpressionFact> Expressions { get; private set; }
        public IReadOnlyList<CameraHintFact> CameraHints { get; private set; }
        public IReadOnlyList<LookAtFact> LookAtMarkers { get; private set; }
        public IReadOnlyList<SkeletonSetFact> SkeletonSets { get; private set; }
        public int NodeCount { get; private set; }
        public int CameraCount { get; private set; }
        public int MappingSetCount { get; private set; }
        public int NodeVisibilityHintCount { get; private set; }
        public int PrimitiveVisibilityHintCount { get; private set; }

        /// <summary><c>asset.copyright</c>, the file's own credit line, or null.</summary>
        public string AssetCopyright => Str((Root["asset"] as JObject)?["copyright"]);

        private readonly JObject _summary;
        private readonly Dictionary<string, int> _extensionCounts = new Dictionary<string, int>(StringComparer.Ordinal);

        private FileFacts(JObject root, string fileName, Func<string> sha256)
        {
            Root = root;
            FileName = string.IsNullOrEmpty(fileName) ? null : Path.GetFileName(fileName);
            _sha256Source = sha256;
            _summary = BuildSummary(root);
            CountExtensions(root);
            ReadTypedViews();
        }

        /// <summary>Facts for a JSON document, or null when it does not parse as a JSON object.</summary>
        public static FileFacts Parse(string json, string fileName = null, string sha256 = null) =>
            Parse(json, fileName, sha256 == null ? null : (Func<string>)(() => sha256), out _);

        /// <summary>Facts for a JSON document, or null with the reason in <paramref name="error"/>. Never throws.</summary>
        public static FileFacts Parse(string json, string fileName, Func<string> sha256, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(json))
            {
                error = "the JSON is empty";
                return null;
            }
            try
            {
                if (JToken.Parse(json) is JObject root) return new FileFacts(root, fileName, sha256);
                error = "the JSON is not an object";
            }
            catch (JsonException e)
            {
                error = "not valid JSON (" + e.Message + ")";
            }
            catch (Exception e)
            {
                error = Describe(e);
            }
            return null;
        }

        /// <summary>Facts for GLB or .gltf bytes, or null when they hold no glTF JSON (for example an LFS pointer).</summary>
        public static FileFacts FromGlb(byte[] bytes, string fileName) => FromGlb(bytes, fileName, out _);

        /// <summary>As <see cref="FromGlb(byte[], string)"/>; the bytes are hashed only when <see cref="Sha256"/> is read.</summary>
        public static FileFacts FromGlb(byte[] bytes, string fileName, out string error)
        {
            string json;
            try { json = ExtractJson(bytes); }
            catch (Exception e)
            {
                error = Describe(e);
                return null;
            }
            if (json == null)
            {
                error = NoJson;
                return null;
            }
            return Parse(json, fileName, () => Sha256Of(bytes), out error);
        }

        /// <summary>
        /// Facts for a file on disk. For a GLB only the header and the JSON chunk are read; the whole file is streamed
        /// through the hash only when <see cref="Sha256"/> is read. Only the file name is kept.
        /// </summary>
        public static FileFacts FromFile(string path, out string error)
        {
            string json;
            try
            {
                using (var stream = OpenRead(path)) json = ReadJson(stream);
            }
            catch (Exception e)
            {
                error = Describe(e);
                return null;
            }
            if (json == null)
            {
                error = NoJson;
                return null;
            }
            return Parse(json, path, () =>
            {
                using (var stream = OpenRead(path)) return Sha256Of(stream);
            }, out error);
        }

        private const string NoJson = "no glTF JSON found (not a GLB or .gltf file, or a Git LFS pointer)";

        /// <summary>A reason for the card. File-system messages carry paths, so only their type is kept.</summary>
        internal static string Describe(Exception e)
        {
            switch (e)
            {
                case FileNotFoundException _:
                case DirectoryNotFoundException _:
                    return "the source file is missing";
                case IOException _:
                case UnauthorizedAccessException _:
                    return $"the source file could not be read ({e.GetType().Name})";
                case JsonException _:
                    return "not valid JSON (" + e.Message + ")";
                default:
                    string message = $"{e.GetType().Name}: {e.Message}";
                    return message.Length > 160 ? message.Substring(0, 160) + "..." : message;
            }
        }

        private static string ReadJson(Stream stream)
        {
            var header = new byte[20];
            int n = ReadFully(stream, header, 0, header.Length);
            if (n >= 20 && BitConverter.ToUInt32(header, 0) == 0x46546C67u)
            {
                long total = stream.CanSeek ? stream.Length : long.MaxValue;
                long offset = 12;
                var chunk = new byte[8];
                Array.Copy(header, 12, chunk, 0, 8);
                while (true)
                {
                    uint length = BitConverter.ToUInt32(chunk, 0);
                    uint type = BitConverter.ToUInt32(chunk, 4);
                    long start = offset + 8;
                    if (start + length > total) return null;
                    if (type == 0x4E4F534Au)
                    {
                        if (length > int.MaxValue) return null;
                        var json = new byte[length];
                        if (ReadFully(stream, json, 0, json.Length) != json.Length) return null;
                        return Encoding.UTF8.GetString(json);
                    }
                    if (!stream.CanSeek) return null;
                    offset = start + length;
                    stream.Seek(offset, SeekOrigin.Begin);
                    if (ReadFully(stream, chunk, 0, 8) != 8) return null;
                }
            }
            using (var rest = new MemoryStream())
            {
                rest.Write(header, 0, n);
                stream.CopyTo(rest);
                return ExtractJson(rest.ToArray());
            }
        }

        private static int ReadFully(Stream stream, byte[] buffer, int offset, int count)
        {
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buffer, offset + total, count - total);
                if (read <= 0) break;
                total += read;
            }
            return total;
        }

        public static string Sha256Of(byte[] bytes)
        {
            HashesComputed++;
            using (var hash = SHA256.Create()) return Hex(hash.ComputeHash(bytes));
        }

        public static string Sha256Of(Stream stream)
        {
            HashesComputed++;
            using (var hash = SHA256.Create()) return Hex(hash.ComputeHash(stream));
        }

        private static string Hex(byte[] hash) => string.Concat(hash.Select(b => b.ToString("x2")));

        /// <summary>The JSON chunk of a binary glTF, the text of a JSON glTF, or null.</summary>
        public static string ExtractJson(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 2) return null;
            if (bytes.Length >= 20 && BitConverter.ToUInt32(bytes, 0) == 0x46546C67u)
            {
                long offset = 12;
                while (offset + 8 <= bytes.Length)
                {
                    uint length = BitConverter.ToUInt32(bytes, (int)offset);
                    uint type = BitConverter.ToUInt32(bytes, (int)offset + 4);
                    long start = offset + 8;
                    if (start + length > bytes.Length) return null;
                    if (type == 0x4E4F534Au) return Encoding.UTF8.GetString(bytes, (int)start, (int)length);
                    offset = start + length;
                }
                return null;
            }
            string text = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
            return text.StartsWith("{", StringComparison.Ordinal) ? text : null;
        }

        /// <summary>The X-1 summary; only <c>file</c>, <c>tool</c>, <c>derived</c> and <c>policy</c> differ from the reference.</summary>
        public JObject Summary(string tool = "unity")
        {
            var copy = (JObject)_summary.DeepClone();
            copy["tool"] = tool;
            copy["file"] = new JObject { ["name"] = FileName, ["sha256"] = Sha256 };
            return copy;
        }

        /// <summary>How many extension objects with this name the document carries, anywhere.</summary>
        public int ExtensionObjectCount(string extension) =>
            _extensionCounts.TryGetValue(extension, out int n) ? n : 0;

        public CameraFact Camera(int index)
        {
            if (!(Root["cameras"] is JArray cameras) || index < 0 || index >= cameras.Count) return null;
            if (!(cameras[index] is JObject camera)) return null;
            var fact = new CameraFact { Type = Str(camera["type"]) };
            var p = camera["perspective"] as JObject;
            var o = camera["orthographic"] as JObject;
            fact.Yfov = Num(p?["yfov"]);
            fact.AspectRatio = Num(p?["aspectRatio"]);
            fact.Znear = Num(p?["znear"]) ?? Num(o?["znear"]);
            fact.Zfar = Num(p?["zfar"]) ?? Num(o?["zfar"]);
            fact.Xmag = Num(o?["xmag"]);
            fact.Ymag = Num(o?["ymag"]);
            return fact;
        }

        public string NodeName(int index)
        {
            var node = (Root["nodes"] as JArray)?.ElementAtOrDefault(index) as JObject;
            return node == null ? null : Str(node["name"]);
        }

        public string AnimationName(int index)
        {
            var animation = (Root["animations"] as JArray)?.ElementAtOrDefault(index) as JObject;
            return animation == null ? null : Str(animation["name"]);
        }

        // ── X-1 port ────────────────────────────────────────────────────

        private static JObject BuildSummary(JObject gltf)
        {
            var ext = Obj(gltf["extensions"]);
            var used = Arr(gltf["extensionsUsed"]);
            var required = Arr(gltf["extensionsRequired"]);
            var nodes = Arr(gltf["nodes"]);
            var anims = Arr(gltf["animations"]);
            var cameras = Arr(gltf["cameras"]);
            var issues = new JArray();

            bool listed = Contains(used, "KHR_character");
            bool legacy = ext.ContainsKey("KHR_character");
            var designation = new JObject
            {
                ["layer"] = "file",
                ["pointer"] = "/extensionsUsed",
                ["listed"] = listed,
                ["required"] = Contains(required, "KHR_character"),
                ["legacyObject"] = legacy,
            };
            if (legacy)
                issues.Add(new JObject
                {
                    ["code"] = "KHR_CHARACTER_LEGACY_OBJECT",
                    ["severity"] = "error",
                    ["pointer"] = "/extensions/KHR_character",
                    ["specRef"] = "KHR_character:39",
                });
            foreach (var (hint, _) in HintNotRequired)
                if (Contains(required, hint))
                    issues.Add(new JObject
                    {
                        ["code"] = "PROHIBITED_EXTENSION_REQUIRED",
                        ["severity"] = "error",
                        ["pointer"] = "/extensionsRequired",
                        ["message"] = hint,
                    });

            var expressions = new JArray();
            var exprAnims = new SortedSet<long>();
            var entries = Arr(Obj(ext[Expr])["expressions"]);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = Obj(entries[i]);
                var es = Obj(e["extensions"]);
                var a = e["animation"];
                JToken t = JValue.CreateNull();
                if (TryLong(a, out long along)) exprAnims.Add(along);
                if (InRange(a, anims.Count, out int ai)) t = Duration(gltf, Obj(anims[ai]));
                var kinds = new JArray();
                var channels = new JObject();
                foreach (var k in Kinds)
                    if (es.ContainsKey(Expr + "_" + k))
                    {
                        kinds.Add(k);
                        channels[k] = Obj(es[Expr + "_" + k])["channels"]?.DeepClone() ?? new JArray();
                    }
                var suppressions = new JArray();
                foreach (var s in Arr(Obj(es[Expr + "_suppression"])["suppressions"]))
                {
                    var so = Obj(s);
                    var row = new JObject();
                    foreach (var k in new[] { "target", "type", "amount", "threshold" })
                        if (so.ContainsKey(k)) row[k] = so[k].DeepClone();
                    suppressions.Add(row);
                }
                expressions.Add(new JObject
                {
                    ["index"] = i,
                    ["name"] = e["name"]?.DeepClone() ?? JValue.CreateNull(),
                    ["animation"] = a?.DeepClone() ?? JValue.CreateNull(),
                    ["kinds"] = kinds,
                    ["channels"] = channels,
                    ["suppressions"] = suppressions,
                    ["pointer"] = $"/extensions/{Expr}/expressions/{i}",
                    ["specCalc"] = new JObject
                    {
                        ["T"] = t,
                        ["inputs"] = "max(last(s)) over the animation's channel samplers (accessor max)",
                    },
                });
            }

            var refPoses = new JArray();
            var rpSet = new SortedSet<int>();
            for (int i = 0; i < anims.Count; i++)
            {
                var anim = Obj(anims[i]);
                if (!(Obj(anim["extensions"])["KHR_character_reference_pose"] is JObject rp)) continue;
                rpSet.Add(i);
                var targets = new HashSet<string>(StringComparer.Ordinal);
                foreach (var c in Arr(anim["channels"]))
                {
                    var node = Obj(Obj(c)["target"])["node"];
                    if (IsInt(node)) targets.Add(node.ToString(Formatting.None));
                }
                refPoses.Add(new JObject
                {
                    ["animation"] = i,
                    ["name"] = anim["name"]?.DeepClone() ?? JValue.CreateNull(),
                    ["poseType"] = rp["poseType"]?.DeepClone() ?? JValue.CreateNull(),
                    ["targetNodes"] = targets.Count,
                    ["pointer"] = $"/animations/{i}/extensions/KHR_character_reference_pose",
                });
            }
            var other = new JArray();
            var otherNames = new JArray();
            for (int i = 0; i < anims.Count; i++)
                if (!exprAnims.Contains(i) && !rpSet.Contains(i))
                {
                    other.Add(i);
                    otherNames.Add(Obj(anims[i])["name"]?.DeepClone() ?? JValue.CreateNull());
                }

            var mappings = new JArray();
            foreach (var set in Obj(Obj(ext["KHR_character_expression_mapping"])["expressionSetMappings"]).Properties())
            {
                var inputs = new JArray();
                foreach (var input in Obj(set.Value).Properties())
                {
                    var sources = new JArray();
                    foreach (var s in Arr(input.Value))
                        sources.Add(new JObject
                        {
                            ["expression"] = Obj(s)["source"]?.DeepClone() ?? JValue.CreateNull(),
                            ["weight"] = Obj(s)["weight"]?.DeepClone() ?? JValue.CreateNull(),
                        });
                    inputs.Add(new JObject { ["name"] = input.Name, ["sources"] = sources });
                }
                mappings.Add(new JObject
                {
                    ["set"] = set.Name,
                    ["pointer"] = $"/extensions/KHR_character_expression_mapping/expressionSetMappings/{PointerToken(set.Name)}",
                    ["inputs"] = inputs,
                });
            }

            var skeletons = new JArray();
            foreach (var set in Obj(Obj(ext["KHR_character_skeleton_mapping"])["skeletalRigMappings"]).Properties())
            {
                var rows = new JArray();
                foreach (var role in Obj(set.Value).Properties())
                {
                    var n = role.Value is JObject assoc ? assoc["node"] : null;
                    rows.Add(new JObject
                    {
                        ["role"] = role.Name,
                        ["node"] = n?.DeepClone() ?? JValue.CreateNull(),
                        ["nodeName"] = InRange(n, nodes.Count, out int ni)
                            ? Obj(nodes[ni])["name"]?.DeepClone() ?? JValue.CreateNull()
                            : JValue.CreateNull(),
                    });
                }
                skeletons.Add(new JObject
                {
                    ["set"] = set.Name,
                    ["pointer"] = $"/extensions/KHR_character_skeleton_mapping/skeletalRigMappings/{PointerToken(set.Name)}",
                    ["roles"] = rows,
                });
            }

            var cams = new JArray();
            var looks = new JArray();
            var nvh = new JArray();
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = Obj(nodes[i]);
                var ne = Obj(n["extensions"]);
                if (ne.ContainsKey("KHR_node_camera_hint"))
                {
                    var h = Obj(ne["KHR_node_camera_hint"]);
                    var cam = h["camera"];
                    cams.Add(new JObject
                    {
                        ["node"] = i,
                        ["nodeName"] = Clone(n["name"]),
                        ["role"] = Clone(h["role"]),
                        ["camera"] = Clone(cam),
                        ["targetNode"] = Clone(h["targetNode"]),
                        ["label"] = Clone(h["label"]),
                        ["displayName"] = Clone(FirstTruthy(h["label"], n["name"], h["role"])),
                        ["nodeCamera"] = Clone(n["camera"]),
                        ["projection"] = InRange(cam, cameras.Count, out int ci)
                            ? Clone(Obj(cameras[ci])["type"])
                            : JValue.CreateNull(),
                        ["pointer"] = $"/nodes/{i}/extensions/KHR_node_camera_hint",
                    });
                }
                if (ne.ContainsKey("KHR_node_lookat_target"))
                {
                    // The marker's own members first; the fixed keys always win.
                    var row = new JObject();
                    foreach (var p in Obj(ne["KHR_node_lookat_target"]).Properties()) row[p.Name] = p.Value.DeepClone();
                    row["node"] = i;
                    row["nodeName"] = Clone(n["name"]);
                    row["pointer"] = $"/nodes/{i}/extensions/KHR_node_lookat_target";
                    looks.Add(row);
                }
                if (ne.ContainsKey("KHR_node_visibility_hint"))
                {
                    var h = Obj(ne["KHR_node_visibility_hint"]);
                    var roles = h["roles"]?.DeepClone() ?? new JArray();
                    nvh.Add(new JObject
                    {
                        ["node"] = i,
                        ["nodeName"] = Clone(n["name"]),
                        ["roles"] = roles,
                        ["label"] = Clone(h["label"]),
                        ["displayName"] = Clone(FirstTruthy(h["label"], n["name"], JoinRoles(roles))),
                        ["pointer"] = $"/nodes/{i}/extensions/KHR_node_visibility_hint",
                    });
                }
            }
            var pvh = new JArray();
            var meshes = Arr(gltf["meshes"]);
            for (int m = 0; m < meshes.Count; m++)
            {
                var prims = Arr(Obj(meshes[m])["primitives"]);
                for (int p = 0; p < prims.Count; p++)
                {
                    if (!(Obj(Obj(prims[p])["extensions"])["KHR_mesh_primitive_visibility_hint"] is JObject h)) continue;
                    var roles = h["roles"]?.DeepClone() ?? new JArray();
                    pvh.Add(new JObject
                    {
                        ["mesh"] = m,
                        ["primitive"] = p,
                        ["roles"] = roles,
                        ["label"] = Clone(h["label"]),
                        ["displayName"] = Clone(FirstTruthy(h["label"], JoinRoles(roles))),
                        ["pointer"] = $"/meshes/{m}/primitives/{p}/extensions/KHR_mesh_primitive_visibility_hint",
                    });
                }
            }

            var notes = new JArray();
            if (cams.Any(c => Str(c["role"]) == "default_view"))
                notes.Add(new JObject
                {
                    ["text"] = "default_view is a SHOULD for automatic choice only",
                    ["specRef"] = "KHR_node_camera_hint:103",
                });
            if (expressions.Count > 0)
                notes.Add(new JObject
                {
                    ["text"] = "How expression results combine with other writers is left to the host",
                    ["specRef"] = "KHR_character_expression:264",
                });

            return new JObject
            {
                ["schema"] = Schema,
                ["specRevision"] = SemanticDebugStyle.SpecRevision,
                ["tool"] = "unity",
                ["file"] = new JObject(),
                ["designation"] = designation,
                ["extensions"] = new JObject { ["layer"] = "file", ["used"] = used.DeepClone(), ["required"] = required.DeepClone() },
                ["animations"] = new JObject
                {
                    ["layer"] = "file",
                    ["total"] = anims.Count,
                    ["expression"] = new JArray(exprAnims),
                    ["referencePose"] = new JArray(rpSet),
                    ["other"] = other,
                    ["otherNames"] = otherNames,
                },
                ["expressions"] = new JObject { ["layer"] = "file", ["count"] = expressions.Count, ["items"] = expressions },
                ["expressionMappings"] = new JObject { ["layer"] = "file", ["items"] = mappings },
                ["skeletonMappings"] = new JObject { ["layer"] = "file", ["items"] = skeletons },
                ["referencePoses"] = new JObject { ["layer"] = "file", ["items"] = refPoses },
                ["cameraHints"] = new JObject { ["layer"] = "file", ["items"] = cams },
                ["lookAtMarkers"] = new JObject { ["layer"] = "file", ["items"] = looks },
                ["nodeVisibilityHints"] = new JObject { ["layer"] = "file", ["items"] = nvh },
                ["primitiveVisibilityHints"] = new JObject { ["layer"] = "file", ["items"] = pvh },
                ["derived"] = new JArray(),
                ["policy"] = new JArray(),
                ["notes"] = notes,
                ["issues"] = issues,
            };
        }

        // T = max(last(s)) over the samplers the animation's channels reference (EX:135-153), from accessor max.
        private static JToken Duration(JObject gltf, JObject anim)
        {
            var samplers = Arr(anim["samplers"]);
            var accessors = Arr(gltf["accessors"]);
            JToken best = null;
            foreach (var ch in Arr(anim["channels"]))
            {
                var s = Obj(ch)["sampler"];
                if (!InRange(s, samplers.Count, out int si)) return JValue.CreateNull();
                var acc = Obj(samplers[si])["input"];
                if (!InRange(acc, accessors.Count, out int ai)) return JValue.CreateNull();
                if (!(Obj(accessors[ai])["max"] is JArray max) || max.Count == 0) return JValue.CreateNull();
                // Python compares mixed types with a TypeError; a non-number here gives no T.
                if (Num(max[0]) == null) return JValue.CreateNull();
                if (best == null || Num(max[0]) > Num(best)) best = max[0];
            }
            return best?.DeepClone() ?? JValue.CreateNull();
        }

        private void CountExtensions(JToken token)
        {
            if (token is JObject obj)
            {
                foreach (var property in obj.Properties())
                {
                    if (property.Name == "extensions" && property.Value is JObject exts)
                        foreach (var e in exts.Properties())
                            _extensionCounts[e.Name] = ExtensionObjectCount(e.Name) + 1;
                    CountExtensions(property.Value);
                }
            }
            else if (token is JArray array)
            {
                foreach (var item in array) CountExtensions(item);
            }
        }

        private void ReadTypedViews()
        {
            var s = _summary;
            Listed = (bool)s["designation"]["listed"];
            Required = (bool)s["designation"]["required"];
            LegacyObject = (bool)s["designation"]["legacyObject"];
            ExtensionsUsed = Strings(s["extensions"]["used"]);
            ExtensionsRequired = Strings(s["extensions"]["required"]);
            NodeCount = Arr(Root["nodes"]).Count;
            CameraCount = Arr(Root["cameras"]).Count;
            MappingSetCount = ((JArray)s["expressionMappings"]["items"]).Count;
            NodeVisibilityHintCount = ((JArray)s["nodeVisibilityHints"]["items"]).Count;
            PrimitiveVisibilityHintCount = ((JArray)s["primitiveVisibilityHints"]["items"]).Count;

            Issues = s["issues"].Select(i => new FileIssue
            {
                Code = Str(i["code"]), Severity = Str(i["severity"]), Pointer = Str(i["pointer"]),
                SpecRef = Str(i["specRef"]), Message = Str(i["message"]),
            }).ToList();

            var a = s["animations"];
            Animations = new AnimationFacts
            {
                Total = (int)a["total"],
                Expression = a["expression"].Select(Int).Where(x => x.HasValue).Select(x => x.Value).ToList(),
                ReferencePose = a["referencePose"].Select(x => (int)x).ToList(),
                Other = a["other"].Select(x => (int)x).ToList(),
                OtherNames = a["otherNames"].Select(Str).ToList(),
            };

            Expressions = s["expressions"]["items"].Select(e =>
            {
                var fact = new ExpressionFact
                {
                    Index = (int)e["index"], Name = Str(e["name"]), Animation = Int(e["animation"]),
                    Kinds = e["kinds"].Select(Str).ToList(), T = Num(e["specCalc"]["T"]), Pointer = Str(e["pointer"]),
                };
                foreach (var p in ((JObject)e["channels"]).Properties())
                    fact.ChannelCounts[p.Name] = p.Value is JArray list ? list.Count : 0;
                fact.Suppressions = e["suppressions"].Select(x => new SuppressionFact
                {
                    Target = Int(x["target"]), Type = Str(x["type"]), Amount = Num(x["amount"]), Threshold = Num(x["threshold"]),
                }).ToList();
                return fact;
            }).ToList();

            CameraHints = s["cameraHints"]["items"].Select(h => new CameraHintFact
            {
                Node = (int)h["node"], NodeName = Str(h["nodeName"]), Role = Str(h["role"]), Label = Str(h["label"]),
                DisplayName = Str(h["displayName"]), Projection = Str(h["projection"]), Pointer = Str(h["pointer"]),
                Camera = Int(h["camera"]), TargetNode = Int(h["targetNode"]), NodeCamera = Int(h["nodeCamera"]),
                CameraToken = Token(h["camera"]), TargetNodeToken = Token(h["targetNode"]),
            }).ToList();

            LookAtMarkers = s["lookAtMarkers"]["items"].Select(l => new LookAtFact
            {
                Node = (int)l["node"], NodeName = Str(l["nodeName"]), Hint = Str(l["hint"]), Pointer = Str(l["pointer"]),
            }).ToList();

            SkeletonSets = s["skeletonMappings"]["items"].Select(k => new SkeletonSetFact
            {
                Set = Str(k["set"]), Pointer = Str(k["pointer"]),
                Roles = k["roles"].Select(r => new RoleFact { Role = Str(r["role"]), Node = Int(r["node"]), NodeName = Str(r["nodeName"]) }).ToList(),
            }).ToList();
        }

        // ── JSON helpers (Python dict.get semantics) ──────────────────────

        private static JObject Obj(JToken t) => t as JObject ?? new JObject();
        private static JArray Arr(JToken t) => t as JArray ?? new JArray();
        private static bool IsInt(JToken t) => t != null && t.Type == JTokenType.Integer;
        private static bool Contains(JArray list, string value) =>
            list.Any(x => x.Type == JTokenType.String && (string)x == value);
        private static JToken Clone(JToken t) => t?.DeepClone() ?? JValue.CreateNull();
        /// <summary>RFC 6901 escaping of one JSON pointer reference token.</summary>
        private static string PointerToken(string token) => token.Replace("~", "~0").Replace("/", "~1");

        private static string Token(JToken t) =>
            t == null || t.Type == JTokenType.Null ? null : t.ToString(Formatting.None);
        private static string Str(JToken t) => t != null && t.Type == JTokenType.String ? (string)t : null;
        private static bool TryLong(JToken t, out long value)
        {
            value = 0;
            if (!IsInt(t)) return false;
            switch (((JValue)t).Value)
            {
                case long l: value = l; return true;
                case int i: value = i; return true;
                default: return false;
            }
        }

        private static bool InRange(JToken t, int count, out int index)
        {
            index = -1;
            if (!TryLong(t, out long value) || value < 0 || value >= count) return false;
            index = (int)value;
            return true;
        }

        private static int? Int(JToken t) =>
            TryLong(t, out long v) && v >= int.MinValue && v <= int.MaxValue ? (int?)(int)v : null;

        private static double? Num(JToken t)
        {
            if (t == null || (t.Type != JTokenType.Integer && t.Type != JTokenType.Float)) return null;
            try { return Convert.ToDouble(((JValue)t).Value, CultureInfo.InvariantCulture); }
            catch (Exception) { return null; }
        }
        private static List<string> Strings(JToken t) => Arr(t).Select(x => x.ToString()).ToList();

        private static JToken JoinRoles(JToken roles) =>
            new JValue(string.Join(",", Arr(roles).Select(r => r.ToString())));

        private static JToken FirstTruthy(params JToken[] candidates)
        {
            foreach (var c in candidates)
                if (Truthy(c)) return c;
            return candidates.Length > 0 ? candidates[candidates.Length - 1] : null;
        }

        private static bool Truthy(JToken t)
        {
            if (t == null) return false;
            switch (t.Type)
            {
                case JTokenType.Null:
                case JTokenType.Undefined: return false;
                case JTokenType.String: return ((string)t).Length > 0;
                case JTokenType.Boolean: return (bool)t;
                case JTokenType.Integer:
                case JTokenType.Float: return Num(t) != 0d;
                case JTokenType.Array: return ((JArray)t).Count > 0;
                case JTokenType.Object: return ((JObject)t).Count > 0;
                default: return true;
            }
        }
    }
}
