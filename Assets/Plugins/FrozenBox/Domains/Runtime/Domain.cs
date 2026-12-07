using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using FrozenBox.Utils;
using FrozenBox.Utils.Runtime;
using UnityEngine;
using Random = UnityEngine.Random;

namespace FrozenBox.Domains
{
    public class Domain : MonoBehaviour
    {
        [SerializeField] private ReadonlyList<Collider> _includeBoundsColliders = null!;

        [SerializeField] private ReadonlyList<Collider> _excludeBoundsColliders = null!;

        [SerializeField] private LayerMask _includeCollisions = 0;
        [SerializeField] private LayerMask _excludeCollisions = 0;
        [SerializeField] private bool _canBuildOctree = false;
        [SerializeField] private int _maxOctreeDepth = DomainOctree.DefaultMaxDepth;

        [field: SerializeField, ReadOnly] public Bounds IncludeBounds { get; private set; }

        [field: SerializeField, ReadOnly] public Bounds ExcludeBounds { get; private set; }

        public ReadonlyList<Collider> IncludeBoundsColliders => _includeBoundsColliders;
        public ReadonlyList<Collider> ExcludeBoundsColliders => _excludeBoundsColliders;

        [field: SerializeReference, ReadOnly] public DomainOctree? Octree { get; private set; }

        public Vector3 RandomPointInBounds()
        {
            return new Vector3(Random.Range(IncludeBounds.min.x, IncludeBounds.max.x),
                Random.Range(IncludeBounds.min.y, IncludeBounds.max.y),
                Random.Range(IncludeBounds.min.z, IncludeBounds.max.z));
        }

        public Vector3? RandomPoint(int iterations = 30)
        {
            var loopLimiter = LoopLimiter.New(iterations);
            while (loopLimiter.Next())
            {
                var point = RandomPointInBounds();
                if (Contains(point)) return point;
            }

            return null;
        }

        public bool Contains(Vector3 point)
        {
            if (_canBuildOctree)
            {
                FrAssert.IsNotNull(Octree);
                return Octree.Contains(point);
            }

            // Loops, not LINQ: every world item calls this several times a second (ItemWashAshore).
            if (!IncludeBounds.Contains(point)) return false;
            if (!AnyContains(_includeBoundsColliders, point)) return false;

            if (!ExcludeBounds.Contains(point)) return true;
            return !AllContain(_excludeBoundsColliders, point);
        }

        private static bool AnyContains(IReadOnlyList<Collider> colliders, Vector3 point)
        {
            for (var i = 0; i < colliders.Count; i++)
                if (colliders[i].ClosestPoint(point) == point)
                    return true;
            return false;
        }

        private static bool AllContain(IReadOnlyList<Collider> colliders, Vector3 point)
        {
            for (var i = 0; i < colliders.Count; i++)
                if (colliders[i].ClosestPoint(point) != point)
                    return false;
            return true;
        }

        private void Awake()
        {
            IncludeBounds = CalculateBounds(_includeBoundsColliders);
            ExcludeBounds = CalculateBounds(_excludeBoundsColliders);
            Octree = _canBuildOctree ? new DomainOctree(this, _maxOctreeDepth) : null;
        }

        private Bounds CalculateBounds(IReadOnlyList<Collider> boundsColliders)
        {
            if (boundsColliders.Count == 0) return new Bounds();
            var bounds = boundsColliders[0].bounds;

            for (var i = 1; i < boundsColliders.Count; i++)
                bounds.Encapsulate(boundsColliders[i].bounds);

            return bounds;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (_canDrawOctreeGizmos && Octree != null)
                Octree.DrawGizmos(Color.chartreuse.WithAlpha(0.3f), Color.brown);
        }

        [SerializeField] private bool _canDrawOctreeGizmos = false;

        private const string IncludeName = "Include";
        private const string ExcludeName = "Exclude";

        public void Editor_Bake()
        {
            if (!gameObject.isStatic)
            {
                Debug.LogError($"{nameof(Domain)}: Spreader required static flag. Canceled Baking!");
                return;
            }

            var includeBoundsColliders = new List<Collider>();
            var excludeBoundsColliders = new List<Collider>();

            var includeContainer = transform.Find(IncludeName)?.gameObject;
            includeContainer ??= new GameObject(IncludeName).WithParent(transform, false);
            includeContainer.layer = gameObject.layer;
            includeContainer.isStatic = true;
            includeBoundsColliders.AddRange(includeContainer.GetComponentsInChildren<Collider>());

            var excludeContainer = transform.Find(ExcludeName)?.gameObject;
            excludeContainer ??= new GameObject(ExcludeName).WithParent(transform, false);
            excludeContainer.layer = gameObject.layer;
            excludeContainer.isStatic = true;
            excludeBoundsColliders.AddRange(excludeContainer.GetComponentsInChildren<Collider>());

            _includeBoundsColliders = new(includeBoundsColliders);
            _excludeBoundsColliders = new(excludeBoundsColliders);
            OnValidate();

            Awake();
            EditorUtils.SetDirty(this);
        }

        private void OnValidate()
        {
            ValidateBoundsColliders(_includeBoundsColliders);
            ValidateBoundsColliders(_excludeBoundsColliders);
        }

        private void ValidateBoundsColliders(IReadOnlyList<Collider> boundsColliders)
        {
            if (!gameObject.isStatic)
                Debug.LogError($"{nameof(Domain)}: Spreader required static flag.");

            foreach (var boundsCollider in boundsColliders)
            {
                if (boundsCollider == null)
                {
                    Debug.LogError($"{nameof(Domain)}: bounds collider is null!");
                    continue;
                }

                if (boundsCollider is MeshCollider { convex: false } meshCollider)
                    Debug.LogError($"{nameof(Domain)}: MeshCollider {meshCollider} required convex topology.");

                if (!boundsCollider.gameObject.isStatic)
                    Debug.LogError($"{nameof(Domain)}: Collider {boundsCollider} required static flag.");

                boundsCollider.isTrigger = true;
                boundsCollider.gameObject.layer = gameObject.layer;
                boundsCollider.includeLayers = _includeCollisions;
                boundsCollider.excludeLayers = _excludeCollisions;
            }
        }
#endif
    }
}