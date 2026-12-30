using NUnit.Framework;
using KhrCharacterDebug;

namespace KhrCharacterDebug.Tests
{
    /// <summary>
    /// <see cref="UiScale"/>: one value for every canvas, 100% by default (no DPI auto-scale), and only the offered
    /// sizes. Logic only.
    /// </summary>
    public class SemanticDebugUiScaleTests
    {
        private int _changes;

        [SetUp]
        public void SetUp()
        {
            UiScale.ResetForPlaySession();
            _changes = 0;
            UiScale.Changed += Count;
        }

        [TearDown]
        public void TearDown()
        {
            UiScale.Changed -= Count;
            UiScale.ResetForPlaySession();
        }

        private void Count() => _changes++;

        [Test]
        public void TheDefaultIs100Percent()
        {
            Assert.AreEqual(1f, UiScale.Default);
            Assert.AreEqual(1f, UiScale.Value);
        }

        [Test]
        public void TheOfferedSizesAre100115And125Percent()
        {
            CollectionAssert.AreEqual(new[] { 1f, 1.15f, 1.25f }, UiScale.Offered);
            CollectionAssert.AreEqual(new[] { "100%", "115%", "125%" }, new[] { UiScale.Label(1f), UiScale.Label(1.15f), UiScale.Label(1.25f) });
        }

        [TestCase(1.15f, 1.15f)]
        [TestCase(1.25f, 1.25f)]
        [TestCase(1.5f, 1.25f)]
        [TestCase(0.5f, 1f)]
        [TestCase(1.1f, 1.15f)]
        public void AnyValueSnapsToTheNearestOfferedSize(float set, float expected)
        {
            UiScale.Value = set;
            Assert.AreEqual(expected, UiScale.Value);
        }

        [Test]
        public void ChangedFiresOnlyWhenTheValueChanges()
        {
            UiScale.Value = 1f;
            Assert.AreEqual(0, _changes);
            UiScale.Value = 1.25f;
            UiScale.Value = 1.25f;
            Assert.AreEqual(1, _changes);
        }

        [Test]
        public void EveryPlaySessionStartsAt100Percent()
        {
            UiScale.Value = 1.25f;
            UiScale.ResetForPlaySession();
            Assert.AreEqual(1f, UiScale.Value);
        }
    }
}
