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
            UiScale.ResetForPlaySession();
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

#if KHR_DEBUG_ANIMATION_RIGGING
        [Test]
        public void WritersNameTheBonesEachRigConstraintWrites()
        {
            var subject = new GameObject("Subject");
            _created.Add(subject);
            var head = new GameObject("Head").transform;
            head.SetParent(subject.transform, false);
            var arm = new GameObject("UpperArm").transform;
            arm.SetParent(subject.transform, false);
            var forearm = new GameObject("Forearm").transform;
            forearm.SetParent(arm, false);
            var hand = new GameObject("Hand").transform;
            hand.SetParent(forearm, false);
            var target = new GameObject("Target").transform;
            target.SetParent(subject.transform, false);

            var builder = subject.AddComponent<UnityEngine.Animations.Rigging.RigBuilder>();
            var rigGo = new GameObject("Rig");
            rigGo.transform.SetParent(subject.transform, false);
            var rig = rigGo.AddComponent<UnityEngine.Animations.Rigging.Rig>();

            var aimGo = new GameObject("HeadAim");
            aimGo.transform.SetParent(rigGo.transform, false);
            var aim = aimGo.AddComponent<UnityEngine.Animations.Rigging.MultiAimConstraint>();
            var aimData = aim.data;
            aimData.constrainedObject = head;
            aim.data = aimData;

            var ikGo = new GameObject("ArmIK");
            ikGo.transform.SetParent(rigGo.transform, false);
            var ik = ikGo.AddComponent<UnityEngine.Animations.Rigging.TwoBoneIKConstraint>();
            var ikData = ik.data;
            ikData.root = arm;
            ikData.mid = forearm;
            ikData.tip = hand;
            ikData.target = target;
            ik.data = ikData;

            builder.layers.Add(new UnityEngine.Animations.Rigging.RigLayer(rig, true));

            var rows = WritersView.Read(subject).RigConstraints;
            Assert.AreEqual(2, rows.Count);
            Assert.IsTrue(rows.Any(r => r.StartsWith("Animation Rigging: MultiAimConstraint writes \"Head\"")), string.Join("\n", rows));
            Assert.IsTrue(rows.Any(r => r.StartsWith("Animation Rigging: TwoBoneIKConstraint writes \"Hand\"")), string.Join("\n", rows));
            Assert.IsTrue(rows.All(r => r.EndsWith("added by this app")));
        }
