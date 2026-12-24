using NUnit.Framework;
using UnityEngine;
using Samples.Shared;

namespace KhrCharacterTestbed.Tests
{
    /// <summary>Which of a bone's own axes point along the character's forward and up (glTF bone axes are free).</summary>
    public class SandboxBoneAxesTests
    {
        [Test]
        public void AnIdentityHeadAimsZWithYUp()
        {
            Assert.AreEqual((BoneAxis.Z, BoneAxis.Y), BoneAxes.AimAndUp(Vector3.forward, Vector3.up));
        }

        [Test]
        public void PubcharsHeadAimsNegativeYWithNegativeXUp()
        {
            // In pubchar's head bone the character's forward is local -Y and its up is local -X.
            Assert.AreEqual((BoneAxis.YNeg, BoneAxis.XNeg), BoneAxes.AimAndUp(new Vector3(0f, -1f, 0f), new Vector3(-1f, 0f, 0f)));
        }

        [Test]
        public void UpNeverUsesTheAimAxis()
        {
            // A head pitched 45° down: forward and up both lean on local Z; up takes the best other axis.
            var forward = new Vector3(0f, -0.7f, 0.72f);
            var up = new Vector3(0f, 0.6f, 0.8f);
            var (aim, upAxis) = BoneAxes.AimAndUp(forward, up);
            Assert.AreEqual(BoneAxis.Z, aim);
            Assert.AreEqual(BoneAxis.Y, upAxis);
        }

        [TestCase(1f, 0f, 0f, BoneAxis.X)]
        [TestCase(-0.2f, -0.9f, 0.1f, BoneAxis.YNeg)]
        [TestCase(0.1f, 0.2f, -0.95f, BoneAxis.ZNeg)]
        public void AlongPicksTheLargestSignedComponent(float x, float y, float z, BoneAxis expected)
        {
            Assert.AreEqual(expected, BoneAxes.Along(new Vector3(x, y, z)));
        }
    }
}
