using UGizmo;
using UnityEngine;

namespace FrozenBox.PhysicsTools
{
    public class SphereCaster : Caster<SphereCaster, ISphereShape>
    {
        public override Vector3 Origin(ISphereShape shape, Transform shapeOrigin, CastData castData = new())
            => shape.GetPoint(shapeOrigin) + castData.GlobalOffset;

        public override bool Check(ISphereShape shape, Transform shapeOrigin, CastData castData = new())
        {
            var point = Origin(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

            var isHit = Physics.CheckSphere(point, radius,
                castData.QueryParameters.LayerMask, castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawSphere(point, radius, isHit ? TrueColor :  FalseColor);
#endif
            return isHit;
        }

        public override Collider[]? Overlap(ISphereShape shape, Transform shapeOrigin, CastData castData = new())
        {
            var point = Origin(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

            var results = Physics.OverlapSphere(point, radius,
                castData.QueryParameters.LayerMask, castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawSphere(point, radius, results?.IsNotEmpty() ?? false ? TrueColor :  FalseColor);
#endif
            return results;
        }

        public override int OverlapNonAlloc(ISphereShape shape, Transform shapeOrigin, Collider[] results,
            CastData castData = new())
        {
            var point = Origin(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

            var hitsCount = Physics.OverlapSphereNonAlloc(point, radius, results,
                castData.QueryParameters.LayerMask, castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawSphere(point, radius, hitsCount > 0 ? TrueColor :  FalseColor);
#endif
            return hitsCount;
        }

        public override bool Cast(ISphereShape shape, Transform shapeOrigin, out RaycastHit hit,
            CastData castData = new())
        {
            var point = Origin(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

            var isHit = Physics.SphereCast(point, radius, castData.Direction,
                out hit, castData.MaxDistance, castData.QueryParameters.LayerMask,
                castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawSphereCast(point, radius, castData.Direction, castData.MaxDistance, isHit, hit);
#endif
            return isHit;
        }

        public override RaycastHit[]? CastAll(ISphereShape shape, Transform shapeOrigin, CastData castData = new())
        {
            var point = Origin(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

            var hits = Physics.SphereCastAll(point, radius, castData.Direction,
                castData.MaxDistance, castData.QueryParameters.LayerMask, castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawSphereCast(point, radius, castData.Direction, castData.MaxDistance, 
                hits != null && hits.IsNotEmpty(), hits?.FirstOrDefault() ?? default);
#endif

            return hits;
        }

        public override int CastNonAlloc(ISphereShape shape, Transform shapeOrigin, RaycastHit[] results,
            CastData castData = new())
        {
            var point = Origin(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

            var hitsCount = Physics.SphereCastNonAlloc(point, radius, castData.Direction,
                results, castData.MaxDistance, castData.QueryParameters.LayerMask,
                castData.QueryParameters.HitTriggers);

            var isHit = hitsCount > 0;

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawSphereCast(point, radius, castData.Direction, castData.MaxDistance, 
                isHit, isHit ? results[0] : default);
#endif

            return hitsCount;
        }

        public override void GizmosDrawStay(ISphereShape shape, Transform shapeOrigin, Color color,
            CastData castData = new CastData())
        {
            var point = Origin(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

//#if CASTER_DRAW_GIZMOS
            UGizmos.DrawSphere(point, radius, color);
//#endif
        }

        public override void GizmosDrawCast(ISphereShape shape, Transform shapeOrigin, Color color,
            CastData castData = new CastData())
        {
            var point = Origin(shape, shapeOrigin, castData);
            var radius = shape.GetRadius(shapeOrigin) + castData.Skin;

//#if CASTER_DRAW_GIZMOS
            UGizmosExtensions.DrawSphereCast(point, radius, castData.Direction, castData.MaxDistance, color);
//#endif
        }
    }
}