#endif

        [Test]
        public void WithoutASubjectEveryOpenToolSaysSo()
        {
            var owner = Owner();
            owner.NoSubjectHint = "click Load character";
            owner.SetAvailability(DebugTool.SkeletonRoles, ToolAvailability.OnByDefault);
            var panel = KhrDebugPanel.Create(owner);
            Assert.IsNotNull(panel);
            if (panel.Subject != null) Assert.Ignore("The open scene already has a subject.");
            panel.SetOpen(DebugTool.Writers, true);
            var texts = panel.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList();
            Assert.IsTrue(texts.Contains("No subject"), "the card says why");
            Assert.IsTrue(texts.Contains("Skeleton roles") && texts.Contains("Writers and auto-play"), "each open tool keeps its section");
            Assert.AreEqual(2, texts.Count(t => t == "No subject loaded: click Load character"),
                "one n/a line per open tool, with the host's hint, not a blank section");
        }

        [Test]
        public void WithoutASubjectTheCardComesBackWhenReopened()
        {
            var panel = KhrDebugPanel.Create(Owner());
            Assert.IsNotNull(panel);
            if (panel.Subject != null) Assert.Ignore("The open scene already has a subject.");
            panel.SetOpen(DebugTool.Provenance, false);
            Assert.IsFalse(Texts(panel).Contains("No subject"));
            panel.SetOpen(DebugTool.Provenance, true);
            Assert.AreEqual(1, Texts(panel).Count(t => t == "No subject"), "D1 off and on again rebuilds the card");
        }

        private static List<string> Texts(KhrDebugPanel panel) =>
            panel.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList();

        [Test]
        public void TheTailPaddingTakesNoSpaceUntilItIsNeeded()
        {
            var panel = KhrDebugPanel.Create(Owner());
            Assert.IsNotNull(panel);
            var pad = panel.GetComponentsInChildren<LayoutElement>(true).Single(e => e.name == "TailPad");
            Assert.IsTrue(pad.ignoreLayout, "a zero padding adds no layout spacing either");
            Assert.AreEqual(0f, pad.minHeight);
        }

        [Test]
        public void SubjectPickerTextIsNotTruncatedAway()
        {
            var panel = KhrDebugPanel.Create(Owner());
            Assert.IsNotNull(panel);
            var picker = panel.GetComponentsInChildren<Dropdown>(true).Single(d => d.name == "SubjectPicker");
            Assert.AreEqual(VerticalWrapMode.Overflow, picker.captionText.verticalOverflow,
                "a truncated caption in the 24 px row draws nothing");
            Assert.AreEqual("(no subject yet)", picker.captionText.text);
        }

        [Test]
        public void TheSubjectCaptionIsClippedBeforeTheArrow()
        {
            var panel = KhrDebugPanel.Create(Owner());
            Assert.IsNotNull(panel);
            var picker = panel.GetComponentsInChildren<Dropdown>(true).Single(d => d.name == "SubjectPicker");
            var clip = picker.captionText.transform.parent;
            Assert.IsNotNull(clip.GetComponent<RectMask2D>(), "the caption sits in a clipping rect");
            Assert.AreEqual(picker.transform, clip.parent);
            var arrow = (RectTransform)picker.transform.Find("Arrow");
            var clipCorners = new Vector3[4];
            var arrowCorners = new Vector3[4];
            ((RectTransform)clip).GetWorldCorners(clipCorners);
            arrow.GetWorldCorners(arrowCorners);
            Assert.LessOrEqual(clipCorners[2].x, arrowCorners[0].x, "the clip ends before the arrow starts");
        }

        [Test]
        public void TheSharedDropdownStyleLeavesTheCaptionInPlace()
        {
            var go = DefaultControls.CreateDropdown(new DefaultControls.Resources());
            _created.Add(go);
            var dropdown = go.GetComponent<Dropdown>();
            KhrDebugTheme.StyleDropdown(dropdown);
            Assert.AreEqual(go.transform, dropdown.captionText.transform.parent, "clipping is the caller's choice, with ClipCaption");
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

        private GameObject Subject(string json = Json)
        {
            var subject = new GameObject("Subject");
            _created.Add(subject);
            subject.AddComponent<KhrCharacter>();
            subject.AddComponent<KhrSourceJson>().SetSourceJson(json, "edit.gltf");
            return subject;
        }

        private KhrDebugPanel OpenEverything(out GameObject subject)
        {
            var panel = KhrDebugPanel.Create(Owner());
            subject = Subject();
            panel.SelectSubject(subject);
            foreach (var tool in KhrDebugPanel.Views.Keys.ToList()) panel.SetOpen(tool, true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel.PanelRect);
            return panel;
        }

        [Test]
        public void NoLayoutObjectCarriesTwoLayoutDrivers()
        {
            var panel = OpenEverything(out _);
            foreach (var t in panel.GetComponentsInChildren<RectTransform>(true))
                Assert.LessOrEqual(t.GetComponents<LayoutGroup>().Length, 1, t.name);
        }

        [Test]
        public void ChipsKeepTheirTextWidthBesideALongLabel()
        {
            var canvas = new GameObject("Canvas", typeof(Canvas));
            _created.Add(canvas);
            var column = KhrDebugPanel.Column(canvas.transform, "Column", 2f);
            column.sizeDelta = new Vector2(428f, 400f);
            var text = KhrDebugView.ClassRow(column, DebugClass.Violation, new string('x', 120));
            var row = (RectTransform)text.transform.parent;
            LayoutRebuilder.ForceRebuildLayoutImmediate(column);
            var chip = (RectTransform)row.Cast<Transform>().First(t => t.name == "Chip");
            var chipText = chip.GetComponentInChildren<Text>();
            Assert.GreaterOrEqual(chip.rect.width, chipText.preferredWidth, "the chip is never squeezed below its text");
            Assert.LessOrEqual(((RectTransform)text.transform).rect.width + chip.rect.width, 428f + 0.5f, "the label takes the rest of the row");
        }

        [Test]
        public void ExpressionRowContentFitsTheRowHeight()
        {
            var panel = KhrDebugPanel.Create(Owner());
            panel.SelectSubject(Subject());
            panel.SetOpen(DebugTool.ExpressionTable, true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel.PanelRect);
            var rows = panel.GetComponentsInChildren<RectTransform>().Where(t => t.name == "ExprRow").ToList();
            Assert.IsNotEmpty(rows);
            foreach (var row in rows)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(row);
                Assert.LessOrEqual(LayoutUtility.GetPreferredHeight(row), row.rect.height + 0.5f, "row content must fit the fixed row height");
            }
        }

        [TestCase(220f)]
        [TestCase(480f)]
        public void ToolbarFitsThePanelWidth(float width)
        {
            var panel = KhrDebugPanel.Create(Owner());
            panel.PanelRect.sizeDelta = new Vector2(width, 640f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel.PanelRect);
            var tools = (RectTransform)panel.transform.Find("Panel/Tools");
            Assert.LessOrEqual(tools.rect.width, width);
            var corners = new Vector3[4];
            foreach (RectTransform button in tools)
            {
                button.GetWorldCorners(corners);
                Vector2 min = tools.InverseTransformPoint(corners[0]), max = tools.InverseTransformPoint(corners[2]);
                Assert.GreaterOrEqual(min.x, tools.rect.xMin - 0.5f, button.name);
                Assert.LessOrEqual(max.x, tools.rect.xMax + 0.5f, button.name);
            }
        }

        // Overlay canvases follow the game view, so the tests turn the canvas into a fixed-size screen.
        private static void AsScreen(RectTransform child, Vector2 size)
        {
            var canvas = child.GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)canvas.transform;
            rt.pivot = Vector2.zero;
            rt.position = Vector3.zero;
            rt.localScale = Vector3.one;
            rt.sizeDelta = size;
        }

        // Measured from the screen's top-left, as in a screenshot.
        private static Rect ScreenRect(RectTransform rt, float screenHeight)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return new Rect(c[0].x, screenHeight - c[1].y, c[2].x - c[0].x, c[1].y - c[0].y);
        }

        private static void AssertRect(Rect expected, Rect actual)
        {
            Assert.AreEqual(expected.x, actual.x, 0.01f, $"x of {actual}");
            Assert.AreEqual(expected.y, actual.y, 0.01f, $"y of {actual}");
            Assert.AreEqual(expected.width, actual.width, 0.01f, $"width of {actual}");
            Assert.AreEqual(expected.height, actual.height, 0.01f, $"height of {actual}");
        }

        [TestCase(1920f, 1080f)]
        [TestCase(1588f, 1304f)]
        public void ByDefaultThePanelFillsTheRightColumn(float width, float height)
        {
            var panel = KhrDebugPanel.Create(Owner());
            AsScreen(panel.PanelRect, new Vector2(width, height));
            AssertRect(new Rect(width - 490f, 10f, 480f, height - 20f), ScreenRect(panel.PanelRect, height));
        }

        [Test]
        public void DockRightLeavesItsInsetsFree()
        {
            var panel = KhrDebugPanel.Create(Owner());
            AsScreen(panel.PanelRect, new Vector2(1920f, 1080f));
            panel.DockRight(490f, 10f, 30f);
            AssertRect(new Rect(1410f, 490f, 480f, 580f), ScreenRect(panel.PanelRect, 1080f));
        }

        // The sample host's solver columns: 26% of the width, 480 to 520 px.
        [TestCase(1920f, 1080f, 1411f, 499f)]
        [TestCase(1588f, 1304f, 1098f, 480f)]
        public void DockRectPutsThePanelInTheHostsColumn(float width, float height, float x, float columnWidth)
        {
            var panel = KhrDebugPanel.Create(Owner());
            AsScreen(panel.PanelRect, new Vector2(width, height));
            var column = new Rect(x, 10f, columnWidth, height - 20f);
            panel.DockRect(column);
            AssertRect(column, ScreenRect(panel.PanelRect, height));
        }

        [Test]
        public void ResizingARectDockedPanelGrowsTowardTheFreeCentre()
        {
            var panel = KhrDebugPanel.Create(Owner());
            AsScreen(panel.PanelRect, new Vector2(1920f, 1080f));
            panel.DockRect(new Rect(1411f, 10f, 499f, 1060f));
            var grip = panel.PanelRect.Find("ResizeGrip").GetComponent<KhrPanelDrag>();
            grip.OnDrag(new PointerEventData(null) { delta = new Vector2(-40f, 40f) });
            AssertRect(new Rect(1371f, 10f, 539f, 1020f), ScreenRect(panel.PanelRect, 1080f));
        }

        [Test]
        public void ThePanelShellHasA32PxTitleBarWithA16PxBoldTitleAndNoDot()
        {
            var panel = KhrDebugPanel.Create(Owner());
            var title = panel.PanelRect.Find("TitleBar");
            Assert.IsNotNull(title);
            Assert.AreEqual(KhrDebugTheme.TitleBarHeight, title.GetComponent<LayoutElement>().minHeight);
            Assert.AreEqual(32f, KhrDebugTheme.TitleBarHeight);
            Assert.IsNull(title.Find("Dot"), "no blue dot: blue means FILE");
            var text = title.GetComponentsInChildren<Text>(true).First();
            Assert.AreEqual(16, text.fontSize);
            Assert.AreEqual(FontStyle.Bold, text.fontStyle);
            var actions = title.GetComponentsInChildren<Text>(true).Skip(1).ToList();
            Assert.IsTrue(actions.All(t => t.fontSize == 12), "title bar actions are 12 px");
            var padding = panel.PanelRect.GetComponent<VerticalLayoutGroup>().padding;
            Assert.AreEqual(new[] { 10, 10, 8, 8 }, new[] { padding.left, padding.right, padding.top, padding.bottom });
        }

        private static bool InChip(Transform t) => t.parent != null && t.parent.name == "Chip";

        [Test]
        public void NoPanelTextIsUnder12PxExceptChipWords()
        {
            var panel = OpenEverything(out _);
            foreach (var text in panel.GetComponentsInChildren<Text>(true))
            {
                if (InChip(text.transform)) Assert.AreEqual(KhrDebugTheme.ChipFontSize, text.fontSize, "chip words are 11 px");
                else Assert.GreaterOrEqual(text.fontSize, 12, $"\"{text.text}\" ({text.name})");
            }
        }

        [Test]
        public void OnlySpecCalcAndAbsentRowsAreItalic()
        {
            var panel = OpenEverything(out _);
            var allowed = new[] { SemanticDebugStyle.TextColor(DebugClass.SpecCalc), SemanticDebugStyle.TextColor(DebugClass.Absent) };
            foreach (var text in panel.GetComponentsInChildren<Text>(true))
            {
                if (InChip(text.transform)) continue;
                bool italic = text.fontStyle == FontStyle.Italic || text.fontStyle == FontStyle.BoldAndItalic;
                if (italic) CollectionAssert.Contains(allowed, text.color, $"\"{text.text}\" is italic but not SPEC-CALC or n/a");
            }
        }

        [Test]
        public void ASpecViolationRowHasPrimaryTextARuleAndItsChip()
        {
            var text = KhrDebugView.ClassRow(Root(), DebugClass.Violation, "hint camera 4 is not a valid index (CAM:60)");
            var row = text.transform.parent;
            Assert.AreEqual(KhrDebugTheme.TextPrimary, text.color, "#D55E00 text is 4.17:1 on the card");
            var rule = (RectTransform)row.Find("Rule");
            Assert.IsNotNull(rule);
            Assert.AreEqual(SemanticDebugStyle.Fill(DebugClass.Violation), rule.GetComponent<Image>().color);
            Assert.AreEqual(3f, rule.sizeDelta.x);
            Assert.IsNotNull(row.Find("Chip"), "the chip keeps the token fill and white text");
        }

        [Test]
        public void CardTitlesAre14BoldAndPurposeLinesAreUpright12PxHintText()
        {
            var panel = KhrDebugPanel.Create(Owner());
            panel.SelectSubject(Subject());
            var section = panel.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "Section");
            var title = section.Find("Header").GetComponentInChildren<Text>(true);
            Assert.AreEqual(KhrDebugTheme.SectionTitleFontSize, title.fontSize);
            Assert.AreEqual(FontStyle.Bold, title.fontStyle);
            Assert.AreEqual(KhrDebugTheme.TextPrimary, title.color);
            var purpose = section.GetComponentsInChildren<Text>(true).First(t => t.text == ProvenanceCard.WhatThisIs);
            Assert.AreEqual(12, purpose.fontSize);
            Assert.AreEqual(FontStyle.Normal, purpose.fontStyle);
            Assert.AreEqual(KhrDebugTheme.HintText, purpose.color);
        }

        [Test]
        public void AnOpenToolButtonUsesChromeSelectedNotBlue()
        {
            var panel = KhrDebugPanel.Create(Owner());
            var tools = panel.transform.Find("Panel/Tools");
            var open = tools.Find("Tool1").GetComponent<Button>();
            var closed = tools.Find("Tool2").GetComponent<Button>();
            Assert.IsTrue(KhrDebugTheme.IsSelected(open), "the card opens by default");
            var openCaption = open.GetComponentInChildren<Text>(true);
            Assert.AreEqual(FontStyle.Bold, openCaption.fontStyle);
            Assert.AreEqual(KhrDebugTheme.ChromeSelected, openCaption.color);
            Assert.AreEqual(KhrDebugTheme.Hover, open.colors.normalColor);
            var underline = open.transform.Find(KhrDebugTheme.SelectedUnderlineName);
            Assert.IsNotNull(underline);
            Assert.IsTrue(underline.gameObject.activeSelf);
            Assert.AreEqual(KhrDebugTheme.ChromeSelected, underline.GetComponent<Image>().color);
            Assert.AreEqual(2f, ((RectTransform)underline).sizeDelta.y);

            Assert.IsFalse(KhrDebugTheme.IsSelected(closed));
            var closedCaption = closed.GetComponentInChildren<Text>(true);
            Assert.AreEqual(FontStyle.Normal, closedCaption.fontStyle);
            Assert.AreEqual(KhrDebugTheme.TextSecondary, closedCaption.color);
            Assert.AreEqual(KhrDebugTheme.SurfaceRaised, closed.colors.normalColor);
            Assert.AreEqual(12, closedCaption.fontSize);
            Assert.AreEqual(KhrDebugTheme.ControlHeight, tools.GetComponent<GridLayoutGroup>().cellSize.y);
        }

        private RectTransform Root()
        {
            var root = new GameObject("Root", typeof(RectTransform));
            _created.Add(root);
            return (RectTransform)root.transform;
        }

        private static Image OutlineOf(Transform control) => control.Find("Outline").GetComponent<Image>();

        [Test]
        public void ADimmedButtonHasMutedRegularTextNoFillAndNoOutline()
        {
            var go = DefaultControls.CreateButton(new DefaultControls.Resources());
            _created.Add(go);
            var button = go.GetComponent<Button>();
            KhrDebugTheme.StyleButton(button);
            KhrDebugTheme.SetDimmed(button, true);
            Assert.IsFalse(button.interactable);
            var caption = go.GetComponentInChildren<Text>(true);
            Assert.AreEqual(KhrDebugTheme.ChromeDimmed, caption.color);
            Assert.AreEqual(FontStyle.Normal, caption.fontStyle);
            Assert.AreEqual(0f, button.colors.disabledColor.a, "no fill");
            Assert.IsFalse(go.transform.Find("Outline").gameObject.activeSelf, "no outline");
            KhrDebugTheme.SetDimmed(button, false);
            Assert.IsTrue(button.interactable);
            Assert.IsTrue(go.transform.Find("Outline").gameObject.activeSelf);
        }

        [Test]
        public void ActionButtonsAreNeutralWithAControlOutline()
        {
            var go = CameraHintsView.ActionButton(Root(), "Restore lens (app action)", () => { });
            var button = go.GetComponent<Button>();
            Assert.AreEqual(KhrDebugTheme.SurfaceRaised, button.colors.normalColor, "control fill, never a class fill");
            Assert.AreEqual(KhrDebugTheme.ControlOutline, OutlineOf(go.transform).color);
            var caption = go.GetComponentInChildren<Text>(true);
            Assert.AreEqual(KhrDebugTheme.TextPrimary, caption.color);
            Assert.AreEqual(12, caption.fontSize);
            Assert.AreEqual(KhrDebugTheme.ControlHeight, go.GetComponent<LayoutElement>().minHeight);
        }

        [Test]
        public void TogglesAndSlidersUseNeutralColoursAndTheControlOutline()
        {
            var toggleGo = DefaultControls.CreateToggle(new DefaultControls.Resources());
            _created.Add(toggleGo);
            var toggle = toggleGo.GetComponent<Toggle>();
            KhrDebugTheme.StyleToggle(toggle);
            Assert.AreEqual(KhrDebugTheme.ControlOutline, OutlineOf(toggle.targetGraphic.transform).color);
            Assert.AreEqual(KhrDebugTheme.ToggleCheck, toggle.graphic.color);

            var sliderGo = DefaultControls.CreateSlider(new DefaultControls.Resources());
            _created.Add(sliderGo);
            var slider = sliderGo.GetComponent<Slider>();
            KhrDebugTheme.StyleSlider(slider);
            var track = sliderGo.transform.Find("Background");
            Assert.AreEqual(KhrDebugTheme.ControlOutline, OutlineOf(track).color);
            Assert.AreEqual(KhrDebugTheme.SliderFill, slider.fillRect.GetComponent<Image>().color);
            Assert.AreEqual(KhrDebugTheme.SliderKnob, slider.colors.normalColor, "no white knob");
            Assert.AreNotEqual(Color.white, slider.colors.pressedColor);
        }

        [Test]
        public void TheUvBarTrackIsAnOpaqueFillWithNoOutline()
        {
            var root = Root();
            new UvBar(root);
            var bar = root.Find("UvBar");
            var track = bar.GetComponent<Image>();
            Assert.AreEqual(KhrDebugTheme.UvTrack, track.color);
            Assert.AreSame(KhrDebugTheme.RoundedSprite(3), track.sprite, "a filled sprite, not an outline");
            Assert.IsNull(bar.Find("Outline"), "on this bar an outline means u");
            CollectionAssert.AreEquivalent(new[] { "V", "U" }, bar.Cast<Transform>().Select(t => t.name).ToArray());
        }

        [Test]
        public void SectionHeadersAreOneStyleWithoutCapsOrAccent()
        {
            var header = KhrDebugTheme.SectionHeader(Root(), "Visualize");
            var title = header.GetComponentInChildren<Text>(true);
            Assert.AreEqual("Visualize", title.text);
            Assert.AreEqual(KhrDebugTheme.SectionTitleFontSize, title.fontSize);
            Assert.AreEqual(FontStyle.Bold, title.fontStyle);
            Assert.AreEqual(KhrDebugTheme.TextPrimary, title.color);
            Assert.AreEqual(KhrDebugTheme.Border, header.Find("Divider").GetComponent<Image>().color);
        }

        [Test]
        public void TheDebugCanvasHasItsNamedSortOrderAndFollowsTheUiScale()
        {
            var panel = KhrDebugPanel.Create(Owner());
            var canvas = panel.GetComponent<Canvas>();
            Assert.AreEqual(KhrDebugTheme.SortDebug, canvas.sortingOrder);
            Assert.AreEqual(400, KhrDebugTheme.SortDebug);
            var scaler = panel.GetComponent<CanvasScaler>();
            Assert.AreEqual(CanvasScaler.ScaleMode.ConstantPixelSize, scaler.uiScaleMode);
            Assert.AreEqual(1f, scaler.scaleFactor, "100% by default, no DPI auto-scale");
            UiScale.Value = 1.25f;
            Assert.AreEqual(1.25f, scaler.scaleFactor);
            UiScale.Value = 1f;
            Assert.AreEqual(1f, scaler.scaleFactor);
        }

        [Test]
        public void TheSortOrdersAreNamedInOnePlace()
        {
            Assert.AreEqual(new[] { 100, 200, 400, 900, 1000 },
                new[] { KhrDebugTheme.SortScene, KhrDebugTheme.SortViewBar, KhrDebugTheme.SortDebug, KhrDebugTheme.SortHelp, KhrDebugTheme.SortCredit });
        }

        [Test]
        public void TheDropdownFactoryShowsFileStringsLiterally()
        {
            var root = new GameObject("Root", typeof(RectTransform));
            _created.Add(root);
            var dropdown = KhrDebugTheme.Dropdown(root.transform, "Picker");
            Assert.AreEqual("Picker", dropdown.name);
            Assert.IsNotNull(dropdown.captionText);
            Assert.IsNotNull(dropdown.itemText);
            Assert.IsTrue(dropdown.GetComponentsInChildren<Text>(true).All(t => !t.supportRichText));
            Assert.IsNotNull(dropdown.captionText.transform.parent.GetComponent<RectMask2D>(), "the caption is clipped before the arrow");
        }

        [Test]
        public void ResizingTheDockedPanelStartsFromItsShownSize()
        {
            var panel = KhrDebugPanel.Create(Owner());
            AsScreen(panel.PanelRect, new Vector2(1920f, 1080f));
            var grip = panel.PanelRect.Find("ResizeGrip").GetComponent<KhrPanelDrag>();
            grip.OnDrag(new PointerEventData(null) { delta = new Vector2(-40f, 40f) });
            AssertRect(new Rect(1390f, 10f, 520f, 1020f), ScreenRect(panel.PanelRect, 1080f));
        }

        [Test]
        public void ResizingTheDockedPanelKeepsItsGripOnScreen()
        {
            var panel = KhrDebugPanel.Create(Owner());
            AsScreen(panel.PanelRect, new Vector2(1920f, 1080f));
            panel.DockRight(490f);
            var grip = panel.PanelRect.Find("ResizeGrip").GetComponent<KhrPanelDrag>();
            grip.OnDrag(new PointerEventData(null) { delta = new Vector2(0f, -1000f) });
            AssertRect(new Rect(1430f, 490f, 480f, 590f), ScreenRect(panel.PanelRect, 1080f));
        }

        [Test]
        public void AfterTheScreenGrowsTheLastOpenedToolStillReachesTheTop()
        {
            var panel = KhrDebugPanel.Create(Owner());
            panel.SelectSubject(Subject());
            AsScreen(panel.PanelRect, new Vector2(1920f, 1080f));
            panel.DockRight(490f);
            panel.SetOpen(DebugTool.Writers, true);
            panel.SetVisible(true, true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel.PanelRect);
            panel.Tick();

            AsScreen(panel.PanelRect, new Vector2(1920f, 1304f));
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel.PanelRect);
            panel.Tick();
            var scroll = panel.PanelRect.Find("ScrollView").GetComponent<ScrollRect>();
            var viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            scroll.content.anchoredPosition = new Vector2(0f, Mathf.Max(0f, scroll.content.rect.height - viewport.rect.height));
            Assert.LessOrEqual(panel.SectionOffsetFromViewportTop(DebugTool.Writers), PanelScroll.Margin + 2f,
                "scrolled to the end of the taller viewport, the section still reaches its top");
        }

        [TestCase(1080f)]
        [TestCase(1304f)]
        public void TheLastOpenedToolReachesTheViewportTopBelowACameraPanel(float height)
        {
            var panel = KhrDebugPanel.Create(Owner());
            panel.SelectSubject(Subject());
            AsScreen(panel.PanelRect, new Vector2(1920f, height));
            panel.DockRight(490f);
            panel.SetOpen(DebugTool.Writers, true);
            panel.SetVisible(true, true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel.PanelRect);
            panel.Tick();
            Assert.That(panel.SectionOffsetFromViewportTop(DebugTool.Writers), Is.InRange(0f, PanelScroll.Margin + 2f));
        }

        [Test]
        public void TheHostDrawHookAddsLabelsBetweenBeginAndEnd()
        {
            var owner = Owner();
            owner.HostDraw = draw => draw.Label(Vector3.zero, "POLICY: target placed by this app", Color.white);
            var panel = KhrDebugPanel.Create(owner);
            panel.SetVisible(true, true);
            panel.Tick();
            CollectionAssert.Contains(panel.Draw.LabelTexts.ToList(), "POLICY: target placed by this app");

            owner.HostDraw = null;
            panel.Tick();
            CollectionAssert.DoesNotContain(panel.Draw.LabelTexts.ToList(), "POLICY: target placed by this app", "Begin clears last frame's labels");

            owner.HostDraw = draw => throw new System.InvalidOperationException("host draw failed");
            LogAssert.Expect(LogType.Exception, new Regex("host draw failed"));
            panel.Tick();
            panel.Tick();
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void VisibilityIsWrittenOnlyWhenItChanges()
        {
            var panel = KhrDebugPanel.Create(Owner());
            panel.SetVisible(true, true);
            int writes = panel.VisibilityWrites;
            panel.SetVisible(true, true);
            panel.SetVisible(true, true);
            Assert.AreEqual(writes, panel.VisibilityWrites);
            panel.SetVisible(false, true);
            Assert.AreEqual(writes + 1, panel.VisibilityWrites);
        }

        private sealed class ThrowingView : KhrDebugView
        {
            public static bool ThrowOnBuild = true;
            public override DebugTool Tool => DebugTool.Writers;
            public override string Title => "Throwing";
            public override string WhatThisIs => string.Empty;
            public override void Build(RectTransform body, GameObject subject, KhrCharacterSemanticDebug owner, string note)
            {
                if (ThrowOnBuild) throw new System.InvalidOperationException("view build failed");
            }
            public override void LiveRefresh() => throw new System.InvalidOperationException("view refresh failed");
        }

        [Test]
        public void AViewThatThrowsShowsAWarningRowAndTheRestStillBuilds()
        {
            var original = KhrDebugPanel.Views[DebugTool.Writers];
            try
            {
                KhrDebugPanel.Views[DebugTool.Writers] = () => new ThrowingView();
                var owner = Owner();
                owner.SetAvailability(DebugTool.Writers, ToolAvailability.OnByDefault);
                Subject();
                ThrowingView.ThrowOnBuild = true;
                LogAssert.Expect(LogType.Exception, new Regex("view build failed"));
                var panel = KhrDebugPanel.Create(owner);
                Assert.IsNotNull(panel, "the panel still builds for the subject");
                Assert.IsTrue(panel.IsOpen(DebugTool.Writers));
                var texts = panel.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList();
                Assert.IsTrue(texts.Any(t => t.StartsWith("This view failed")), "the section says so");
                Assert.IsTrue(texts.Any(t => t.Contains("listing-only designation")), "the card still shows");
                int sections = panel.GetComponentsInChildren<RectTransform>(true).Count(t => t.name == "Section");
                panel.SetOpen(DebugTool.Writers, false);
                Assert.AreEqual(sections - 1, panel.GetComponentsInChildren<RectTransform>(true).Count(t => t.name == "Section"), "the failed section is tracked and closes");

                ThrowingView.ThrowOnBuild = false;
                LogAssert.Expect(LogType.Exception, new Regex("view refresh failed"));
                panel.SetOpen(DebugTool.Writers, true);
                panel.SetVisible(true, true);
                panel.Tick();
                panel.Tick();
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                KhrDebugPanel.Views[DebugTool.Writers] = original;
                ThrowingView.ThrowOnBuild = true;
            }
        }

        [Test]
        public void AFailedBuildLeavesNothingBehindAndLogsOnce()
        {
            KhrDebugPanel.FailBuildForTests = true;
            LogAssert.Expect(LogType.Error, new Regex("^The semantic Debug panel could not be built"));
            Assert.IsNull(KhrDebugPanel.Create(Owner()));
            Assert.IsNull(KhrDebugPanel.Create(Owner()));
            Assert.AreEqual(0, KhrFind.All<KhrDebugPanel>(true).Length);
            Assert.IsNull(GameObject.Find(KhrDebugPanel.CanvasName));
            Assert.IsNull(GameObject.Find(KhrDebugDraw.LineRootName));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
