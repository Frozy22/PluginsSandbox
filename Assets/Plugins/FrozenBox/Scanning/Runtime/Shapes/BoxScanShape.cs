using System;
using FrozenBox.Trackers;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Scanning
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Scanning", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public sealed class BoxScanShape : ScanShape
    {
        public Vector3 Size = Vector3.one * 10f;

        public override ScanShapeSnapshot Snapshot(in ValueTracker origin) => new()
        {
            Kind = ScanShapeKind.Box, Pivot = origin.PositionValue, Center = origin.PositionValue,
            Rotation = origin.RotationValue, Size = Abs(Size) * 0.5f
        };
    }
}