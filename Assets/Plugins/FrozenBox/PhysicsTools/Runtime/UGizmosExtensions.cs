using FrozenBox.Utils;
using UGizmo;
using UGizmo.Internal.Utility;
using Unity.Mathematics;
using UnityEngine;

namespace FrozenBox.PhysicsTools
{
    internal static class UGizmosExtensions
    {
        private static readonly float darkRate = 0.8f;
        private static readonly float pointRadius = 0.08f;
        private static readonly float alphaRate = 0.3f;

        /// <summary>
        /// Draws a CapsuleCast visualizer.
        /// </summary>
        /// <param name="point1"></param>
        /// <param name="point2"></param>
        /// <param name="radius"></param>
        /// <param name="direction"></param>
        /// <param name="maxDistance"></param>
        /// <param name="color"></param>
        public static void DrawCapsuleCast(Vector3 point1,
            Vector3 point2,
            float radius,
            Vector3 direction,
            float maxDistance,
            Color color)
        {
            float3 diff = point2 - point1;
            Vector3 origin = point1 + (Vector3)diff * 0.5f;

            DrawShapeCast(origin, direction, maxDistance, color, out Vector3 target);

            GizmoUtility.LengthAndNormalize(diff, out float length, out float3 normal);
            float height = length + radius * 2f;
            UGizmos.DrawWireCapsule(origin, normal, height, radius, color);
            UGizmos.DrawWireCapsule(target, normal, height, radius, color);

            color.a *= alphaRate;
            UGizmos.DrawCapsule(origin, normal, height, radius, color);
            UGizmos.DrawCapsule(target, normal, height, radius, color);
        }

        /// <summary>
        /// Draws a SphereCast visualizer.
        /// </summary>
        /// <param name="origin"></param>
        /// <param name="radius"></param>
        /// <param name="direction"></param>
        /// <param name="maxDistance"></param>
        /// <param name="isHit"></param>
        /// <param name="hitInfo"></param>
        public static void DrawSphereCast(Vector3 origin,
            float radius,
            Vector3 direction,
            float maxDistance,
            Color color)
        {
            DrawShapeCast(origin, direction, maxDistance, color, out Vector3 target);

            UGizmos.DrawWireSphere(origin, radius, color);
            UGizmos.DrawWireSphere(target, radius, color);

            color.a *= alphaRate;
            UGizmos.DrawSphere(origin, radius, color);
            UGizmos.DrawSphere(target, radius, color);
        }

        private static void DrawShapeCast(Vector3 origin, Vector3 direction, float maxDistance, Color color,
            out Vector3 target)
        {
            Color darkColor = (color * darkRate).WithAlpha(color.a);

            target = origin + direction * maxDistance;
            UGizmos.DrawFacingWireArrow(origin, target, color, 0.2f, 0.1f);
            UGizmos.DrawPoint(origin, pointRadius, darkColor);
            UGizmos.DrawPoint(target, pointRadius, darkColor);
        }
    }
}