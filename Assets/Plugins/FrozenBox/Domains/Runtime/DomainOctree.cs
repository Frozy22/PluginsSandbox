using System;
using System.Linq;
using FrozenBox.Utils;
using FrozenBox.Utils.Runtime;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Domains
{
    [Serializable]
    [MovedFrom(false, sourceNamespace: "FrozenBox", sourceAssembly: "Assembly-CSharp")]
    public class DomainOctree
    {
        public const int DefaultMaxDepth = 4;
        public const float GizmosAlphaArea = 0.05f;
        public const float GizmosShrink = 0.1f;

        [field: SerializeField] public DomainOctreeNode RootNode { get; private set; }

        public DomainOctree(Domain domain, int maxDepth = DefaultMaxDepth)
        {
            RootNode = new DomainOctreeNode();
            var maxSide = math.cmax(domain.IncludeBounds.size);
            RootNode.Bounds = domain.IncludeBounds.WithSize(maxSide.ToXYZ(), BoundsAlignment.Bottom);
            RootNode.IncludeColliders = domain.IncludeBoundsColliders.ToList();
            RootNode.ExcludeColliders = domain.ExcludeBoundsColliders.ToList();
            TryFillChildren(RootNode, maxDepth: maxDepth);
        }

        public bool Contains(Vector3 point)
        {
            if (!RootNode.Bounds.Contains(point)) return false;
            var endLeaf = FindEndLeaf(point);
            if (endLeaf.IncludeColliders.All(boundsCollider => boundsCollider.ClosestPoint(point) != point))
                return false;
            if (endLeaf.ExcludeColliders.Any(boundsCollider => boundsCollider.ClosestPoint(point) != point))
                return true;
            return false;
        }

        public void DrawGizmos(Color colorInclude, Color colorExclude)
        {
            GizmosUtilities.BeginDraw();
            DrawGizmos(RootNode, colorInclude, colorExclude);
            GizmosUtilities.EndDraw();
        }

        private void TryFillChildren(DomainOctreeNode node, int currentDepth = 0, int maxDepth = DefaultMaxDepth)
        {
            if (currentDepth >= maxDepth || node.IncludeColliders.IsEmpty() || node.ExcludeColliders.IsEmpty()) return;
            var nodeBounds = node.Bounds.WithExtends(-0.01f);
            if (node.IncludeColliders.Any(collider => collider.bounds.IsFullyContains(nodeBounds))
                && node.ExcludeColliders.Any(collider => collider.bounds.IsFullyContains(nodeBounds))) return;

            node.Children = new DomainOctreeNode[8];
            for (var i = 0; i < 8; i++)
                node.Children[i] = CreateNode(node, (BoundsCorner)i, currentDepth + 1, maxDepth);
        }

        private DomainOctreeNode CreateNode(DomainOctreeNode parent, BoundsCorner corner, int currentDepth = 0,
            int maxDepth = DefaultMaxDepth)
        {
            var halfExtents = parent.Bounds.extents * 0.5f;
            var halfBounds = new Bounds(parent.Bounds.center, parent.Bounds.extents);
            var bounds = corner switch
            {
                BoundsCorner.FrontLeftDown => halfBounds.WithTranslate(halfExtents.Scale(-1, -1, 1)),
                BoundsCorner.FrontLeftUp => halfBounds.WithTranslate(halfExtents.Scale(-1, 1, 1)),
                BoundsCorner.FrontRightDown => halfBounds.WithTranslate(halfExtents.Scale(1, -1, 1)),
                BoundsCorner.FrontRightUp => halfBounds.WithTranslate(halfExtents.Scale(1, 1, 1)),
                BoundsCorner.BackLeftDown => halfBounds.WithTranslate(halfExtents.Scale(-1, -1, -1)),
                BoundsCorner.BackLeftUp => halfBounds.WithTranslate(halfExtents.Scale(-1, 1, -1)),
                BoundsCorner.BackRightDown => halfBounds.WithTranslate(halfExtents.Scale(1, -1, -1)),
                BoundsCorner.BackRightUp => halfBounds.WithTranslate(halfExtents.Scale(1, 1, -1)),
                _ => throw new ArgumentOutOfRangeException(nameof(corner), corner, null)
            };

            var node = new DomainOctreeNode
            {
                Bounds = bounds,
                IncludeColliders = parent.IncludeColliders.Where(collider => bounds.Intersects(collider.bounds))
                    .ToList(),
                ExcludeColliders = parent.ExcludeColliders.Where(collider => bounds.Intersects(collider.bounds))
                    .ToList()
            };

            TryFillChildren(node, currentDepth, maxDepth);
            return node;
        }

        private DomainOctreeNode FindEndLeaf(Vector3 point)
        {
            var currentNode = RootNode;
            while (currentNode.Children != null)
            {
                var nearestCorner = BoundsUtilities.NearestCorner(currentNode.Bounds, point);
                currentNode = currentNode.Children[(int)nearestCorner];
            }

            return currentNode;
        }

        private void DrawGizmos(DomainOctreeNode node, Color colorInclude, Color colorExclude, int depth = 0)
        {
            if (node.IncludeColliders.IsNotEmpty()) DrawBounds(node.Bounds, colorInclude, depth);
            if (node.ExcludeColliders.IsNotEmpty()) DrawBounds(node.Bounds, colorExclude, depth);

            if (node.Children == null) return;
            foreach (var childNode in node.Children)
                DrawGizmos(childNode, colorInclude, colorExclude, depth + 1);
        }

        private void DrawBounds(Bounds bounds, Color color, int depth)
        {
            var shrinkBounds = bounds;
            shrinkBounds.Expand(-GizmosShrink * depth);
            Gizmos.color = color;
            Gizmos.DrawWireCube(shrinkBounds.center, shrinkBounds.size);
            Gizmos.color = color.WithAlpha(color.a * GizmosAlphaArea);
            Gizmos.DrawCube(shrinkBounds.center, shrinkBounds.size);
        }
    }
}