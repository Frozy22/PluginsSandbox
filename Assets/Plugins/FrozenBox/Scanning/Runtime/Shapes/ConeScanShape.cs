using System;
using FrozenBox.Trackers;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Scanning
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Scanning", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public sealed class ConeScanShape : ScanShape
    {
        [Min(0f)] public float Range = 20f;
        [Range(0f, 180f)] public float FieldOfView = 90f;

        public override ScanShapeSnapshot Snapshot(in ValueTracker origin) => new()
        {
            Kind = ScanShapeKind.Cone, Pivot = origin.PositionValue, Center = origin.PositionValue,
            Rotation = origin.RotationValue,
            Radius = Mathf.Max(0f, Range), Angle = Mathf.Clamp(FieldOfView, 0f, 180f) * Mathf.Deg2Rad * 0.5f
        };
    }
}