using System;
using System.Collections.Generic;
using System.Linq;
using FrozenBox.PhysicsTools.CastFilters;
using FrozenBox.Utils;
using JetBrains.Annotations;
using UnityEngine;
using UnityEngine.Assertions;

namespace FrozenBox.PhysicsTools
{
    public static class Utilities
    {
        public static ContactPoint GetNearestContact(this Collision collision, Vector3 toPos,
            out float nearestDistanceSqr)
        {
            ContactPoint nearestContact = default;
            nearestDistanceSqr = float.PositiveInfinity;

            foreach (var contact in collision.contacts)
            {
                var contactRadiusSqr = (contact.point - toPos).sqrMagnitude;

                if (contactRadiusSqr < nearestDistanceSqr)
                {
                    nearestContact = contact;
                    nearestDistanceSqr = contactRadiusSqr;
                }
            }

            return nearestContact;
        }

#if HAS_NETCODE_GO
        public static NetCollisionData ToCollisionData(this ContactPoint contactPoint)
        {
            return NetCollisionData.FromContact(contactPoint);
        }

        public static NetCollisionData ToCollisionData(this RaycastHit raycastHit)
        {
            return NetCollisionData.FromHit(raycastHit);
        }

        public static NetExpandedCollisionData ToExpandedCollisionData(this ContactPoint contactPoint,
            bool requiredSelfCollider = false, bool requiredOtherCollider = false)
        {
            return NetExpandedCollisionData.FromContact(contactPoint, requiredSelfCollider, requiredOtherCollider);
        }

        public static NetExpandedCollisionData ToExpandedCollisionData(this RaycastHit raycastHit,
            bool requiredOtherCollider = false, Collider? selfCollider = null)
        {
            return NetExpandedCollisionData.FromHit(raycastHit, requiredOtherCollider, selfCollider);
        }
#endif

        public static IEnumerable<RaycastHit> ExcludeBodies(this IEnumerable<RaycastHit> raycastHits,
            int hitsCount = int.MaxValue, params Transform[] ignoringBodies)
        {
            return raycastHits.Take(hitsCount).Where(hit => !ignoringBodies.Contains(hit.transform));
            /*if (hitsCount == 0) yield break;

            var index = 0;
            foreach (var hit in raycastHits) {
                if (!ignoringBodies.Contains(hit.transform)) yield return hit;
                if (++index >= hitsCount) break;
            }*/
        }

        public static IEnumerable<RaycastHit> ExcludeBodies(this IEnumerable<RaycastHit> raycastHits,
            Transform parentBody, int hitsCount = int.MaxValue)
        {
            return raycastHits.Take(hitsCount)
                .Where(hit => !hit.transform.FindParentInHierarchy(parentBody) && hit.transform != parentBody);
            /*if (hitsCount == 0) yield break;

            var index = 0;
            foreach (var hit in raycastHits) {
                if (hit.transform.FindParentInHierarchy(parentBody) == false && hit.transform != parentBody)
                    yield return hit;

                if (++index >= hitsCount) break;
            }*/
        }

        public static IEnumerable<RaycastHit> ExcludeBodies(this IEnumerable<RaycastHit> raycastHits,
            Rigidbody parentBody, int hitsCount = int.MaxValue)
        {
            return raycastHits.Take(hitsCount).Where(hit => hit.collider.attachedRigidbody != parentBody);
            /*if (hitsCount == 0) yield break;

            var index = 0;
            foreach (var hit in raycastHits) {
                if (hit.collider.attachedRigidbody != parentBody) yield return hit;
                if (++index >= hitsCount) break;
            }*/
        }

        public static IEnumerable<RaycastHit> IncludeBodies(this IEnumerable<RaycastHit> raycastHits,
            int hitsCount = int.MaxValue, params Transform[] requiredBodies)
        {
            return raycastHits.Take(hitsCount).Where(hit => requiredBodies.Contains(hit.transform));
            /*if (hitsCount == 0) yield break;

            var index = 0;
            foreach (var hit in raycastHits) {
                if (requiredBodies.Contains(hit.transform)) yield return hit;
                if (++index >= hitsCount) break;
            }*/
        }

        public static IEnumerable<RaycastHit> IncludeBodies(this IEnumerable<RaycastHit> raycastHits,
            Transform parentBody, int hitsCount = int.MaxValue)
        {
            return raycastHits.Take(hitsCount)
                .Where(hit => hit.transform.FindParentInHierarchy(parentBody) || hit.transform == parentBody);
            /*if (hitsCount == 0) yield break;

            var index = 0;
            foreach (var hit in raycastHits) {
                if (hit.transform.FindParentInHierarchy(parentBody) || hit.transform == parentBody)
                    yield return hit;

                if (++index >= hitsCount) break;
            }*/
        }

        public static IEnumerable<RaycastHit> IncludeBodies(this IEnumerable<RaycastHit> raycastHits,
            Rigidbody parentBody, int hitsCount = int.MaxValue)
        {
            return raycastHits.Take(hitsCount).Where(hit => hit.collider.attachedRigidbody == parentBody);
            /*if (hitsCount == 0) yield break;

            var index = 0;
            foreach (var hit in raycastHits) {
                if (hit.collider.attachedRigidbody == parentBody) yield return hit;
                if (++index >= hitsCount) break;
            }*/
        }

        public static IEnumerable<RaycastHit> Filter(this IEnumerable<RaycastHit> raycastHits, ICastHitFilter filter,
            int hitsCount = int.MaxValue)
        {
            Assert.IsNotNull(filter);
            return raycastHits.Take(hitsCount).Where(filter.CanPass);

            /*if (hitsCount == 0) yield break;

            var index = 0;
            foreach (var hit in raycastHits) {
                if (filter.CanPass(hit)) yield return hit;
                if (++index >= hitsCount) break;
            }*/
        }

        public static IEnumerable<RaycastHit> Filter(this IEnumerable<RaycastHit> raycastHits,
            Func<RaycastHit, bool> filter, int hitsCount = int.MaxValue)
        {
            Assert.IsNotNull(filter);
            return raycastHits.Take(hitsCount).Where(filter);

            /*if (hitsCount == 0) yield break;

            var index = 0;
            foreach (var hit in raycastHits) {
                if (filter.Invoke(hit)) yield return hit;
                if (++index >= hitsCount) break;
            }*/
        }

        public static IEnumerable<(RaycastHit hit, T component)> WithComponent<T>(
            this IEnumerable<RaycastHit> raycastHits, int hitsCount = int.MaxValue)
        {
            return raycastHits.Take(hitsCount)
                .Select(hit => (hit, hit.collider.gameObject.GetComponent<T>()))
                .Where(pair => pair.Item2 != null);

            /*if (hitsCount == 0)
                yield break;

            var index = 0;

            foreach (var hit in raycastHits)
            {
                if (hit.collider.gameObject.TryGetComponent<T>(out var component))
                    yield return (hit, component);

                if (++index >= hitsCount)
                    break;
            }*/
        }
    }
}