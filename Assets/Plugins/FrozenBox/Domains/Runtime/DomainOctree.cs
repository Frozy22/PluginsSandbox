using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrozenBox.Domains
{
    /// <summary>
    /// Containment cache of a <see cref="Domain"/>: a cube octree over the include bounds whose nodes are known to be
    /// fully inside, fully outside or mixed. A query walks down to its leaf in a few steps; only mixed leaves test the
    /// colliders that cross them. Bounds colliders must be convex (box, sphere, capsule, convex mesh).
    /// </summary>
    [Serializable]
    public sealed class DomainOctree : ISerializationCallbackReceiver
    {
        public const int DefaultMaxDepth = 6;
        public const int MaxDepthLimit = 10;

        // _nodes encoding: >= 0 is an internal node and the index of its first child (8 consecutive children,
        // octant bits x = 1, y = 2, z = 4); OutsideNode / InsideNode are leaves; <= MixedBase is a mixed leaf whose
        // collider lists start at _leafData[MixedBase - value].
        private const int OutsideNode = -1;
        private const int InsideNode = -2;
        private const int MixedBase = -3;

        // Mixed leaf data: include count (FullyIncluded when the leaf is inside an include collider), include indices,
        // exclude count, exclude indices. Indices refer to the Domain's collider lists.
        private const int FullyIncluded = -1;

        [SerializeField] private Vector3 _center;
        [SerializeField] private float _halfSize;
        [SerializeField] private Bounds _clip;
        [SerializeField] private int _depth;
        [SerializeField] private int _sourceHash;

        // Packed little-endian int32 arrays: Unity writes byte arrays as one hex line, int arrays as a line per value.
        [SerializeField, HideInInspector] private byte[] _nodeBytes = Array.Empty<byte>();
        [SerializeField, HideInInspector] private byte[] _leafBytes = Array.Empty<byte>();

        [NonSerialized] private int[]? _nodes;
        [NonSerialized] private int[]? _leafData;

        public bool IsBuilt => _nodeBytes.Length > 0;
        public int Depth => _depth;
        public int NodeCount => _nodeBytes.Length / sizeof(int);
        public Bounds RootBounds => new(_center, Vector3.one * (_halfSize * 2f));

        /// <summary>Hash of the colliders the octree was built from; compare with <see cref="ComputeSourceHash"/>.</summary>
        public int SourceHash => _sourceHash;

        public static DomainOctree Build(Bounds includeBounds, IReadOnlyList<Collider> include,
            IReadOnlyList<Collider> exclude, int maxDepth = DefaultMaxDepth)
        {
            var octree = new DomainOctree();
            if (include.Count == 0 || includeBounds.size == Vector3.zero) return octree;

            maxDepth = Mathf.Clamp(maxDepth, 0, MaxDepthLimit);
            // Nodes are classified by their part inside the include bounds: points outside them are rejected before
            // the walk, so the bounds faces do not turn every node along them into a mixed leaf.
            var builder = new Builder(include, exclude, maxDepth, includeBounds);
            var half = Mathf.Max(includeBounds.extents.x, includeBounds.extents.y, includeBounds.extents.z);
            builder.Run(includeBounds.center, half);

            octree._center = includeBounds.center;
            octree._halfSize = half;
            octree._clip = includeBounds;
            octree._depth = maxDepth;
            octree._nodes = builder.Nodes.ToArray();
            octree._leafData = builder.LeafData.ToArray();
            octree._nodeBytes = Pack(octree._nodes);
            octree._leafBytes = Pack(octree._leafData);
            octree._sourceHash = ComputeSourceHash(include, exclude);
            return octree;
        }

        /// <summary>
        /// Changes when a bounds collider is added, removed, moved, resized or reordered: a built octree with another
        /// hash no longer matches the colliders. Stable across sessions and platforms (FNV-1a, not
        /// <see cref="HashCode"/>, whose seed is random per process).
        /// </summary>
        public static int ComputeSourceHash(IReadOnlyList<Collider> include, IReadOnlyList<Collider> exclude)
        {
            var hash = 2166136261u;
            Add(include);
            Mix(-1);
            Add(exclude);
            return unchecked((int)hash);

            void Add(IReadOnlyList<Collider> colliders)
            {
                for (var i = 0; i < colliders.Count; i++)
                {
                    var collider = colliders[i];
                    if (collider == null)
                    {
                        Mix(0);
                        continue;
                    }

                    // Rounded to a centimetre: float noise from scene loading must not invalidate the bake.
                    var bounds = collider.bounds;
                    MixVector(Vector3Int.RoundToInt(bounds.center * 100f));
                    MixVector(Vector3Int.RoundToInt(bounds.size * 100f));
                    foreach (var c in collider.GetType().Name) Mix(c);
                }
            }

            void MixVector(Vector3Int value)
            {
                Mix(value.x);
                Mix(value.y);
                Mix(value.z);
            }

            void Mix(int value)
            {
                unchecked
                {
                    for (var shift = 0; shift < 32; shift += 8)
                    {
                        hash ^= (uint)(value >> shift) & 0xFF;
                        hash *= 16777619u;
                    }
                }
            }
        }

        public bool Contains(Vector3 point, IReadOnlyList<Collider> include, IReadOnlyList<Collider> exclude)
        {
            if (!IsBuilt || !_clip.Contains(point)) return false;

            var nodes = _nodes ??= Unpack(_nodeBytes);
            var leafData = _leafData ??= Unpack(_leafBytes);
            var center = _center;
            var half = _halfSize;
            var node = nodes[0];
            while (node >= 0)
            {
                half *= 0.5f;
                var octant = 0;
                if (point.x >= center.x)
                {
                    octant |= 1;
                    center.x += half;
                }
                else center.x -= half;

                if (point.y >= center.y)
                {
                    octant |= 2;
                    center.y += half;
                }
                else center.y -= half;

                if (point.z >= center.z)
                {
                    octant |= 4;
                    center.z += half;
                }
                else center.z -= half;

                node = nodes[node + octant];
            }

            if (node == OutsideNode) return false;
            if (node == InsideNode) return true;

            var offset = MixedBase - node;
            var includeCount = leafData[offset++];
            if (includeCount != FullyIncluded)
            {
                var included = false;
                for (var i = 0; i < includeCount && !included; i++)
                    included = IsInside(include[leafData[offset + i]], point);
                if (!included) return false;
                offset += includeCount;
            }

            var excludeCount = leafData[offset++];
            for (var i = 0; i < excludeCount; i++)
                if (IsInside(exclude[leafData[offset + i]], point))
                    return false;
            return true;
        }

        /// <summary>Exact test without the octree: inside any include collider and outside every exclude one.</summary>
        public static bool ContainsExact(Vector3 point, IReadOnlyList<Collider> include, IReadOnlyList<Collider> exclude)
        {
            var included = false;
            for (var i = 0; i < include.Count && !included; i++)
                included = IsInside(include[i], point);
            if (!included) return false;

            for (var i = 0; i < exclude.Count; i++)
                if (IsInside(exclude[i], point))
                    return false;
            return true;
        }

        /// <summary>Calls <paramref name="visit"/> for every leaf that is not outside: bounds, depth, fully inside.</summary>
        public void VisitLeaves(Action<Bounds, int, bool> visit)
        {
            if (!IsBuilt) return;
            var nodes = _nodes ??= Unpack(_nodeBytes);
            Visit(0, _center, _halfSize, 0);

            void Visit(int index, Vector3 center, float half, int depth)
            {
                var node = nodes[index];
                if (node >= 0)
                {
                    var childHalf = half * 0.5f;
                    for (var octant = 0; octant < 8; octant++)
                        Visit(node + octant, center + Offset(octant, childHalf), childHalf, depth + 1);
                    return;
                }

                if (node != OutsideNode)
                    visit(new Bounds(center, Vector3.one * (half * 2f)), depth, node == InsideNode);
            }
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize()
        {
        }

        // Undo and prefab reverts replace the packed bytes in place: drop the unpacked cache.
        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            _nodes = null;
            _leafData = null;
        }

        private static byte[] Pack(int[] values)
        {
            var bytes = new byte[values.Length * sizeof(int)];
            Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
            return bytes;
        }

        private static int[] Unpack(byte[] bytes)
        {
            var values = new int[bytes.Length / sizeof(int)];
            Buffer.BlockCopy(bytes, 0, values, 0, values.Length * sizeof(int));
            return values;
        }

        private static bool IsInside(Collider collider, Vector3 point)
            => collider != null && collider.ClosestPoint(point) == point;

        private static Vector3 Offset(int octant, float half)
            => new((octant & 1) != 0 ? half : -half, (octant & 2) != 0 ? half : -half, (octant & 4) != 0 ? half : -half);

        private enum Relation
        {
            Outside,
            Partial,
            Inside
        }

        private sealed class Builder
        {
            public readonly List<int> Nodes = new();
            public readonly List<int> LeafData = new();

            private readonly IReadOnlyList<Collider> _include;
            private readonly IReadOnlyList<Collider> _exclude;
            private readonly int _maxDepth;
            private readonly Bounds _clip;

            public Builder(IReadOnlyList<Collider> include, IReadOnlyList<Collider> exclude, int maxDepth, Bounds clip)
            {
                _include = include;
                _exclude = exclude;
                _maxDepth = maxDepth;
                _clip = clip;
            }

            public void Run(Vector3 center, float half)
            {
                Nodes.Add(0);
                var include = new List<int>();
                for (var i = 0; i < _include.Count; i++)
                    if (_include[i] != null)
                        include.Add(i);
                var exclude = new List<int>();
                for (var i = 0; i < _exclude.Count; i++)
                    if (_exclude[i] != null)
                        exclude.Add(i);
                Fill(0, center, half, 0, false, include, exclude);
            }

            private void Fill(int index, Vector3 center, float half, int depth, bool fullyIncluded,
                List<int> includeCandidates, List<int> excludeCandidates)
            {
                // The part of the node inside the clip bounds: the only points a query can reach here.
                var min = Vector3.Max(center - Vector3.one * half, _clip.min);
                var max = Vector3.Min(center + Vector3.one * half, _clip.max);
                if (min.x > max.x || min.y > max.y || min.z > max.z)
                {
                    Nodes[index] = OutsideNode;
                    return;
                }

                var region = new Bounds((min + max) * 0.5f, max - min);
                var include = new List<int>();
                if (!fullyIncluded)
                {
                    foreach (var i in includeCandidates)
                    {
                        var relation = Relate(_include[i], region);
                        if (relation == Relation.Inside)
                        {
                            fullyIncluded = true;
                            break;
                        }

                        if (relation == Relation.Partial) include.Add(i);
                    }

                    if (!fullyIncluded && include.Count == 0)
                    {
                        Nodes[index] = OutsideNode;
                        return;
                    }
                }

                var exclude = new List<int>();
                foreach (var i in excludeCandidates)
                {
                    var relation = Relate(_exclude[i], region);
                    if (relation == Relation.Inside)
                    {
                        Nodes[index] = OutsideNode;
                        return;
                    }

                    if (relation == Relation.Partial) exclude.Add(i);
                }

                if (fullyIncluded && exclude.Count == 0)
                {
                    Nodes[index] = InsideNode;
                    return;
                }

                if (depth >= _maxDepth)
                {
                    Nodes[index] = MixedBase - LeafData.Count;
                    if (fullyIncluded) LeafData.Add(FullyIncluded);
                    else
                    {
                        LeafData.Add(include.Count);
                        LeafData.AddRange(include);
                    }

                    LeafData.Add(exclude.Count);
                    LeafData.AddRange(exclude);
                    return;
                }

                var firstChild = Nodes.Count;
                Nodes[index] = firstChild;
                for (var octant = 0; octant < 8; octant++) Nodes.Add(0);
                var childHalf = half * 0.5f;
                for (var octant = 0; octant < 8; octant++)
                    Fill(firstChild + octant, center + Offset(octant, childHalf), childHalf, depth + 1, fullyIncluded,
                        include, exclude);
            }

            /// <summary>Where the box lies relative to a convex collider; Partial may also be a near miss.</summary>
            private static Relation Relate(Collider collider, Bounds box)
            {
                if (!collider.bounds.Intersects(box)) return Relation.Outside;

                var center = box.center;
                var closest = collider.ClosestPoint(center);
                // Farther than the box's circumradius: the collider cannot reach the box.
                if ((closest - center).magnitude > box.extents.magnitude) return Relation.Outside;
                // The centre is outside, so the box cannot be fully inside.
                if (closest != center) return Relation.Partial;

                // A convex shape that holds all eight corners holds the whole box.
                var extents = box.extents;
                for (var octant = 0; octant < 8; octant++)
                {
                    var corner = center + new Vector3((octant & 1) != 0 ? extents.x : -extents.x,
                        (octant & 2) != 0 ? extents.y : -extents.y, (octant & 4) != 0 ? extents.z : -extents.z);
                    if (collider.ClosestPoint(corner) != corner) return Relation.Partial;
                }

                return Relation.Inside;
            }
        }
    }
}
