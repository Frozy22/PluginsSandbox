using System;
using UGizmo;
using UnityEngine;

namespace FrozenBox.PhysicsTools
{
    public interface ISphereShape : IShape
    {
        float IShape.Volume => Mathf.PI * Mathf.Pow(Radius, 3f) * 4f / 3f;
        ICaster IShape.GetCaster() => SphereCaster.Instance;

        public float Radius { get; }
        public Vector3 Offset { get; }
        public Vector3 GetPoint(Transform origin) => origin.TransformPoint(Offset);

        public float GetRadius(Transform origin)
        {
            return Radius * Mathf.Max(origin.lossyScale.z, origin.lossyScale.y, origin.lossyScale.z);
        }

        void IShape.DrawGizmos(Transform origin, Color color)
        {
            var globalPoint = GetPoint(origin);
            var globalRadius = GetRadius(origin);

            UGizmos.DrawSphere(globalPoint, globalRadius, color);
        }
    }
}