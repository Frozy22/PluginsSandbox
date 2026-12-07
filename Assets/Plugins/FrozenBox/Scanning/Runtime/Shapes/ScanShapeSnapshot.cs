using UnityEngine;

namespace FrozenBox.Scanning
{
    /// <summary>Blittable shape data used by Burst jobs. All points are in world space.</summary>
    public struct ScanShapeSnapshot
    {
        public ScanShapeKind Kind;

        /// <summary>The shape's origin tracker position. Range multipliers scale the shape around it, so the shape stays attached.</summary>
        public Vector3 Pivot;

        public Vector3 Center, End, Size;
        public Quaternion Rotation;
        public float Radius, Angle;

        public bool Contains(Vector3 point)
        {
            var delta = point - Center;
            switch (Kind)
            {
                case ScanShapeKind.Sphere: return delta.sqrMagnitude <= Radius * Radius;
                case ScanShapeKind.Capsule:
                    var segment = End - Center;
                    var t = segment.sqrMagnitude > 0f
                        ? Mathf.Clamp01(Vector3.Dot(delta, segment) / segment.sqrMagnitude)
                        : 0f;
                    return (delta - segment * t).sqrMagnitude <= Radius * Radius;
                case ScanShapeKind.Box:
                    var local = Quaternion.Inverse(Rotation) * delta;
                    return Mathf.Abs(local.x) <= Size.x && Mathf.Abs(local.y) <= Size.y && Mathf.Abs(local.z) <= Size.z;
                case ScanShapeKind.Cone:
                    var distanceSquared = delta.sqrMagnitude;
                    return distanceSquared <= Radius * Radius
                           && Vector3.Dot(Rotation * Vector3.forward, delta) >=
                           Mathf.Cos(Angle) * Mathf.Sqrt(distanceSquared);
                default: return false;
            }
        }

        /// <summary>Tests the shape uniformly scaled by a positive multiplier around <see cref="Pivot"/>.</summary>
        public bool ContainsScaled(Vector3 point, float multiplier) => Contains(Pivot + (point - Pivot) / multiplier);

        /// <summary>Returns the shape uniformly scaled by a positive multiplier around <see cref="Pivot"/>.</summary>
        public ScanShapeSnapshot Scaled(float multiplier)
        {
            var shape = this;
            shape.Center = Pivot + (Center - Pivot) * multiplier;
            shape.End = Pivot + (End - Pivot) * multiplier;
            shape.Radius *= multiplier;
            shape.Size *= multiplier;
            return shape;
        }

        /// <summary>Conservative world-space bounds of the shape scaled by a positive multiplier around <see cref="Pivot"/>.</summary>
        public void GetBounds(float multiplier, out Vector3 min, out Vector3 max)
        {
            Vector3 extents;
            var center = Center;
            switch (Kind)
            {
                case ScanShapeKind.Capsule:
                    min = Vector3.Min(Center, End) - Vector3.one * Radius;
                    max = Vector3.Max(Center, End) + Vector3.one * Radius;
                    break;
                case ScanShapeKind.Box:
                    var right = Rotation * Vector3.right;
                    var up = Rotation * Vector3.up;
                    var forward = Rotation * Vector3.forward;
                    extents = Abs(right) * Size.x + Abs(up) * Size.y + Abs(forward) * Size.z;
                    min = center - extents;
                    max = center + extents;
                    break;
                default:
                    // Sphere, and a cone bounded by its range sphere.
                    min = center - Vector3.one * Radius;
                    max = center + Vector3.one * Radius;
                    break;
            }

            // Uniform positive scaling around the pivot maps the bounds onto the bounds of the scaled shape.
            min = Pivot + (min - Pivot) * multiplier;
            max = Pivot + (max - Pivot) * multiplier;
        }

        private static Vector3 Abs(Vector3 value) => new(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
    }
}