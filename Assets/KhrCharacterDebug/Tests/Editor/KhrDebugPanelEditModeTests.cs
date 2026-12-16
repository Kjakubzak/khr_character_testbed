using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityGLTF.KhrCharacter;
using KhrCharacterDebug;

namespace KhrCharacterDebug.Tests
{
    /// <summary>
    /// Builds the Debug panel and every view in Edit mode, without entering Play mode, so a hierarchy error (for
    /// example two layout groups on one object) fails here instead of on the first Tab.
    /// </summary>
    public class KhrDebugPanelEditModeTests
    {
        private const string Json =
            "{\"asset\":{\"version\":\"2.0\"}," +
            "\"extensionsUsed\":[\"KHR_character\",\"KHR_character_expression\",\"KHR_character_skeleton_mapping\",\"KHR_node_camera_hint\",\"KHR_node_lookat_target\"]," +
            "\"cameras\":[{\"type\":\"perspective\",\"perspective\":{\"yfov\":0.5,\"znear\":0.1}}]," +
            "\"nodes\":[{\"name\":\"root\"},{\"name\":\"cam\",\"extensions\":{\"KHR_node_camera_hint\":{\"role\":\"portrait\",\"camera\":0,\"targetNode\":0}}}," +
            "{\"name\":\"eye_target\",\"extensions\":{\"KHR_node_lookat_target\":{}}}]," +
            "\"animations\":[{\"name\":\"a\"},{\"name\":\"b\"}]," +
            "\"extensions\":{\"KHR_character_expression\":{\"expressions\":[{\"name\":\"aa\",\"animation\":0}," +
            "{\"name\":\"happy\",\"animation\":1,\"extensions\":{\"KHR_character_expression_suppression\":{\"suppressions\":[{\"target\":0}]}}}]}," +
            "\"KHR_character_skeleton_mapping\":{\"skeletalRigMappings\":{\"rig\":{\"hips\":{\"node\":0}}}}}}";

        private readonly List<Object> _created = new List<Object>();
        private HashSet<EventSystem> _eventSystemsBefore;

        [SetUp]
        public void SetUp() => _eventSystemsBefore = new HashSet<EventSystem>(KhrFind.All<EventSystem>(true));

        [TearDown]
        public void TearDown()
        {
            KhrDebugPanel.FailBuildForTests = false;
            foreach (var o in _created)
                if (o != null) Object.DestroyImmediate(o);
            _created.Clear();
            foreach (var panel in KhrFind.All<KhrDebugPanel>(true)) Object.DestroyImmediate(panel.gameObject);
            foreach (var es in KhrFind.All<EventSystem>(true))
                if (!_eventSystemsBefore.Contains(es)) Object.DestroyImmediate(es.gameObject);
            var lines = GameObject.Find(KhrDebugDraw.LineRootName);
            if (lines != null) Object.DestroyImmediate(lines);
        }

        private KhrCharacterSemanticDebug Owner()
        {
            var owner = new GameObject("Owner").AddComponent<KhrCharacterSemanticDebug>();
            _created.Add(owner.gameObject);
            return owner;
        }

        [Test]
        public void PanelAndEveryViewBuildInEditMode()
        {
            var owner = Owner();
            var subject = new GameObject("Subject");
            _created.Add(subject);
            subject.AddComponent<KhrCharacter>();
            subject.AddComponent<KhrSourceJson>().SetSourceJson(Json, "edit.gltf");

            var panel = KhrDebugPanel.Create(owner);
            Assert.IsNotNull(panel, "the panel must build");
            var tools = panel.transform.Find("Panel/Tools");
            Assert.IsNotNull(tools);
            Assert.IsNotNull(tools.GetComponent<GridLayoutGroup>(), "the toolbar is a grid");
            Assert.IsNull(tools.GetComponent<HorizontalLayoutGroup>());
            Assert.Greater(tools.childCount, 0, "one button per offered tool");

            panel.SelectSubject(subject);
            foreach (var tool in KhrDebugPanel.Views.Keys.ToList())
            {
                panel.SetOpen(tool, true);
                Assert.IsTrue(panel.IsOpen(tool), tool.ToString());
            }
            panel.Tick();
            foreach (var tool in KhrDebugPanel.Views.Keys.ToList()) panel.SetOpen(tool, false);
            Assert.AreEqual(1, KhrFind.All<KhrDebugPanel>(true).Length);
        }

        [Test]
        public void NoLayoutObjectCarriesTwoLayoutDrivers()
        {
            var owner = Owner();
            var panel = KhrDebugPanel.Create(owner);
            foreach (var t in panel.GetComponentsInChildren<RectTransform>(true))
                Assert.LessOrEqual(t.GetComponents<LayoutGroup>().Length, 1, t.name);
        }

        [Test]
        public void AFailedBuildLeavesNothingBehindAndLogsOnce()
        {
            KhrDebugPanel.FailBuildForTests = true;
            LogAssert.Expect(LogType.Exception, new Regex("Debug panel"));
            Assert.IsNull(KhrDebugPanel.Create(Owner()));
            Assert.IsNull(KhrDebugPanel.Create(Owner()));
            Assert.AreEqual(0, KhrFind.All<KhrDebugPanel>(true).Length);
            Assert.IsNull(GameObject.Find(KhrDebugPanel.CanvasName));
            Assert.IsNull(GameObject.Find(KhrDebugDraw.LineRootName));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
