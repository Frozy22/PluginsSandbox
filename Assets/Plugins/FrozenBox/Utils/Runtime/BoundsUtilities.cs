using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrozenBox.Utils.Runtime
{
    public static class BoundsUtilities
    {
        public static BoundsCorner NearestCorner(Bounds bounds, Vector3 point)
        {
            var delta = point - bounds.center;
            var corner = 0;
            if (delta.x >= 0) corner += 2;
            if (delta.y >= 0) corner += 1;
            if (delta.z >= 0) corner += 4;
            return (BoundsCorner)corner;
        }

        public static Vector3 CornerPosition(this Bounds bounds, BoundsCorner boundsCorner)
        {
            var min = bounds.min;
            var max = bounds.max;
            return boundsCorner switch
            {
                BoundsCorner.BackLeftDown => new Vector3(min.x, min.y, min.z),
                BoundsCorner.BackLeftUp => new Vector3(min.x, max.y, min.z),
                BoundsCorner.BackRightDown => new Vector3(max.x, min.y, min.z),
                BoundsCorner.BackRightUp => new Vector3(max.x, max.y, min.z),
                BoundsCorner.FrontLeftDown => new Vector3(min.x, min.y, max.z),
                BoundsCorner.FrontLeftUp => new Vector3(min.x, max.y, max.z),
                BoundsCorner.FrontRightDown => new Vector3(max.x, min.y, max.z),
                BoundsCorner.FrontRightUp => new Vector3(max.x, max.y, max.z),
                _ => throw new ArgumentOutOfRangeException(nameof(boundsCorner), boundsCorner, null)
            };
        }

        public static bool IsFullyContains(this Bounds bounds, Bounds otherBounds)
            => bounds.Contains(otherBounds.min) && bounds.Contains(otherBounds.max);
    }
}