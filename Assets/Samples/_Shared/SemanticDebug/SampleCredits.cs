using System;
using System.IO;

namespace Samples.Shared.SemanticDebug
{
    /// <summary>Author credits for the sample characters (<c>Assets/SampleAssets/ATTRIBUTION.md</c>), for the Debug footer.
    /// The testbed copies are modified, so the licence notice says so.</summary>
    public static class SampleCredits
    {
        private const string Licence = "CC BY-SA 4.0";

        /// <summary>The credit line for a sample character file, or null for synthetic and other files.</summary>
        public static string CharacterCredit(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            string stem = Path.GetFileNameWithoutExtension(fileName);
            string author = null;
            if (stem.StartsWith("pubchar", StringComparison.OrdinalIgnoreCase)) author = CharacterLoader.PubcharAuthor;
            else if (stem.StartsWith("goblin", StringComparison.OrdinalIgnoreCase)) author = "Meta";
            return author == null ? null : $"Character: {stem} by {author}, {Licence}, modified";
        }
    }
}
