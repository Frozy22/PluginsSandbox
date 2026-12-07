#if UNITY_EDITOR
using System.Collections.Generic;
using FrozenBox.Trackers;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FrozenBox.Scanning
{
    /// <summary>Scene-view-only authoring aids. Never queries physics or changes tracker data.</summary>
    internal static class ScanDebugGizmos
    {
        private static GUIStyle? _labelStyle;

        public static void SelectedTargetRanges(Scanner scanner, int scannerIndex, bool showLabels)
        {
            var category = scanner.Category;
            if (category == null || !category.IsValid) return;
            var targets = new HashSet<ScanTarget>();
            foreach (var selected in Selection.gameObjects)
            {
                // Selecting an entity root or one of its tracker children is equally useful.
                foreach (var target in selected.GetComponentsInChildren<ScanTarget>()) targets.Add(target);
                var parent = selected.GetComponentInParent<ScanTarget>();
                if (parent != null) targets.Add(parent);
            }

            var color = Color.Lerp(category.DebugColor, Color.white, 0.55f);
            color.a = 1f;
            foreach (var target in targets)
            {
                if (target.transform.IsChildOf(scanner.EntityRoot) || !target.Accepts(category)
                                                                   || (scanner.TargetLayers &
                                                                       (1 << target.gameObject.layer)) == 0) continue;
                if (!target.TryGetRangeMultiplier(category, out var multiplier))
                {
                    Marker(target.Anchor, color, showLabels
                        ? category.name + " → " + target.name
                          + " / no available range"
                        : null, scannerIndex * 0.26f);
                    continue;
                }

                using var scope = new Handles.DrawingScope(color, Matrix4x4.identity);
                multiplier *= scanner.EnvironmentRangeMultiplier;
                if (scanner.TryGetOrigin(out var origin)) Handles.DrawDottedLine(origin.Position, target.Anchor, 5f);
                for (var i = 0; i < scanner.Shapes.Count; i++)
                {
                    var shape = scanner.Shapes[i];
                    if (shape == null || !shape.TrySnapshot(scanner.Origin, out var baseline)) continue;
                    var effective = ScaleRange(baseline, multiplier);
                    var previousColor = Gizmos.color;
                    try
                    {
                        Gizmos.color = color;
                        ScanShape.DrawGizmos(effective);
                    }
                    finally
                    {
                        Gizmos.color = previousColor;
                    }

                    var point = effective.Kind == ScanShapeKind.Box
                        ? effective.Center + effective.Rotation * Vector3.right * effective.Size.x
                        : effective.Kind == ScanShapeKind.Capsule
                            ? effective.End + (effective.End - effective.Center).normalized * effective.Radius
                            : effective.Center + effective.Rotation * Vector3.forward * effective.Radius;
                    var dimensions = effective.Kind == ScanShapeKind.Box
                        ? $"size {baseline.Size * 2f} → {effective.Size * 2f} m"
                        : $"R {baseline.Radius:0.##} → {effective.Radius:0.##} m";
                    Marker(point, color,
                        showLabels
                            ? $"{category.name} → {target.name} / #{i + 1}: {dimensions} · ×{multiplier:0.##}"
                            : null,
                        (scannerIndex + i) * 0.26f);
                }
            }
        }

        // Same scaling as the Jobs test (ScanShapeSnapshot.ContainsScaled): around the shape's own origin.
        internal static ScanShapeSnapshot ScaleRange(ScanShapeSnapshot shape, float multiplier) =>
            shape.Scaled(multiplier);

        public static void Marker(Vector3 position, Color color, string? label = null, float labelOffset = 0f)
        {
            var previousDepth = Handles.zTest;
            try
            {
                using var scope = new Handles.DrawingScope(color, Matrix4x4.identity);
                Handles.zTest = CompareFunction.Always;
                var size = HandleUtility.GetHandleSize(position);
                Handles.SphereHandleCap(0, position, Quaternion.identity, size * 0.12f, EventType.Repaint);
                var camera = SceneView.currentDrawingSceneView?.camera;
                Handles.DrawWireDisc(position, camera != null ? camera.transform.forward : Vector3.up, size * 0.1f);
                if (string.IsNullOrEmpty(label)) return;
                _labelStyle ??= new GUIStyle(EditorStyles.helpBox)
                {
                    fontStyle = FontStyle.Bold, wordWrap = false, fixedHeight = 18f,
                    padding = new RectOffset(4, 4, 1, 1)
                };
                _labelStyle.normal.textColor = color;
                var labelUp = camera != null ? camera.transform.up : Vector3.up;
                Handles.Label(position + labelUp * (size * (0.15f + labelOffset)), label, _labelStyle);
            }
            finally
            {
                Handles.zTest = previousDepth;
            }
        }

        public static void Tracker(ITracker? tracker, Vector3 source, Color color)
        {
            if (!ScanTrackerUtility.TryCapture(tracker, out var pose))
            {
                Marker(source, new Color(1f, 0.35f, 0.25f));
                return;
            }

            var previousDepth = Handles.zTest;
            try
            {
                using var scope = new Handles.DrawingScope(color, Matrix4x4.identity);
                Handles.zTest = CompareFunction.Always;
                Handles.DrawDottedLine(source, pose.Position, 4f);
                Marker(pose.Position, color);
                var length = HandleUtility.GetHandleSize(pose.Position) * 0.5f;
                Axis(pose, Vector3.right, length * 0.6f, Color.red);
                Axis(pose, Vector3.up, length * 0.6f, Color.green);
                Axis(pose, Vector3.forward, length, Color.blue);
            }
            finally
            {
                Handles.zTest = previousDepth;
            }
        }

        private static void Axis(ValueTracker pose, Vector3 axis, float length, Color color)
        {
            Handles.color = color;
            Handles.DrawAAPolyLine(3f, pose.Position, pose.Position + pose.Rotation * axis * length);
            if (axis == Vector3.forward)
                Handles.ConeHandleCap(0, pose.Position + pose.Rotation * axis * length,
                    pose.Rotation, length * 0.25f, EventType.Repaint);
        }
    }
}
#endif