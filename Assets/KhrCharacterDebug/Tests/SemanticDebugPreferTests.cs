using System.Collections.Generic;
using NUnit.Framework;

namespace KhrCharacterDebug.Tests
{
    /// <summary>Choosing which of several hubs the sample's Inspect panel and visualiser describe.</summary>
    public class SemanticDebugPreferTests
    {
        private static readonly HashSet<string> Alive = new HashSet<string> { "face", "body", "other" };

        private static string Pick(string current, params string[] all)
        {
            int scans = 0;
            string picked = KhrFind.Prefer(current, () => { scans++; return all; }, h => h != "body", h => Alive.Contains(h));
            LastScans = scans;
            return picked;
        }

        private static int LastScans;

        [Test]
        public void TheCurrentHubIsKeptWhileItQualifiesWithoutAScan()
        {
            Assert.AreEqual("other", Pick("other", "face", "other"));
            Assert.AreEqual(0, LastScans);
        }

        [Test]
        public void AHubThatDoesNotQualifyGivesWayToOneThatDoes()
        {
            Assert.AreEqual("face", Pick("body", "body", "face"));
        }

        [Test]
        public void WithNoQualifyingHubTheCurrentOneStays()
        {
            Assert.AreEqual("body", Pick("body", "body"));
        }

        [Test]
        public void AGoneHubIsReplacedByTheFirstThatQualifiesElseTheFirst()
        {
            Assert.AreEqual("face", Pick("gone", "body", "face"));
            Assert.AreEqual("body", Pick("gone", "body"));
            Assert.IsNull(Pick(null));
        }
    }
}
