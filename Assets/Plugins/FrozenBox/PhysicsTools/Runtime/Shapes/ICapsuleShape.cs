using System;
using FrozenBox.Utils;
using UGizmo;
using UnityEngine;
using UnityEngine.Assertions;

namespace FrozenBox.PhysicsTools
{
    public interface ICapsuleShape : IShape
    {
        float IShape.Volume => Mathf.PI * Radius * Radius * (Height - Radius * 2 + Radius * 4f / 3f);
        ICaster IShape.GetCaster() => CapsuleCaster.Instance;

        public float Radius { get; }
        public float Height { get; }
        public Vector3 Offset { get; }
        public CapsuleAttach Attach { get; }
        public Axis Direction { get; }

        public Vector3 TopPoint => CalculateTopPoint(this);
        public Vector3 DownPoint => CalculateDownPoint(this);
        public Vector3 CenterPoint => CalculateCenterPoint(this);
        public Vector3 GetTopPoint(Transform origin) => origin.TransformPoint(TopPoint);
        public Vector3 GetDownPoint(Transform origin) => origin.TransformPoint(DownPoint);
        public Vector3 GetCenterPoint(Transform origin) => origin.TransformPoint(CenterPoint);

        public float GetRadius(Transform origin)
        {
            return Radius * Direction switch
            {
                Axis.AxisX or Axis.AxisMinusX => Mathf.Max(origin.lossyScale.y, origin.lossyScale.z),
                Axis.AxisY or Axis.AxisMinusY => Mathf.Max(origin.lossyScale.x, origin.lossyScale.z),
                Axis.AxisZ or Axis.AxisMinusZ => Mathf.Max(origin.lossyScale.y, origin.lossyScale.x),
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public float GetHeight(Transform origin)
        {
            return Height * Direction switch
            {
                Axis.AxisX or Axis.AxisMinusX => origin.lossyScale.x,
                Axis.AxisY or Axis.AxisMinusY => origin.lossyScale.y,
                Axis.AxisZ or Axis.AxisMinusZ => origin.lossyScale.z,
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        void IShape.DrawGizmos(Transform origin, Color color)
        {
            var globalTopPoint = GetTopPoint(origin);
            var globalDownPoint = GetDownPoint(origin);
            var globalRadius = GetRadius(origin);

            UGizmos.DrawCapsule(globalTopPoint, globalDownPoint, globalRadius, color);
        }

        public static Vector3 CalculateTopPoint(ICapsuleShape capsule)
        {
            var direction = capsule.Direction.ToVector();
            var topPoint = capsule.Attach switch
            {
                CapsuleAttach.Center => direction * (capsule.Height * 0.5f - capsule.Radius),
                CapsuleAttach.Top => -direction * capsule.Radius,
                CapsuleAttach.Down => direction * (capsule.Height - capsule.Radius),
                _ => throw new ArgumentOutOfRangeException()
            };

            topPoint += capsule.Offset;
            return topPoint;
        }

        public static Vector3 CalculateDownPoint(ICapsuleShape capsule)
        {
            var direction = capsule.Direction.ToVector();
            var downPoint = capsule.Attach switch
            {
                CapsuleAttach.Center => -direction * (capsule.Height * 0.5f - capsule.Radius),
                CapsuleAttach.Top => -direction * (capsule.Height - capsule.Radius),
                CapsuleAttach.Down => direction * capsule.Radius,
                _ => throw new ArgumentOutOfRangeException()
            };

            downPoint += capsule.Offset;
            return downPoint;
        }

        public static Vector3 CalculateCenterPoint(ICapsuleShape capsule)
        {
            var direction = capsule.Direction.ToVector();
            var centerPoint = capsule.Attach switch
            {
                CapsuleAttach.Center => Vector3.zero,
                CapsuleAttach.Top => -direction * (capsule.Height * 0.5f),
                CapsuleAttach.Down => direction * (capsule.Height * 0.5f),
                _ => throw new ArgumentOutOfRangeException()
            };

            centerPoint += capsule.Offset;
            return centerPoint;
        }
    }
}