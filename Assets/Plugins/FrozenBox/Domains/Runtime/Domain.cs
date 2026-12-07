using System;
using System.Collections.Generic;
using FrozenBox.Utils;
using UnityEngine;
using UnityEngine.Serialization;
using Random = UnityEngine.Random;

namespace FrozenBox.Domains
{
    /// <summary>
    /// A volume made of convex trigger colliders: inside any include collider and outside every exclude one.
    /// <see cref="Contains"/> uses a baked <see cref="DomainOctree"/> when enabled; random walkable points come from
    /// a <see cref="DomainSurface"/> on the same GameObject.
    /// </summary>
    [DisallowMultipleComponent]
    public class Domain : MonoBehaviour
    {
        [SerializeField] private ReadonlyList<Collider> _includeBoundsColliders = new();

        [SerializeField] private ReadonlyList<Collider> _excludeBoundsColliders = new();

        [SerializeField] private LayerMask _includeCollisions = 0;
        [SerializeField] private LayerMask _excludeCollisions = 0;

        [SerializeField, FormerlySerializedAs("_canBuildOctree")]
        [Tooltip("Answer Contains with the baked octree. Without it every query tests the colliders.")]
        private bool _useOctree = true;

        [SerializeField, Range(0, DomainOctree.MaxDepthLimit)]
        [Tooltip("Octree subdivision depth: leaf size is the largest bounds side / 2^depth.")]
        private int _maxOctreeDepth = DomainOctree.DefaultMaxDepth;

        [SerializeField]
        [Tooltip("The bounds colliders are generated or moved while the level loads: rebuild the octree at load " +
                 "without the stale-bake warning.")]
        private bool _collidersChangeAtLoad;

        [SerializeField, HideInInspector] private DomainOctree _octree = new();

        [field: SerializeField, ReadOnly] public Bounds IncludeBounds { get; private set; }

        [field: SerializeField, ReadOnly] public Bounds ExcludeBounds { get; private set; }

        public ReadonlyList<Collider> IncludeBoundsColliders => _includeBoundsColliders;
        public ReadonlyList<Collider> ExcludeBoundsColliders => _excludeBoundsColliders;

        /// <summary>The containment octree; not built when <see cref="UsesOctree"/> is false.</summary>
        public DomainOctree Octree => _octree;

        public bool UsesOctree => _useOctree && _octree.IsBuilt;

        private DomainSurface? _surface;

        /// <summary>The placement surface on this GameObject, or null.</summary>
        public DomainSurface? Surface
        {
            get
            {
                if (_surface == null) TryGetComponent(out _surface);
                return _surface;
            }
        }

        public Vector3 RandomPointInBounds()
        {
            return new Vector3(Random.Range(IncludeBounds.min.x, IncludeBounds.max.x),
                Random.Range(IncludeBounds.min.y, IncludeBounds.max.y),
                Random.Range(IncludeBounds.min.z, IncludeBounds.max.z));
        }

        /// <summary>Rejection sampling of the volume; null after <paramref name="iterations"/> misses.</summary>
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
            // Every world item calls this several times a second (ItemWashAshore): no allocations, no LINQ.
            if (!IncludeBounds.Contains(point)) return false;
            if (UsesOctree) return _octree.Contains(point, _includeBoundsColliders, _excludeBoundsColliders);

            if (!ExcludeBounds.Contains(point))
                return DomainOctree.ContainsExact(point, _includeBoundsColliders, System.Array.Empty<Collider>());
            return DomainOctree.ContainsExact(point, _includeBoundsColliders, _excludeBoundsColliders);
        }

        /// <summary>Whether the baked octree still matches the bounds colliders.</summary>
        public bool IsOctreeUpToDate()
            => !_useOctree || (_octree.IsBuilt &&
                               _octree.SourceHash ==
                               DomainOctree.ComputeSourceHash(_includeBoundsColliders, _excludeBoundsColliders));

        /// <summary>
        /// Raised after <see cref="Rebuild"/>: the volume may have changed, so baked placement data may be stale.
        /// </summary>
        public event Action<Domain>? Rebuilt;

        /// <summary>
        /// Replaces the bounds colliders, e.g. generated while the level loads, applies the trigger settings and
        /// rebuilds the octree. Colliders must be convex.
        /// </summary>
        public void SetBoundsColliders(IEnumerable<Collider> include, IEnumerable<Collider> exclude)
        {
            _includeBoundsColliders = new(include);
            _excludeBoundsColliders = new(exclude);
            ApplyColliderSettings(_includeBoundsColliders);
            ApplyColliderSettings(_excludeBoundsColliders);
            Physics.SyncTransforms();
            Rebuild();
        }

        /// <summary>
        /// Recomputes the bounds and rebuilds the octree from the current colliders. Call it after moving or
        /// resizing them; costs tens of milliseconds for an island-sized domain.
        /// </summary>
        public void Rebuild()
        {
            RefreshBounds();
            _octree = _useOctree
                ? DomainOctree.Build(IncludeBounds, _includeBoundsColliders, _excludeBoundsColliders, _maxOctreeDepth)
                : new DomainOctree();
            Rebuilt?.Invoke(this);
        }

