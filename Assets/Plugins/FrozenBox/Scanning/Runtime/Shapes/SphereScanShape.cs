using System;
using FrozenBox.Trackers;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Scanning
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Scanning", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public sealed class SphereScanShape : ScanShape
    {
        [Min(0f)] public float Radius = 10f;

        public override ScanShapeSnapshot Snapshot(in ValueTracker origin) => new()
        {
            Kind = ScanShapeKind.Sphere, Pivot = origin.PositionValue, Center = origin.PositionValue,
            Rotation = origin.RotationValue, Radius = Mathf.Max(0f, Radius)
        };
    }
}