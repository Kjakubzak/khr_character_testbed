using NUnit.Framework;
using Samples.Shared.SemanticDebug;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>Where the sample host docks the Debug panel against the Camera panel (300 x 470, top-right), and how
    /// tall Inspect is at the bottom-left below the scene panel (340 x 480, top-left).</summary>
    public class SemanticDebugDockTests
    {
        [TestCase(1080f)]
        [TestCase(1304f)]
        public void WithRoomTheDebugPanelGoesBelowTheCameraPanel(float screenHeight)
        {
            var (top, right) = SemanticDebugHost.DebugDock(screenHeight, 480f, 310f);
            Assert.AreEqual(490f, top);
            Assert.AreEqual(10f, right);
        }

        [Test]
        public void OnAShortScreenTheDebugPanelGoesBesideTheCameraPanel()
        {
            var (top, right) = SemanticDebugHost.DebugDock(720f, 480f, 310f);
            Assert.AreEqual(10f, top, "the whole height");
            Assert.AreEqual(320f, right, "left of the Camera panel");
        }

        [Test]
        public void BelowTheCameraPanelTheDebugPanelKeepsItsMinimumHeight()
        {
            float fits = 480f + 10f + SemanticDebugHost.MinDebugHeight + 10f;
            Assert.AreEqual(490f, SemanticDebugHost.DebugDock(fits, 480f, 310f).Top);
            Assert.AreEqual(10f, SemanticDebugHost.DebugDock(fits - 1f, 480f, 310f).Top);
        }

        [TestCase(1304f, 420f)]
        [TestCase(1080f, 420f)]
        [TestCase(900f, 390f)]
        [TestCase(720f, 210f)]
        [TestCase(600f, 160f)]
        public void InspectAtTheBottomLeftFitsBelowTheScenePanel(float screenHeight, float expected)
        {
            Assert.AreEqual(expected, SemanticDebugHost.InspectLeftHeight(screenHeight));
        }
    }
}
