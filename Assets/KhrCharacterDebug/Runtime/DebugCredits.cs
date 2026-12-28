using System;
using System.Collections.Generic;

namespace KhrCharacterDebug
{
    /// <summary>
    /// The Debug panel footer: each subject's character credit (from its <see cref="KhrSourceJson.Credit"/> or the
    /// file's <c>asset.copyright</c>) and the motion dataset of any playing retargeted clip.
    /// </summary>
    public static class DebugCredits
    {
        public const string CmuMotion = "Motion: CMU Graphics Lab Motion Capture Database (mocap.cs.cmu.edu)";
        public const string HundredStyleMotion = "Motion: The 100STYLE Dataset - Ian Mason, CC BY 4.0 (trimmed, resampled, retargeted)";

        /// <summary>
        /// The credit owed to the motion dataset a clip was retargeted from, or null. Retargeted clips keep the source
        /// clip's name as the prefix: <c>CMU_*</c> from the CMU database, <c>Neutral_*</c> from 100STYLE.
        /// </summary>
        public static string MotionCreditFor(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return null;
            if (clipName.StartsWith("CMU_", StringComparison.Ordinal)) return CmuMotion;
            if (clipName.StartsWith("Neutral_", StringComparison.Ordinal)) return HundredStyleMotion;
            return null;
        }

        /// <summary>Character credits, then motion credits, each line once.</summary>
        public static List<string> Footer(IEnumerable<string> characterCredits, IEnumerable<string> playingClipNames)
        {
            var lines = new List<string>();
            if (characterCredits != null)
                foreach (var credit in characterCredits)
                    Add(lines, credit);
            if (playingClipNames != null)
                foreach (var clip in playingClipNames)
                    Add(lines, MotionCreditFor(clip));
            return lines;
        }

        private static void Add(List<string> lines, string line)
        {
            if (!string.IsNullOrEmpty(line) && !lines.Contains(line)) lines.Add(line);
        }
    }
}
