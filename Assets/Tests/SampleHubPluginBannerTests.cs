using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityGLTF;
using UnityGLTF.Plugins;
using UnityGLTF.KhrCharacter;
using KhrCharacterDebug;
using Samples.Shared;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// The Hub's plugin status: one neutral row while both KHR_character plugins are on, else one [!] UNITY row per
    /// plugin that is off or missing, worded "UnityGLTF settings: ..." because this app reads the setting.
    /// </summary>
    public class SampleHubPluginBannerTests
    {
        private const string Fix = " Fix: Assets > UnityGLTF > KHR Character > Enable Plugins.";

        private static void AssertRows(IReadOnlyList<(DebugClass? Class, string Text)> rows, params (DebugClass? Class, string Text)[] expected)
        {
            CollectionAssert.AreEqual(expected.Select(e => e.Text).ToArray(), rows.Select(r => r.Text).ToArray());
            CollectionAssert.AreEqual(expected.Select(e => e.Class).ToArray(), rows.Select(r => r.Class).ToArray());
        }

        [Test]
        public void BothPluginsOnIsOneNeutralRow()
        {
            AssertRows(SampleHubController.PluginRows(true, true, true), (null, "KHR_character plugins: on"));
        }

        [Test]
        public void ImportOffIsAUnityWarningRow()
        {
            AssertRows(SampleHubController.PluginRows(true, false, true), (DebugClass.Warning,
                "UnityGLTF settings: the KHR_character import plugin is off or missing. UnityGLTF builds no KHR_character components on import." + Fix));
        }

        [Test]
        public void ExportOffIsAUnityWarningRow()
        {
            AssertRows(SampleHubController.PluginRows(true, true, false), (DebugClass.Warning,
                "UnityGLTF settings: the KHR_character export plugin is off or missing. Export writes no KHR_character data." + Fix));
        }

        [Test]
        public void BothOffAreTwoRows()
        {
            AssertRows(SampleHubController.PluginRows(true, false, false),
                (DebugClass.Warning, SampleHubController.ImportOff), (DebugClass.Warning, SampleHubController.ExportOff));
        }

        [TestCase(false, false)]
        [TestCase(true, true)]
        public void NoSettingsIsOneRow(bool import, bool export)
        {
            AssertRows(SampleHubController.PluginRows(false, import, export), (DebugClass.Warning,
                "UnityGLTF settings: not found. This app cannot read the KHR_character plugin state."));
        }

        [Test]
        public void TheRowsNameTheSettingAndDoNotSayUnityGltfReportsIt()
        {
            var rows = SampleHubController.PluginRows(true, false, false).Concat(SampleHubController.PluginRows(false, false, false));
            foreach (var row in rows)
            {
                StringAssert.StartsWith("UnityGLTF settings: ", row.Text);
                StringAssert.DoesNotContain("says", row.Text);
            }
        }

        [Test]
        public void MissingSettingsReadAsNotFound()
        {
            Assert.AreEqual((false, false, false), SampleHubController.ReadPluginState(null));
        }

        private readonly List<(GLTFImportPlugin Plugin, bool Enabled)> _imports = new List<(GLTFImportPlugin, bool)>();
        private readonly List<(GLTFExportPlugin Plugin, bool Enabled)> _exports = new List<(GLTFExportPlugin, bool)>();
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void Restore()
        {
            foreach (var (plugin, enabled) in _imports) plugin.Enabled = enabled;
            foreach (var (plugin, enabled) in _exports) plugin.Enabled = enabled;
            _imports.Clear();
            _exports.Clear();
            foreach (var o in _created)
                if (o != null) Object.Destroy(o);
            _created.Clear();
        }

        [UnityTest]
        public IEnumerator TheHubShowsARowPerPluginThatIsOffOrMissing([Values(false, true)] bool importOn, [Values(false, true)] bool exportOn)
        {
            var settings = GLTFSettings.GetOrCreateSettings();
            Assert.IsNotNull(settings);
            foreach (var plugin in settings.ImportPlugins.Where(p => p is KhrCharacterImportPlugin))
            {
                _imports.Add((plugin, plugin.Enabled));
                plugin.Enabled = importOn;
            }
            foreach (var plugin in settings.ExportPlugins.Where(p => p is KhrCharacterExportPlugin))
            {
                _exports.Add((plugin, plugin.Enabled));
                plugin.Enabled = exportOn;
            }
            var state = SampleHubController.ReadPluginState(settings);
            Assert.AreEqual(importOn && _imports.Count > 0, state.ImportOn);
            Assert.AreEqual(exportOn && _exports.Count > 0, state.ExportOn);

            var hub = new GameObject("Hub").AddComponent<SampleHubController>();
            _created.Add(hub.gameObject);
            yield return null;
            _created.Add(hub.Ui.gameObject);
            var expected = SampleHubController.PluginRows(state.Found, state.ImportOn, state.ExportOn);
            CollectionAssert.AreEqual(expected.Select(r => r.Text).ToArray(), hub.PluginRowTexts.Select(t => t.text).ToArray());
            if (!importOn) CollectionAssert.Contains(hub.PluginRowTexts.Select(t => t.text).ToArray(), SampleHubController.ImportOff);
            if (!exportOn) CollectionAssert.Contains(hub.PluginRowTexts.Select(t => t.text).ToArray(), SampleHubController.ExportOff);

            for (int i = 0; i < expected.Count; i++)
            {
                var text = hub.PluginRowTexts[i];
                var chip = text.transform.parent.Find("Chip");
                if (expected[i].Class == DebugClass.Warning)
                {
                    Assert.IsNotNull(chip, "word first: the row starts with its chip");
                    Assert.AreEqual(SemanticDebugStyle.BadgeText(DebugClass.Warning), chip.GetComponentInChildren<Text>(true).text);
                    Assert.AreEqual(SemanticDebugStyle.TextColor(DebugClass.Warning), text.color);
                }
                else
                {
                    Assert.IsNull(chip, "the all-on row is neutral");
                    Assert.AreEqual(DemoUiBuilder.PlainLabelColor, text.color, "no green");
                }
            }
        }
    }
}
