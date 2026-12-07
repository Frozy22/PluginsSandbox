using System.Collections.Generic;
using UnityEngine;

namespace FrozenBox.Domains
{
    /// <summary>
    /// Ready-made <see cref="DomainPointFilter"/>s for objects that stand on the surface at run time (players, props):
    /// the baked surface knows only the NavMesh, so the call site rejects points they occupy.
    /// </summary>
    public static class DomainPointFilters
    {
        /// <summary>
        /// Rejects a point where an upright capsule standing on it (<paramref name="radius"/>, <paramref name="height"/>)
        /// overlaps colliders on <paramref name="layers"/>.
        /// </summary>
        public static DomainPointFilter Clearance(float radius, float height, LayerMask layers,
            QueryTriggerInteraction triggers = QueryTriggerInteraction.Ignore)
        {
            var bottom = Vector3.up * radius;
            var top = Vector3.up * Mathf.Max(radius, height - radius);
            return (ref Vector3 point) => !Physics.CheckCapsule(point + bottom, point + top, radius, layers, triggers);
        }

        /// <summary>
        /// Rejects a point closer than <paramref name="minDistance"/> (XZ) to any of the positions, read at query time;
        /// e.g. the players' positions.
        /// </summary>
        public static DomainPointFilter AwayFrom(IReadOnlyList<Vector3> positions, float minDistance)
        {
            var minSqr = minDistance * minDistance;
            return (ref Vector3 point) =>
            {
                for (var i = 0; i < positions.Count; i++)
                {
                    var dx = positions[i].x - point.x;
                    var dz = positions[i].z - point.z;
                    if (dx * dx + dz * dz < minSqr) return false;
                }

                return true;
            };
        }

        /// <summary>Applies the filters in order; a null filter is skipped. Stops at the first rejection.</summary>
        public static DomainPointFilter? All(params DomainPointFilter?[] filters)
        {
            var list = new List<DomainPointFilter>();
            foreach (var filter in filters)
                if (filter != null)
                    list.Add(filter);
            if (list.Count == 0) return null;
            if (list.Count == 1) return list[0];
            return (ref Vector3 point) =>
            {
                foreach (var filter in list)
                    if (!filter(ref point))
                        return false;
                return true;
            };
        }
    }
}
