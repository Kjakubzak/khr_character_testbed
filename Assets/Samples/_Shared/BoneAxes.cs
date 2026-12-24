using UnityEngine;

namespace Samples.Shared
{
    public enum BoneAxis { X, XNeg, Y, YNeg, Z, ZNeg }

    /// <summary>
    /// Which of a bone's own axes point along given directions, expressed in the bone's local space. glTF bone axes
    /// are free (pubchar's head bone faces -Y with -X up), so an aim constraint cannot assume +Z forward and +Y up.
    /// </summary>
    public static class BoneAxes
    {
        public static BoneAxis Along(Vector3 local) => Best(local, -1);

        /// <summary>The aim axis along <paramref name="localForward"/>, and the up axis along <paramref name="localUp"/>
        /// chosen among the other two axes, so the two never coincide.</summary>
        public static (BoneAxis Aim, BoneAxis Up) AimAndUp(Vector3 localForward, Vector3 localUp)
        {
            var aim = Along(localForward);
            return (aim, Best(localUp, Index(aim)));
        }

        private static int Index(BoneAxis axis) => (int)axis / 2;

        private static BoneAxis Best(Vector3 d, int skip)
        {
            int best = -1;
            float bestAbs = -1f;
            for (int i = 0; i < 3; i++)
            {
                if (i == skip) continue;
                float a = Mathf.Abs(d[i]);
                if (a > bestAbs) { bestAbs = a; best = i; }
            }
            return (BoneAxis)(best * 2 + (d[best] >= 0f ? 0 : 1));
        }
    }
}