        private void Awake()
        {
            RefreshBounds();
            if (IsOctreeUpToDate()) return;

            // Moved colliders or a missing bake: correct, but the build costs time while the scene loads.
            if (!_collidersChangeAtLoad)
                Debug.LogWarning($"{nameof(Domain)} '{name}': the octree does not match the bounds colliders and " +
                                 "is rebuilt at load. Bake the Domain.", this);
            Rebuild();
        }

        private void ApplyColliderSettings(IReadOnlyList<Collider> boundsColliders)
        {
            foreach (var boundsCollider in boundsColliders)
            {
                if (boundsCollider == null) continue;
                boundsCollider.isTrigger = true;
                boundsCollider.gameObject.layer = gameObject.layer;
                boundsCollider.includeLayers = _includeCollisions;
                boundsCollider.excludeLayers = _excludeCollisions;
            }
        }

        private void RefreshBounds()
        {
            IncludeBounds = CalculateBounds(_includeBoundsColliders);
            ExcludeBounds = CalculateBounds(_excludeBoundsColliders);
        }

        private static Bounds CalculateBounds(IReadOnlyList<Collider> boundsColliders)
        {
            var bounds = new Bounds();
            var first = true;
            for (var i = 0; i < boundsColliders.Count; i++)
            {
                var boundsCollider = boundsColliders[i];
                if (boundsCollider == null) continue;
                if (first) bounds = boundsCollider.bounds;
                else bounds.Encapsulate(boundsCollider.bounds);
                first = false;
            }

            return bounds;
        }

#if UNITY_EDITOR
        [SerializeField, FormerlySerializedAs("_canDrawOctreeGizmos")]
        private bool _drawOctreeGizmos = false;

        private const string IncludeName = "Include";
        private const string ExcludeName = "Exclude";
        private const int MaxGizmoLeaves = 20000;

        private void OnDrawGizmosSelected()
        {
            if (!_drawOctreeGizmos || !_octree.IsBuilt) return;
            var drawn = 0;
            _octree.VisitLeaves((bounds, depth, inside) =>
            {
                if (drawn++ >= MaxGizmoLeaves) return;
                Gizmos.color = inside ? new Color(0.3f, 0.9f, 0.3f, 0.25f) : new Color(1f, 0.8f, 0.2f, 0.6f);
                Gizmos.DrawWireCube(bounds.center, bounds.size * 0.98f);
            });
        }

        /// <summary>
        /// Collects the colliders under the Include and Exclude children (creating them when missing), applies the
        /// trigger settings and bakes the octree. Undo-able in the Editor.
        /// </summary>
        public void Editor_Bake()
        {
            if (!gameObject.isStatic)
            {
                Debug.LogError($"{nameof(Domain)}: the GameObject must be static. Baking canceled.", this);
                return;
            }

            UnityEditor.Undo.RecordObject(this, "Bake Domain");
            var includeContainer = FindOrCreateContainer(IncludeName);
            var excludeContainer = FindOrCreateContainer(ExcludeName);
            _includeBoundsColliders = new(includeContainer.GetComponentsInChildren<Collider>());
            _excludeBoundsColliders = new(excludeContainer.GetComponentsInChildren<Collider>());
            OnValidate();

            Physics.SyncTransforms();
            Rebuild();
            UnityEditor.EditorUtility.SetDirty(this);
        }

        private GameObject FindOrCreateContainer(string containerName)
        {
            var container = transform.Find(containerName)?.gameObject;
            if (container == null)
            {
                container = new GameObject(containerName).WithParent(transform, false);
                UnityEditor.Undo.RegisterCreatedObjectUndo(container, "Bake Domain");
            }

            container.layer = gameObject.layer;
            container.isStatic = true;
            return container;
        }

        private void OnValidate()
        {
            if (!gameObject.isStatic)
                Debug.LogError($"{nameof(Domain)}: the GameObject must be static.", this);
            ValidateBoundsColliders(_includeBoundsColliders);
            ValidateBoundsColliders(_excludeBoundsColliders);
        }

        private void ValidateBoundsColliders(IReadOnlyList<Collider> boundsColliders)
        {
            foreach (var boundsCollider in boundsColliders)
            {
                if (boundsCollider == null)
                {
                    Debug.LogError($"{nameof(Domain)}: bounds collider is null!", this);
                    continue;
                }

                if (boundsCollider is MeshCollider { convex: false } meshCollider)
                    Debug.LogError($"{nameof(Domain)}: MeshCollider {meshCollider} must be convex.", this);

                if (!boundsCollider.gameObject.isStatic && !_collidersChangeAtLoad)
                    Debug.LogError($"{nameof(Domain)}: Collider {boundsCollider} must be static.", this);
            }

            ApplyColliderSettings(boundsColliders);
        }
#endif
    }
}
