using NUnit.Framework;

namespace KhrCharacterDebug.Tests
{
    /// <summary>Scrolling an opened section to the top of the panel, even when it is the last one.</summary>
    public class SemanticDebugPanelScrollTests
    {
        [Test]
        public void TheLastShortSectionGetsPaddingToReachTheTop()
        {
            // Section top 500 in a 700 px content, 300 px viewport: without padding the scroll stops at 400.
            float pad = PanelScroll.TailPadding(500f, 300f, 700f);
            Assert.AreEqual(96f, pad, 1e-4f);
            Assert.AreEqual(496f, PanelScroll.ScrollTo(500f, 300f, 700f + pad), 1e-4f);
        }

        [Test]
        public void ASectionWithEnoughContentBelowNeedsNoPadding()
        {
            Assert.AreEqual(0f, PanelScroll.TailPadding(100f, 300f, 1200f));
            Assert.AreEqual(96f, PanelScroll.ScrollTo(100f, 300f, 1200f), 1e-4f);
        }

        [Test]
        public void TheFirstSectionStaysAtTheTop()
        {
            Assert.AreEqual(0f, PanelScroll.ScrollTo(2f, 300f, 1200f));
        }

        [Test]
        public void ContentShorterThanTheViewportDoesNotScroll()
        {
            Assert.AreEqual(0f, PanelScroll.ScrollTo(0f, 300f, 200f));
            Assert.AreEqual(0f, PanelScroll.TailPadding(0f, 300f, 200f), "the first section is already at the top");
        }
    }
}
