using NUnit.Framework;
using Samples.Shared;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// The sample panels' one visibility model: H hides all and gives back exactly what was shown before, and a
    /// panel the user hid stays hidden through H, H. Logic only.
    /// </summary>
    public class UiVisibilityTests
    {
        private int _changes;

        [SetUp]
        public void SetUp()
        {
            UiVisibility.Reset();
            _changes = 0;
            UiVisibility.Changed += Count;
        }

        [TearDown]
        public void TearDown()
        {
            UiVisibility.Changed -= Count;
            UiVisibility.Reset();
        }

        private void Count() => _changes++;

        private static readonly string[] Panels =
            { UiVisibility.ScenePanel, UiVisibility.CameraPanel, UiVisibility.InspectPanel, UiVisibility.DebugPanel };

        [Test]
        public void EveryPanelStartsVisible()
        {
            Assert.IsFalse(UiVisibility.AllHidden);
            foreach (var panel in Panels) Assert.IsFalse(UiVisibility.IsHidden(panel), panel);
        }

        [Test]
        public void HHidesEveryPanelAndHAgainShowsThem()
        {
            UiVisibility.ToggleAllHidden();
            Assert.IsTrue(UiVisibility.AllHidden);
            foreach (var panel in Panels) Assert.IsTrue(UiVisibility.IsHidden(panel), panel);
            UiVisibility.ToggleAllHidden();
            foreach (var panel in Panels) Assert.IsFalse(UiVisibility.IsHidden(panel), panel);
            Assert.AreEqual(2, _changes);
        }

        [Test]
        public void APanelTheUserHidStaysHiddenThroughHTwice()
        {
            UiVisibility.SetUserHidden(UiVisibility.InspectPanel, true);
            UiVisibility.ToggleAllHidden();
            UiVisibility.ToggleAllHidden();
            Assert.IsTrue(UiVisibility.IsHidden(UiVisibility.InspectPanel), "H, H gives back the state before H");
            Assert.IsFalse(UiVisibility.IsHidden(UiVisibility.ScenePanel));
        }

        [Test]
        public void HideOtherUiThenHTwiceLeavesOnlyTheCameraPanel()
        {
            UiVisibility.SetOthersHidden(UiVisibility.CameraPanel, true);
            UiVisibility.ToggleAllHidden();
            Assert.IsTrue(UiVisibility.IsHidden(UiVisibility.CameraPanel), "H hides the Camera panel too");
            UiVisibility.ToggleAllHidden();
            Assert.IsFalse(UiVisibility.IsHidden(UiVisibility.CameraPanel));
            Assert.IsTrue(UiVisibility.IsHidden(UiVisibility.ScenePanel));
            Assert.IsTrue(UiVisibility.IsHidden(UiVisibility.InspectPanel));
            Assert.IsTrue(UiVisibility.IsHidden(UiVisibility.DebugPanel));
            Assert.IsTrue(UiVisibility.OthersHidden(UiVisibility.CameraPanel));

            UiVisibility.SetOthersHidden(UiVisibility.CameraPanel, false);
            foreach (var panel in Panels) Assert.IsFalse(UiVisibility.IsHidden(panel), panel);
        }

        [Test]
        public void ToggleUserHiddenFlipsOnePanel()
        {
            UiVisibility.ToggleUserHidden(UiVisibility.InspectPanel);
            Assert.IsTrue(UiVisibility.IsUserHidden(UiVisibility.InspectPanel));
            Assert.IsFalse(UiVisibility.IsUserHidden(UiVisibility.ScenePanel));
            UiVisibility.ToggleUserHidden(UiVisibility.InspectPanel);
            Assert.IsFalse(UiVisibility.IsUserHidden(UiVisibility.InspectPanel));
        }

        [Test]
        public void ChangedFiresOnlyWhenSomethingChanges()
        {
            UiVisibility.SetAllHidden(false);
            UiVisibility.SetUserHidden(UiVisibility.ScenePanel, false);
            Assert.AreEqual(0, _changes);
            UiVisibility.SetUserHidden(UiVisibility.ScenePanel, true);
            UiVisibility.SetUserHidden(UiVisibility.ScenePanel, true);
            Assert.AreEqual(1, _changes);
        }

        [Test]
        public void ResetShowsEveryPanel()
        {
            UiVisibility.SetUserHidden(UiVisibility.InspectPanel, true);
            UiVisibility.ToggleAllHidden();
            UiVisibility.Reset();
            Assert.IsFalse(UiVisibility.AllHidden);
            foreach (var panel in Panels) Assert.IsFalse(UiVisibility.IsHidden(panel), panel);
        }

        [Test]
        public void ANullOrEmptyIdIsNeverUserHidden()
        {
            UiVisibility.SetUserHidden(null, true);
            UiVisibility.SetUserHidden(string.Empty, true);
            Assert.IsFalse(UiVisibility.IsHidden(null));
            Assert.IsFalse(UiVisibility.IsHidden(string.Empty));
            Assert.AreEqual(0, _changes);
        }
    }
}
