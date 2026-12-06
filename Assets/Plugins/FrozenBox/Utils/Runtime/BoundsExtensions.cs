using System;
using UnityEngine;

namespace FrozenBox.Utils.Runtime
{
    public static class BoundsExtensions
    {
        public static Bounds WithTranslate(this Bounds bounds, Vector3 translation) =>
            new(bounds.center + translation, bounds.size);

        public static Bounds WithExtends(this Bounds bounds, float extends,
            BoundsAlignment alignment = BoundsAlignment.Center)
        {
            return bounds.WithSize(bounds.size + (extends * 2).ToXYZ(), alignment);
        }

        public static Bounds WithSize(this Bounds bounds, Vector3 size,
            BoundsAlignment alignment = BoundsAlignment.Center)
        {
            var origin = bounds.center;
            var halfDiff = (size - bounds.size) * 0.5f;
            var center = alignment switch
            {
                BoundsAlignment.LeftDownBack => new Vector3(origin.x + halfDiff.x, origin.y + halfDiff.y,
                    origin.z + halfDiff.z),
                BoundsAlignment.LeftUpBack => new Vector3(origin.x + halfDiff.x, origin.y - halfDiff.y,
                    origin.z + halfDiff.z),
                BoundsAlignment.RightDownBack => new Vector3(origin.x - halfDiff.x, origin.y + halfDiff.y,
                    origin.z + halfDiff.z),
                BoundsAlignment.RightUpBack => new Vector3(origin.x - halfDiff.x, origin.y - halfDiff.y,
                    origin.z + halfDiff.z),
                BoundsAlignment.LeftDownFront => new Vector3(origin.x + halfDiff.x, origin.y + halfDiff.y,
                    origin.z - halfDiff.z),
                BoundsAlignment.LeftUpFront => new Vector3(origin.x + halfDiff.x, origin.y - halfDiff.y,
                    origin.z - halfDiff.z),
                BoundsAlignment.RightDownFront => new Vector3(origin.x - halfDiff.x, origin.y + halfDiff.y,
                    origin.z - halfDiff.z),
                BoundsAlignment.RightUpFront => new Vector3(origin.x - halfDiff.x, origin.y - halfDiff.y,
                    origin.z - halfDiff.z),
                BoundsAlignment.LeftDown => new Vector3(origin.x + halfDiff.x, origin.y + halfDiff.y, origin.z),
                BoundsAlignment.LeftUp => new Vector3(origin.x + halfDiff.x, origin.y - halfDiff.y, origin.z),
                BoundsAlignment.RightDown => new Vector3(origin.x - halfDiff.x, origin.y + halfDiff.y, origin.z),
                BoundsAlignment.RightUp => new Vector3(origin.x - halfDiff.x, origin.y - halfDiff.y, origin.z),
                BoundsAlignment.DownBack => new Vector3(origin.x, origin.y + halfDiff.y, origin.z + halfDiff.z),
                BoundsAlignment.UpBack => new Vector3(origin.x, origin.y - halfDiff.y, origin.z + halfDiff.z),
                BoundsAlignment.DownFront => new Vector3(origin.x, origin.y + halfDiff.y, origin.z - halfDiff.z),
                BoundsAlignment.UpFront => new Vector3(origin.x, origin.y - halfDiff.y, origin.z - halfDiff.z),
                BoundsAlignment.LeftBack => new Vector3(origin.x + halfDiff.x, origin.y, origin.z + halfDiff.z),
                BoundsAlignment.RightBack => new Vector3(origin.x - halfDiff.x, origin.y, origin.z + halfDiff.z),
                BoundsAlignment.LeftFront => new Vector3(origin.x + halfDiff.x, origin.y, origin.z - halfDiff.z),
                BoundsAlignment.RightFront => new Vector3(origin.x - halfDiff.x, origin.y, origin.z - halfDiff.z),
                BoundsAlignment.Back => new Vector3(origin.x, origin.y, origin.z + halfDiff.z),
                BoundsAlignment.Front => new Vector3(origin.x, origin.y, origin.z - halfDiff.z),
                BoundsAlignment.Left => new Vector3(origin.x + halfDiff.x, origin.y, origin.z),
                BoundsAlignment.Right => new Vector3(origin.x - halfDiff.x, origin.y, origin.z),
                BoundsAlignment.Top => new Vector3(origin.x, origin.y - halfDiff.y, origin.z),
                BoundsAlignment.Bottom => new Vector3(origin.x, origin.y + halfDiff.y, origin.z),
                BoundsAlignment.Center => origin,
                _ => throw new ArgumentOutOfRangeException(nameof(alignment), alignment, null)
            };
            return new Bounds(center, size);
        }
    }
}