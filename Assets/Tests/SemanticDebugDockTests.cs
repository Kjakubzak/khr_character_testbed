using NUnit.Framework;
using Samples.Shared.SemanticDebug;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>Where the sample host docks the Debug panel against the Camera panel (300 x 470, top-right).</summary>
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
    }
}
