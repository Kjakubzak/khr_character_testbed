using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using KhrCharacterDebug;
using NUnit.Framework;
using Samples.Shared;
using Samples.Shared.SemanticDebug;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityGLTF.KhrCharacter;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// Captures every hub scene with Debug mode on, as a user sees it: the panel as it opens, then each offered tool
    /// open on its own with its overlay. Writes PNGs, an index and each scene's error log to
    /// <c>Logs/debug-screenshots/&lt;Unity version&gt;/</c>. ScreenCapture reads the Game view, so this needs a windowed
    /// editor; batch-mode runs skip it.
    /// </summary>
    [Category("Graphics")]
    [Category("DebugScreenshots")]
    public class SemanticDebugScreenshotTests
    {
        private const float CharacterTimeout = 90f;
        private const float PanelTimeout = 15f;
        private const float SettleSeconds = 1.5f;

        public static string[] SceneNames()
        {
            var names = new List<string> { "SampleHub" };
            foreach (var d in DemoCatalog.All)
                if (!names.Contains(d.SceneName)) names.Add(d.SceneName);
            return names.ToArray();
        }

        private static string OutputDir =>
            Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", "debug-screenshots", Application.unityVersion);

        private readonly List<string> _log = new List<string>();
        private int _exceptions;

        private void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning) return;
            if (type == LogType.Exception) _exceptions++;
            _log.Add($"[{type}] {message}\n{stack}");
        }

        [SetUp]
        public void SetUp()
        {
            _log.Clear();
            _exceptions = 0;
            Application.logMessageReceived += OnLog;
            // Unrelated import errors must not abort the capture; exceptions are asserted at the end instead.
            LogAssert.ignoreFailingMessages = true;
            // The screenshot set is compared at one UI size.
            UiScale.Value = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= OnLog;
            LogAssert.ignoreFailingMessages = false;
            SemanticDebugMode.Enabled = false;
            CharacterPicker.Selected = null;
        }

        [UnityTest]
        public IEnumerator CaptureScene([ValueSource(nameof(SceneNames))] string sceneName)
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Screenshots need a windowed editor with a Game view; run without -batchmode.");

            Directory.CreateDirectory(OutputDir);
            CharacterLoader.ForceSyntheticForTests = false;
            CharacterPicker.Selected = null;
            SemanticDebugMode.Enabled = true;

            // The hub's own call. LoadSceneAsync unloads unused assets after the scene has started, which destroys
            // meshes and materials UnityGLTF has made but not yet attached while a character is importing.
            SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
            yield return null;
            var scene = SceneManager.GetSceneByName(sceneName);
            Assert.IsTrue(scene.IsValid() && scene.isLoaded, $"'{sceneName}' should load.");

            float deadline = Time.realtimeSinceStartup + CharacterTimeout;
            while (Time.realtimeSinceStartup < deadline && !HasCharacter(scene)) yield return null;
            bool character = HasCharacter(scene);

            SemanticDebugHost host = null;
            deadline = Time.realtimeSinceStartup + PanelTimeout;
            while (Time.realtimeSinceStartup < deadline)
            {
                host = FindHost(scene);
                if (host != null && (!SceneToolTable.HasPanel(sceneName) || host.Panel != null)) break;
                yield return null;
            }
            yield return Settle();

            var shots = new List<string>();
            yield return Capture(sceneName, "00-open", shots);

            var panel = host != null ? host.Panel : null;
            if (SceneToolTable.HasPanel(sceneName))
            {
                Assert.IsNotNull(panel, $"'{sceneName}': the Debug panel should open when Debug mode is on.");
                int n = 1;
                for (var tool = DebugTool.ExpressionTable; tool <= DebugTool.Writers; tool++)
                {
                    if (!SceneToolTable.IsOffered(sceneName, tool)) continue;
                    ShowOnly(panel, tool);
                    yield return Settle();
                    yield return Capture(sceneName, $"{n++:00}-{tool}", shots);
                }
            }

            WriteSceneLog(sceneName, character, shots);
            Assert.AreEqual(0, _exceptions,
                $"'{sceneName}' logged {_exceptions} exception(s); see {sceneName}.log.txt in {OutputDir}.");
        }

        // The card stays open (as it does for a user); every other tool is closed and only the tool's own overlay is
        // on. The overlays are set outright: SetOpen turns an overlay on only when the tool was closed, and a scene's
        // primary tool starts open.
        private static void ShowOnly(KhrDebugPanel panel, DebugTool tool)
        {
            for (var t = DebugTool.ExpressionTable; t <= DebugTool.Writers; t++)
                if (t != tool) panel.SetOpen(t, false);
            panel.SetOpen(DebugTool.Provenance, true);
            panel.SetOpen(tool, true);
            var owner = panel.Owner;
            if (owner != null)
            {
                owner.ShowFrusta = tool == DebugTool.CameraHints;
                owner.ShowGaze = tool == DebugTool.Gaze;
                owner.ShowRoles = tool == DebugTool.SkeletonRoles;
            }
        }

        private static IEnumerator Settle()
        {
            float until = Time.realtimeSinceStartup + SettleSeconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        private static IEnumerator Capture(string sceneName, string shot, List<string> shots)
        {
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                string file = $"{sceneName}__{shot}.png";
                File.WriteAllBytes(Path.Combine(OutputDir, file), texture.EncodeToPNG());
                shots.Add($"{sceneName}\t{shot}\t{file}\t{texture.width}x{texture.height}");
            }
            finally
            {
                Object.Destroy(texture);
            }
        }

        private void WriteSceneLog(string sceneName, bool character, List<string> shots)
        {
            File.AppendAllLines(Path.Combine(OutputDir, "index.tsv"), shots);
            var text = new StringBuilder();
            text.AppendLine($"scene={sceneName} character={(character ? "loaded" : "none within " + CharacterTimeout + "s")} " +
                            $"errors+exceptions={_log.Count} exceptions={_exceptions}");
            foreach (var entry in _log) text.AppendLine(entry);
            File.WriteAllText(Path.Combine(OutputDir, sceneName + ".log.txt"), text.ToString());
        }

        private static bool HasCharacter(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponentInChildren<KhrCharacter>(true) != null) return true;
            return false;
        }

        private static SemanticDebugHost FindHost(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var host = root.GetComponent<SemanticDebugHost>();
                if (host != null) return host;
            }
            return null;
        }
    }
}
