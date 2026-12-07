using System;
using UnityEngine;

namespace FrozenBox.PhysicsTools
{
    public static class ShapeExtensions
    {
        public static SphereShapeWrapper ToShape(this SphereCollider collider) => new(collider);
        public static CapsuleShapeWrapper ToShape(this CapsuleCollider collider) => new(collider);
        public static PointShapeWrapper ToShape(this Transform transform) => new(transform);

        public static IShape ToShape(this Collider collider)
        {
            return collider switch
            {
                SphereCollider sphereCollider => new SphereShapeWrapper(sphereCollider),
                CapsuleCollider capsuleCollider => new CapsuleShapeWrapper(capsuleCollider),
                _ => throw new ArgumentOutOfRangeException()
            };
        }
    }
}