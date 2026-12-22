using NUnit.Framework;
using Samples.Shared;
using Samples.Shared.SemanticDebug;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>The sample characters' author credits the Debug footer shows (Assets/SampleAssets/ATTRIBUTION.md).</summary>
    public class SemanticDebugSampleCreditTests
    {
        [TestCase("pubchar.glb", "pubchar")]
        [TestCase("pubchar_arkit.glb", "pubchar_arkit")]
        public void PubcharFilesCreditTheirAuthor(string file, string stem)
        {
            Assert.AreEqual($"Character: {stem} by {CharacterLoader.PubcharAuthor}, CC BY-SA 4.0, modified", SampleCredits.CharacterCredit(file));
        }

        [Test]
        public void GoblinCreditsMeta()
        {
            Assert.AreEqual("Character: goblin by Meta, CC BY-SA 4.0, modified", SampleCredits.CharacterCredit("goblin.glb"));
        }

        [TestCase("khr-character-example.glb", "khr-character-example")]
        [TestCase("khr-character-example-first-person.glb", "khr-character-example-first-person")]
        public void HeroFilesCredit0b5vr(string file, string stem)
        {
            Assert.AreEqual($"Character: {stem} by 0b5vr, VRM 1.0 licence (personal/non-profit), modified", SampleCredits.CharacterCredit(file));
        }

        [TestCase(null)]
        [TestCase("SC-Body.glb")]
        [TestCase("proxy.glb")]
        public void OtherFilesHaveNoCharacterCredit(string file)
        {
            Assert.IsNull(SampleCredits.CharacterCredit(file));
        }
    }
}
