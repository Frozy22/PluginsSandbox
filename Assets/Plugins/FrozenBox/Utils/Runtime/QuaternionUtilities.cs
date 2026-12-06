using UnityEngine;

namespace FrozenBox.Utils
{
    public static class QuaternionUtilities
    {
        public static bool IsFinite(this Quaternion quaternion)
            => float.IsFinite(quaternion.x) && float.IsFinite(quaternion.y)
                                            && float.IsFinite(quaternion.z) && float.IsFinite(quaternion.w);
    }
}