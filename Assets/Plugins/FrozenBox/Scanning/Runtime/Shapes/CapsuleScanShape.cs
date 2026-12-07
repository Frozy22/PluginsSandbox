using System;
using FrozenBox.PhysicsTools;
using FrozenBox.Trackers;
using FrozenBox.Utils;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Scanning
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Scanning", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public sealed class CapsuleScanShape : ScanShape
    {
        [Min(0f)] public float Radius = 2f;
        [Min(0f)] public float Height = 10f;
        public Axis Direction = Axis.AxisY;
        public CapsuleAttach Attach;

        public override ScanShapeSnapshot Snapshot(in ValueTracker origin)
        {
            ICapsuleShape shape = new CapsuleShape
            {
                Radius = Mathf.Max(0f, Radius), Height = Mathf.Max(Mathf.Max(0f, Radius) * 2f, Height),
                Direction = Direction, Attach = Attach
            };
            // Same as ITracker.TransformPoint, without boxing the origin to reach the default interface method.
            // The origin is the attach point: range multipliers scale the capsule around it without moving it.
            return new ScanShapeSnapshot
            {
                Kind = ScanShapeKind.Capsule, Pivot = origin.PositionValue,
                Center = origin.PositionValue + origin.RotationValue * shape.TopPoint,
                End = origin.PositionValue + origin.RotationValue * shape.DownPoint,
                Rotation = origin.RotationValue, Radius = shape.Radius
            };
        }
    }
}