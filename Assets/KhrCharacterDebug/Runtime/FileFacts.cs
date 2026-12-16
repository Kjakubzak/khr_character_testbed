using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// is a port of the reference summariser <c>docs/semantic-debug/x1_summary.py</c> and must equal its goldens; the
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
        public string Sha256 { get; }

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
        public int MappingSetCount { get; private set; }
        public int NodeVisibilityHintCount { get; private set; }
        public int PrimitiveVisibilityHintCount { get; private set; }

        /// <summary><c>asset.copyright</c>, the file's own credit line, or null.</summary>
        public string AssetCopyright => Str((Root["asset"] as JObject)?["copyright"]);

        private readonly JObject _summary;
        private readonly Dictionary<string, int> _extensionCounts = new Dictionary<string, int>(StringComparer.Ordinal);

        private FileFacts(JObject root, string fileName, string sha256)
        {
            Root = root;
            FileName = string.IsNullOrEmpty(fileName) ? null : Path.GetFileName(fileName);
            Sha256 = sha256;
            _summary = BuildSummary(root);
            CountExtensions(root);
            ReadTypedViews();
        }

        /// <summary>Facts for a JSON document, or null when it does not parse as a JSON object.</summary>
        public static FileFacts Parse(string json, string fileName = null, string sha256 = null)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                return JToken.Parse(json) is JObject root ? new FileFacts(root, fileName, sha256) : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>Facts for GLB or .gltf bytes, or null when they hold no glTF JSON (for example an LFS pointer).</summary>
        public static FileFacts FromGlb(byte[] bytes, string fileName)
        {
            string json = ExtractJson(bytes);
            if (json == null) return null;
            string sha;
            using (var hash = System.Security.Cryptography.SHA256.Create())
                sha = string.Concat(hash.ComputeHash(bytes).Select(b => b.ToString("x2")));
            return Parse(json, fileName, sha);
        }

        /// <summary>The JSON chunk of a binary glTF, the text of a JSON glTF, or null.</summary>
        public static string ExtractJson(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 2) return null;
            if (bytes.Length >= 20 && BitConverter.ToUInt32(bytes, 0) == 0x46546C67u)
            {
                int offset = 12;
                while (offset + 8 <= bytes.Length)
                {
                    uint length = BitConverter.ToUInt32(bytes, offset);
                    uint type = BitConverter.ToUInt32(bytes, offset + 4);
                    int start = offset + 8;
                    if (start + (long)length > bytes.Length) return null;
                    if (type == 0x4E4F534Au) return Encoding.UTF8.GetString(bytes, start, (int)length);
                    offset = start + (int)length;
                }
                return null;
            }
            string text = Encoding.UTF8.GetString(bytes).TrimStart('﻿', ' ', '\t', '\r', '\n');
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
            var exprAnims = new SortedSet<int>();
            var entries = Arr(Obj(ext[Expr])["expressions"]);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = Obj(entries[i]);
                var es = Obj(e["extensions"]);
                var a = e["animation"];
                JToken t = JValue.CreateNull();
                if (IsInt(a))
                {
                    int ai = (int)a;
                    exprAnims.Add(ai);
                    if (ai >= 0 && ai < anims.Count) t = Duration(gltf, Obj(anims[ai]));
                }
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
                var targets = new HashSet<int>();
                foreach (var c in Arr(anim["channels"]))
                {
                    var node = Obj(Obj(c)["target"])["node"];
                    if (IsInt(node)) targets.Add((int)node);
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
                    ["pointer"] = $"/extensions/KHR_character_expression_mapping/expressionSetMappings/{set.Name}",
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
                        ["nodeName"] = IsInt(n) && (int)n >= 0 && (int)n < nodes.Count
                            ? Obj(nodes[(int)n])["name"]?.DeepClone() ?? JValue.CreateNull()
                            : JValue.CreateNull(),
                    });
                }
                skeletons.Add(new JObject
                {
                    ["set"] = set.Name,
                    ["pointer"] = $"/extensions/KHR_character_skeleton_mapping/skeletalRigMappings/{set.Name}",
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
                        ["projection"] = IsInt(cam) && (int)cam >= 0 && (int)cam < cameras.Count
                            ? Clone(Obj(cameras[(int)cam])["type"])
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

        // T = max(last(s)) over the samplers the animation's channels reference (EX:132-152), from accessor max.
        private static JToken Duration(JObject gltf, JObject anim)
        {
            var samplers = Arr(anim["samplers"]);
            var accessors = Arr(gltf["accessors"]);
            JToken best = null;
            foreach (var ch in Arr(anim["channels"]))
            {
                var s = Obj(ch)["sampler"];
                if (!IsInt(s) || (int)s < 0 || (int)s >= samplers.Count) return JValue.CreateNull();
                var acc = Obj(samplers[(int)s])["input"];
                if (!IsInt(acc) || (int)acc < 0 || (int)acc >= accessors.Count) return JValue.CreateNull();
                if (!(Obj(accessors[(int)acc])["max"] is JArray max) || max.Count == 0) return JValue.CreateNull();
                if (best == null || (double)max[0] > (double)best) best = max[0];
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
                Expression = a["expression"].Select(x => (int)x).ToList(),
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
        private static string Str(JToken t) => t != null && t.Type == JTokenType.String ? (string)t : null;
        private static int? Int(JToken t) => IsInt(t) ? (int?)(int)t : null;
        private static double? Num(JToken t) =>
            t != null && (t.Type == JTokenType.Integer || t.Type == JTokenType.Float) ? (double?)(double)t : null;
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
                case JTokenType.Float: return (double)t != 0d;
                case JTokenType.Array: return ((JArray)t).Count > 0;
                case JTokenType.Object: return ((JObject)t).Count > 0;
                default: return true;
            }
        }
    }
}
