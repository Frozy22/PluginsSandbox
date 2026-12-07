using System.Linq;
using FrozenBox.Utils;
using UGizmo;
using UnityEngine;

namespace FrozenBox.PhysicsTools
{
    public class CapsuleCaster : Caster<CapsuleCaster, ICapsuleShape>
    {
        public override Vector3 Origin(ICapsuleShape shape, Transform shapeOrigin, CastData castData = new())
            => shape.GetCenterPoint(shapeOrigin) + castData.GlobalOffset;

        public (Vector3 topPoint, Vector3 downPoint) Origins(ICapsuleShape shape, Transform shapeOrigin,
            CastData castData = new())
        {
            var topPoint = shape.GetTopPoint(shapeOrigin) + castData.GlobalOffset;
            var downPoint = shape.GetDownPoint(shapeOrigin) + castData.GlobalOffset;
            return (topPoint, downPoint);
        }

        public override bool Check(ICapsuleShape shape, Transform shapeOrigin, CastData castData = new())
        {
            var (topPoint, downPoint) = Origins(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

            var isHit = Physics.CheckCapsule(topPoint, downPoint, radius,
                castData.QueryParameters.LayerMask, castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawCapsule(topPoint, downPoint, radius, isHit ? TrueColor :  FalseColor);
#endif
            return isHit;
        }

        public override Collider[]? Overlap(ICapsuleShape shape, Transform shapeOrigin, CastData castData = new())
        {
            var (topPoint, downPoint) = Origins(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

            var results = Physics.OverlapCapsule(topPoint, downPoint, radius,
                castData.QueryParameters.LayerMask, castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawCapsule(topPoint, downPoint, radius, results?.IsNotEmpty() ?? false ? TrueColor :  FalseColor);
#endif
            return results;
        }

        public override int OverlapNonAlloc(ICapsuleShape shape, Transform shapeOrigin, Collider[] results,
            CastData castData = new())
        {
            var (topPoint, downPoint) = Origins(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

            var hitsCount = Physics.OverlapCapsuleNonAlloc(topPoint, downPoint, radius, results,
                castData.QueryParameters.LayerMask, castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawCapsule(topPoint, downPoint, radius, hitsCount > 0 ? TrueColor :  FalseColor);
#endif
            return hitsCount;
        }

        public override bool Cast(ICapsuleShape shape, Transform shapeOrigin, out RaycastHit hit,
            CastData castData = new())
        {
            var (topPoint, downPoint) = Origins(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

            var isHit = Physics.CapsuleCast(topPoint, downPoint, radius, castData.Direction,
                out hit, castData.MaxDistance, castData.QueryParameters.LayerMask,
                castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawCapsuleCast(topPoint, downPoint, radius, castData.Direction, castData.MaxDistance, isHit, hit);
#endif
            return isHit;
        }

        public override RaycastHit[]? CastAll(ICapsuleShape shape, Transform shapeOrigin, CastData castData = new())
        {
            var (topPoint, downPoint) = Origins(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

            var hits = Physics.CapsuleCastAll(topPoint, downPoint, radius, castData.Direction,
                castData.MaxDistance, castData.QueryParameters.LayerMask, castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawCapsuleCast(topPoint, downPoint, radius, castData.Direction, castData.MaxDistance, 
                hits != null && hits.IsNotEmpty(), hits?.FirstOrDefault() ?? default);
#endif

            return hits;
        }

        public override int CastNonAlloc(ICapsuleShape shape, Transform shapeOrigin, RaycastHit[] results,
            CastData castData = new())
        {
            var (topPoint, downPoint) = Origins(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

            var hitsCount = Physics.CapsuleCastNonAlloc(topPoint, downPoint, radius, castData.Direction,
                results, castData.MaxDistance, castData.QueryParameters.LayerMask,
                castData.QueryParameters.HitTriggers);

            var isHit = hitsCount > 0;

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawCapsuleCast(topPoint, downPoint, radius, castData.Direction, castData.MaxDistance, 
                isHit, isHit ? results[0] : default);
#endif

            return hitsCount;
        }

        public override void GizmosDrawStay(ICapsuleShape shape, Transform shapeOrigin, Color color,
            CastData castData = new CastData())
        {
            var (topPoint, downPoint) = Origins(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

//#if CASTER_DRAW_GIZMOS
            UGizmos.DrawCapsule(topPoint, downPoint, radius, color);
//#endif
        }

        public override void GizmosDrawCast(ICapsuleShape shape, Transform shapeOrigin, Color color,
            CastData castData = new CastData())
        {
            var (topPoint, downPoint) = Origins(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

//#if CASTER_DRAW_GIZMOS
            UGizmosExtensions.DrawCapsuleCast(topPoint, downPoint, radius, castData.Direction, castData.MaxDistance,
                color);
//#endif
        }
    }
}