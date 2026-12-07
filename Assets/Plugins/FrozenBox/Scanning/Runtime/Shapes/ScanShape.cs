using System;
using FrozenBox.Trackers;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Scanning
{
    /// <summary>Managed authoring data is converted to a blittable snapshot before scheduling Jobs.</summary>
    [MovedFrom(false, sourceNamespace: "FrozenBox.Scanning", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public abstract class ScanShape
    {
        private const int ConeGizmoRimSegments = 32;
        private const int ConeGizmoMeridians = 4;
        private const int ConeGizmoCapSegments = 12;

        [SerializeReference, SerializeReferenceDropdown]
        public ITrackerWrapper? OriginTracker;

        /// <summary>Builds the shape from an already captured pose; implementations must not box the origin.</summary>
        public abstract ScanShapeSnapshot Snapshot(in ValueTracker origin);

        /// <summary>Convenience overload: captures the tracker's current pose, then builds the shape.</summary>
        public ScanShapeSnapshot Snapshot(ITracker origin)
            => Snapshot(new ValueTracker { PositionValue = origin.Position, RotationValue = origin.Rotation });

        public bool TrySnapshot(ITracker defaultOrigin, out ScanShapeSnapshot snapshot)
        {
            snapshot = default;
            var tracker = OriginTracker != null ? OriginTracker.Tracker : defaultOrigin;
            if (!ScanTrackerUtility.TryCapture(tracker, out var pose)) return false;
            snapshot = Snapshot(pose);
            return true;
        }

        /// <summary>Same as the ITracker overload for a default origin that is already captured and valid.</summary>
        public bool TrySnapshot(in ValueTracker defaultOrigin, out ScanShapeSnapshot snapshot)
        {
            snapshot = default;
            if (OriginTracker == null)
            {
                snapshot = Snapshot(defaultOrigin);
                return true;
            }

            if (!ScanTrackerUtility.TryCapture(OriginTracker.Tracker, out var pose)) return false;
            snapshot = Snapshot(pose);
            return true;
        }

        public virtual void DrawGizmos(ITracker origin)
        {
            if (!TrySnapshot(origin, out var shape)) return;
            DrawGizmos(shape);
        }

        internal static void DrawGizmos(ScanShapeSnapshot shape)
        {
            var previous = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(shape.Center, shape.Rotation, Vector3.one);
            if (shape.Kind == ScanShapeKind.Box) Gizmos.DrawWireCube(Vector3.zero, shape.Size * 2f);
            else if (shape.Kind == ScanShapeKind.Sphere) Gizmos.DrawWireSphere(Vector3.zero, shape.Radius);
            else if (shape.Kind == ScanShapeKind.Cone)
            {
                var distance = shape.Radius;
                var rimRadius = distance * Mathf.Sin(shape.Angle);
                var rimDepth = distance * Mathf.Cos(shape.Angle);

                Vector3 Rim(float azimuth) => new Vector3(Mathf.Cos(azimuth) * rimRadius,
                    Mathf.Sin(azimuth) * rimRadius, rimDepth);

                var rimAngleStep = 2f * Mathf.PI / ConeGizmoRimSegments;
                for (var i = 0; i < ConeGizmoRimSegments; i++)
                {
                    Gizmos.DrawLine(Rim(i * rimAngleStep), Rim((i + 1) * rimAngleStep));
                }

                // The distance limit is a spherical cap, not a flat cone base.
                for (var meridian = 0; meridian < ConeGizmoMeridians; meridian++)
                {
                    var azimuth = 2f * Mathf.PI * meridian / ConeGizmoMeridians;
                    Gizmos.DrawLine(Vector3.zero, Rim(azimuth));
                    var previousPoint = Vector3.forward * distance;
                    for (var step = 1; step <= ConeGizmoCapSegments; step++)
                    {
                        var angle = shape.Angle * step / ConeGizmoCapSegments;
                        var point = new Vector3(Mathf.Cos(azimuth) * Mathf.Sin(angle),
                            Mathf.Sin(azimuth) * Mathf.Sin(angle), Mathf.Cos(angle)) * distance;
                        Gizmos.DrawLine(previousPoint, point);
                        previousPoint = point;
                    }
                }
            }
            else
            {
                Gizmos.matrix = Matrix4x4.identity;
                Gizmos.DrawWireSphere(shape.Center, shape.Radius);
                Gizmos.DrawWireSphere(shape.End, shape.Radius);
                var axis = (shape.End - shape.Center).normalized;
                // Choose the less aligned reference axis instead of testing against an arbitrary threshold.
                var referenceAxis = Mathf.Abs(axis.y) < Mathf.Abs(axis.x) ? Vector3.up : Vector3.right;
                var side = Vector3.Cross(axis, referenceAxis).normalized * shape.Radius;
                var perpendicular = Vector3.Cross(axis, side);
                Gizmos.DrawLine(shape.Center + side, shape.End + side);
                Gizmos.DrawLine(shape.Center - side, shape.End - side);
                Gizmos.DrawLine(shape.Center + perpendicular, shape.End + perpendicular);
                Gizmos.DrawLine(shape.Center - perpendicular, shape.End - perpendicular);
            }

            Gizmos.matrix = previous;
        }

        protected static Vector3 Abs(Vector3 value) => new(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
    }
}