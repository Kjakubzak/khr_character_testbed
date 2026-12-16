using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Samples.Shared;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>
    /// The on-screen motion credit shown while a clip retargeted from a third-party motion dataset plays
    /// (ATTRIBUTION.md, Characters/clips~).
    /// </summary>
    public class SandboxMotionCreditTests
    {
        [TestCase("CMU_02_01")]
        [TestCase("CMU_143_29")]
        public void CmuClipsCreditTheCmuDatabase(string clip)
        {
            StringAssert.Contains("CMU Graphics Lab Motion Capture Database", MotionCredit.For(clip));
            StringAssert.Contains("mocap.cs.cmu.edu", MotionCredit.For(clip));
        }

        [TestCase("Neutral_ID")]
        [TestCase("Neutral_FW")]
        public void HundredStyleClipsCreditTheDatasetAndLicence(string clip)
        {
            StringAssert.Contains("100STYLE", MotionCredit.For(clip));
            StringAssert.Contains("Ian Mason", MotionCredit.For(clip));
            StringAssert.Contains("CC BY 4.0", MotionCredit.For(clip));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("dance")]
        [TestCase("face_expression")]
        [TestCase("t_pose")]
        [TestCase("cmu_lowercase")]
        public void OtherClipsHaveNoCredit(string clip)
        {
            Assert.IsNull(MotionCredit.For(clip));
        }

        [UnityTest]
        public IEnumerator OverlayShowsTheCreditOnlyWhileACreditedClipPlays()
        {
            var overlay = MotionCreditOverlay.Ensure();
            var go = new GameObject("MotionCreditSubject");
            try
            {
                var animation = go.AddComponent<Animation>();
                animation.AddClip(LegacyClip("CMU_02_01"), "CMU_02_01");
                animation.AddClip(LegacyClip("dance"), "dance");

                animation.Play("dance");
                yield return WaitForPoll();
                Assert.IsNull(MotionCreditOverlay.Current, "a kit clip needs no dataset credit");

                animation.Play("CMU_02_01");
                yield return WaitForPoll();
                StringAssert.Contains("CMU Graphics Lab", MotionCreditOverlay.Current);

                animation.Stop();
                yield return WaitForPoll();
                Assert.IsNull(MotionCreditOverlay.Current, "the credit goes away when playback stops");
            }
            finally
            {
                Object.Destroy(go);
                Object.Destroy(overlay.gameObject);
            }
        }

        private static IEnumerator WaitForPoll()
        {
            float until = Time.realtimeSinceStartup + MotionCreditOverlay.PollSeconds * 2f + 0.1f;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        private static AnimationClip LegacyClip(string name)
        {
            var clip = new AnimationClip { name = name, legacy = true, wrapMode = WrapMode.Loop };
            clip.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 10f, 1f));
            return clip;
        }
    }
}
