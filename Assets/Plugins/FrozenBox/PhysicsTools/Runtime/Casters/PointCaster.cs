using System.Diagnostics;
using System.Linq;
using FrozenBox.PhysicsTools;
using FrozenBox.Utils;
using UGizmo;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace FrozenBox.PhysicsTools
{
    public class PointCaster : Caster<PointCaster, IPointShape>
    {
        public override Vector3 Origin(IPointShape shape, Transform shapeOrigin, CastData castData = new())
        {
            CheckSkinParam(castData);
            return shape.GetPosition(shapeOrigin) + castData.GlobalOffset;
        }

        public override bool Check(IPointShape shape, Transform shapeOrigin, CastData castData = new())
        {
            CheckSkinParam(castData);
            var point = Origin(shape, shapeOrigin, castData);

            var isHit = Physics.CheckSphere(point, Mathf.Epsilon,
                castData.QueryParameters.LayerMask, castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawSphere(point, Mathf.Epsilon, isHit ? TrueColor :  FalseColor);
#endif
            return isHit;
        }

        public override Collider[]? Overlap(IPointShape shape, Transform shapeOrigin, CastData castData = new())
        {
            CheckSkinParam(castData);
            var point = Origin(shape, shapeOrigin, castData);

            var results = Physics.OverlapSphere(point, Mathf.Epsilon,
                castData.QueryParameters.LayerMask, castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawSphere(point, Mathf.Epsilon, results?.IsNotEmpty() ?? false ? TrueColor :  FalseColor);
#endif
            return results;
        }

        public override int OverlapNonAlloc(IPointShape shape, Transform shapeOrigin, Collider[] results,
            CastData castData = new())
        {
            CheckSkinParam(castData);
            var point = Origin(shape, shapeOrigin, castData);

            var hitsCount = Physics.OverlapSphereNonAlloc(point, Mathf.Epsilon, results,
                castData.QueryParameters.LayerMask, castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawSphere(point, Mathf.Epsilon, hitsCount > 0 ? TrueColor :  FalseColor);
#endif
            return hitsCount;
        }

        public override bool Cast(IPointShape shape, Transform shapeOrigin, out RaycastHit hit,
            CastData castData = new())
        {
            CheckSkinParam(castData);
            var point = Origin(shape, shapeOrigin, castData);

            var isHit = Physics.Raycast(point, castData.Direction, out hit, castData.MaxDistance,
                castData.QueryParameters.LayerMask, castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawRaycast(point, castData.Direction, castData.MaxDistance, isHit, hit);
#endif
            return isHit;
        }

        public override RaycastHit[]? CastAll(IPointShape shape, Transform shapeOrigin, CastData castData = new())
        {
            CheckSkinParam(castData);
            var point = Origin(shape, shapeOrigin, castData);

            var hits = Physics.RaycastAll(point, castData.Direction, castData.MaxDistance,
                castData.QueryParameters.LayerMask, castData.QueryParameters.HitTriggers);

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawRaycast(point, castData.Direction, castData.MaxDistance, 
                hits != null && hits.IsNotEmpty(), hits?.FirstOrDefault() ?? default);
#endif

            return hits;
        }

        public override int CastNonAlloc(IPointShape shape, Transform shapeOrigin, RaycastHit[] results,
            CastData castData = new())
        {
            CheckSkinParam(castData);
            var point = Origin(shape, shapeOrigin, castData);

            var hitsCount = Physics.RaycastNonAlloc(point, castData.Direction, results, castData.MaxDistance,
                castData.QueryParameters.LayerMask, castData.QueryParameters.HitTriggers);

            var isHit = hitsCount > 0;

#if CASTER_DRAW_GIZMOS
            UGizmos.DrawRaycast(point, castData.Direction, castData.MaxDistance, 
                isHit, isHit ? results[0] : default);
#endif

            return hitsCount;
        }

        public override void GizmosDrawStay(IPointShape shape, Transform shapeOrigin, Color color,
            CastData castData = new CastData())
        {
            CheckSkinParam(castData);
            var point = Origin(shape, shapeOrigin, castData);
//#if CASTER_DRAW_GIZMOS
            UGizmos.DrawSphere(point, Mathf.Epsilon, color);
//#endif
        }

        public override void GizmosDrawCast(IPointShape shape, Transform shapeOrigin, Color color,
            CastData castData = new CastData())
        {
            CheckSkinParam(castData);
            var point = Origin(shape, shapeOrigin, castData);
//#if CASTER_DRAW_GIZMOS
            UGizmos.DrawRay(point, castData.Direction * castData.MaxDistance, color);
//#endif
        }

        [Conditional("UNITY_EDITOR")]
        private static void CheckSkinParam(CastData castData)
        {
            if (!Mathf.Approximately(castData.Skin, 0f))
                Debug.LogWarning("Skin parameter for PointShape is useless.");
        }
    }
}