using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace KhrCharacterDebug
{
    public enum CameraAuditKind { NoCamera, NodeCameraOnly, OwnNodeCamera, Bound, NotBound, Invalid }

    public sealed class CameraAudit
    {
        public CameraAuditKind Kind;
        public DebugClass Class;
        public string Text;
    }

    /// <summary>
    /// U-D4's one-line projection audit per camera hint. The projection comes only from the hint's own <c>camera</c>
    /// (CAM:60); whether UnityGLTF bound it is a tool fact, and keeping the app's own lens is the app's choice.
    /// </summary>
    public static class CameraHintAudit
    {
        public static CameraAudit Classify(int? hintCamera, int? nodeCamera, bool projectionBound)
        {
            if (!hintCamera.HasValue && !nodeCamera.HasValue)
                return new CameraAudit { Kind = CameraAuditKind.NoCamera, Class = DebugClass.Absent,
                    Text = "file has no camera: the hint gives no projection (CAM:60)" };
            if (!hintCamera.HasValue)
                return new CameraAudit { Kind = CameraAuditKind.NodeCameraOnly, Class = DebugClass.File,
                    Text = $"no camera in the hint. node.camera {nodeCamera.Value} gives no projection (CAM:60). Camera {nodeCamera.Value} is ordinary core content" };
            if (hintCamera == nodeCamera)
                return new CameraAudit { Kind = CameraAuditKind.OwnNodeCamera, Class = DebugClass.File,
                    Text = $"hint camera = this node's own node.camera {hintCamera.Value}: valid, projection only (CAM:62,64)" +
                           (projectionBound ? ". Bound by UnityGLTF" : ". Not bound by the importer") };
            return projectionBound
                ? new CameraAudit { Kind = CameraAuditKind.Bound, Class = DebugClass.Derived,
                    Text = $"file camera {hintCamera.Value}, bound by UnityGLTF" }
                : new CameraAudit { Kind = CameraAuditKind.NotBound, Class = DebugClass.Warning,
                    Text = $"file camera {hintCamera.Value}, not bound by the importer (no node instantiates it)" };
        }

        /// <summary>The hint's own index MUSTs: <c>camera</c> (CAM:60) and <c>targetNode</c> (CAM:68).</summary>
        public static List<CameraAudit> SpecChecks(CameraHintFact hint, int cameraCount, int nodeCount)
        {
            var rows = new List<CameraAudit>();
            if (hint == null) return rows;
            if (hint.CameraToken != null && !ValidIndex(hint.Camera, cameraCount))
                rows.Add(Violation($"hint camera {hint.CameraToken} is not a valid index into cameras ({cameraCount}) (CAM:60)"));
            if (hint.TargetNodeToken != null && !ValidIndex(hint.TargetNode, nodeCount))
                rows.Add(Violation($"targetNode {hint.TargetNodeToken} is not a valid index into nodes ({nodeCount}). No subject point (CAM:68)"));
            else if (hint.TargetNodeToken != null && hint.TargetNode == hint.Node)
                rows.Add(Violation($"targetNode {hint.TargetNode} is the hint's own node. No subject point (CAM:68)"));
            return rows;
        }

        public static bool ValidIndex(int? index, int count) => index.HasValue && index.Value >= 0 && index.Value < count;

        private static CameraAudit Violation(string text) =>
            new CameraAudit { Kind = CameraAuditKind.Invalid, Class = DebugClass.Violation, Text = text };

        /// <summary>
        /// The POLICY row about Main Camera's lens: the file camera this app applied (index first, then its name),
        /// or none.
        /// </summary>
        public static CameraAudit SampleProjection(int? appliedCamera, string cameraName = null) => new CameraAudit
        {
            Kind = CameraAuditKind.Bound,
            Class = DebugClass.Policy,
            Text = appliedCamera.HasValue
                ? $"Main Camera uses the file lens of camera {appliedCamera.Value}" +
                  (string.IsNullOrEmpty(cameraName) ? string.Empty : $" ({cameraName})") +
                  ". This app applied it. The spec allows this adaptation (CAM:123-132)."
                : "Main Camera: this app kept its own projection",
        };

        public static string UseLensLabel(int camera) => $"Use the file lens of camera {camera} on Main Camera (app action)";

        public const string RestoreLensLabel = "Restore lens (app action)";

        /// <summary>The file camera's <c>name</c>, or null when it has none.</summary>
        public static string CameraName(FileFacts file, int index)
        {
            if (file == null || !(file.Root["cameras"] is JArray cameras) || index < 0 || index >= cameras.Count) return null;
            string name = cameras[index] is JObject camera && camera["name"]?.Type == JTokenType.String ? (string)camera["name"] : null;
            return string.IsNullOrEmpty(name) ? null : name;
        }

        /// <summary>The file camera's lens in words, e.g. <c>perspective, yfov 27.0°</c>.</summary>
        public static string Lens(CameraFact camera)
        {
            if (camera == null) return "no camera";
            if (camera.Type == "orthographic")
                return "orthographic, ymag " + (camera.Ymag ?? 0).ToString("0.000", CultureInfo.InvariantCulture);
            if (camera.Type == "perspective")
                return "perspective, yfov " + ((camera.Yfov ?? 0) * 180.0 / Math.PI).ToString("0.0", CultureInfo.InvariantCulture) + "°";
            return camera.Type ?? "camera of unknown type";
        }
    }

    /// <summary>Spec display names: they come from the file, never from runtime object names.</summary>
    public static class DisplayNames
    {
        /// <summary>Camera hint label, else node name, else role (CAM:119).</summary>
        public static string CameraHint(string label, string nodeName, string role) => First(label, nodeName, role);

        /// <summary>Node visibility hint label, else node name, else the roles (NVH:89).</summary>
        public static string NodeVisibility(string label, string nodeName, IEnumerable<string> roles) =>
            First(label, nodeName, roles == null ? null : string.Join(",", roles));

        /// <summary>Primitive visibility hint label, else the roles (PVH:78).</summary>
        public static string PrimitiveVisibility(string label, IEnumerable<string> roles) =>
            First(label, roles == null ? null : string.Join(",", roles));

        private static string First(params string[] candidates)
        {
            foreach (var c in candidates)
                if (!string.IsNullOrEmpty(c)) return c;
            return candidates.Length > 0 ? candidates[candidates.Length - 1] : null;
        }
    }

    public static class FrustumMath
    {
        /// <summary>
        /// Whether a camera is the one the Game view shows: no other enabled screen camera that covers the whole
        /// screen and clears it draws after it (higher depth). Its own frustum would only outline the screen, so it is
        /// not drawn. A viewport is in normalised screen coordinates.
        /// </summary>
        public static bool IsViewCamera(float depth, IEnumerable<(float Depth, Rect Viewport, bool ClearsScreen)> otherScreenCameras)
        {
            foreach (var (otherDepth, viewport, clears) in otherScreenCameras)
            {
                bool full = viewport.xMin <= 0f && viewport.yMin <= 0f && viewport.xMax >= 1f && viewport.yMax >= 1f;
                if (otherDepth > depth && full && clears) return false;
            }
            return true;
        }

        /// <summary>
        /// The four corners of a camera's view at <paramref name="distance"/> along <paramref name="forward"/>:
        /// perspective from the vertical field of view and aspect, orthographic from the half extents ymag and xmag.
        /// </summary>
        public static Vector3[] Corners(Vector3 origin, Vector3 forward, Vector3 up, bool orthographic,
            double yfov, double ymag, double xmag, float aspect, float distance)
        {
            forward = forward.normalized;
            var right = Vector3.Cross(up, forward).normalized;
            up = Vector3.Cross(forward, right).normalized;
            float halfH, halfW;
            if (orthographic)
            {
                halfH = (float)ymag;
                halfW = xmag > 0 ? (float)xmag : halfH * aspect;
            }
            else
            {
                halfH = (float)Math.Tan(yfov * 0.5) * distance;
                halfW = halfH * aspect;
            }
            var center = origin + forward * distance;
            return new[]
            {
                center - right * halfW - up * halfH,
                center + right * halfW - up * halfH,
                center + right * halfW + up * halfH,
                center - right * halfW + up * halfH,
            };
        }
    }

    public struct GazeOutputs
    {
        public float LookLeft, LookRight, LookUp, LookDown;
    }

    public sealed class GazeWire
    {
        public string Name;
        public int Index = -1;
        public string Text;
    }

    /// <summary>
    /// The UnityGLTF <c>GazeSolver</c> adapter's maths, recomputed because it keeps yaw and pitch as locals: the
    /// direction to the target in the gaze frame gives yaw (+ right) and pitch (+ up), and each look output saturates
    /// at 90° times the weight. This is a Unity adapter configured by the app, not something the spec defines.
    /// </summary>
    public static class GazeMath
    {
        public static (float Yaw, float Pitch) YawPitch(Vector3 localDirection)
        {
            var d = localDirection.normalized;
            return (Mathf.Atan2(d.x, d.z), Mathf.Atan2(d.y, Mathf.Sqrt(d.x * d.x + d.z * d.z)));
        }

        /// <summary>
        /// True when the gaze frame's +Z and +Y lie within about 25° of the character's forward and up. glTF bone axes
        /// are free, so a head bone used as the frame can measure "straight ahead" as a large yaw or pitch.
        /// </summary>
        public static bool FrameIsLevel(Quaternion frame, Quaternion character) =>
            Vector3.Dot(frame * Vector3.forward, character * Vector3.forward) >= 0.9f &&
            Vector3.Dot(frame * Vector3.up, character * Vector3.up) >= 0.9f;

        public static GazeOutputs Outputs(float yaw, float pitch, float weight)
        {
            const float half = Mathf.PI * 0.5f;
            return new GazeOutputs
            {
                LookRight = Mathf.Clamp01(Mathf.Max(yaw, 0f) / half) * weight,
                LookLeft = Mathf.Clamp01(Mathf.Max(-yaw, 0f) / half) * weight,
                LookUp = Mathf.Clamp01(Mathf.Max(pitch, 0f) / half) * weight,
                LookDown = Mathf.Clamp01(Mathf.Max(-pitch, 0f) / half) * weight,
            };
        }

        /// <summary>Each adapter output name and the expression index it reaches; a miss is silent at runtime, so it is shown.</summary>
        public static List<GazeWire> Wiring(IEnumerable<string> adapterNames, IList<string> expressionNames)
        {
            var rows = new List<GazeWire>();
            foreach (var name in adapterNames)
            {
                int index = expressionNames == null || string.IsNullOrEmpty(name) ? -1 : expressionNames.IndexOf(name);
                rows.Add(new GazeWire { Name = name, Index = index, Text = index >= 0 ? $"{name} -> [{index}]" : $"{name} -> unresolved" });
            }
            return rows;
        }
    }
}
