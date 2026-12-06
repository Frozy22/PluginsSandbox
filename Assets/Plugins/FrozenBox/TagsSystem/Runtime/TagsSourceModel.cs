using System.Collections.Generic;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// Runtime view of a source's serialized tree, built lazily. Corrupt data (duplicate GUID or index,
    /// missing parent, cycles) never throws: the node is skipped or moved to the root and an issue is recorded.
    /// </summary>
    internal sealed class TagsSourceModel
    {
        private const int Capacity = TagMask256.Capacity;

        public readonly TagHandle[] ByIndex = new TagHandle[Capacity];
        public readonly TagNode?[] NodeByIndex = new TagNode?[Capacity];
        public readonly int[] ParentByIndex = new int[Capacity];
        public readonly string?[] FullNameByIndex = new string?[Capacity];
        public readonly List<int>?[] ChildrenByIndex = new List<int>?[Capacity];
        public readonly List<int> Roots = new();
        public readonly Dictionary<TagGuid, int> IndexByGuid = new();
        public readonly Dictionary<string, int> IndexByFullName = new();
        public readonly List<string> Issues = new();
        public TagMask256 Used;

        public TagsSourceModel(TagsSourceId sourceId, List<TagNode> nodes)
        {
            for (var i = 0; i < Capacity; i++) ParentByIndex[i] = -1;

            foreach (var node in nodes)
            {
                if (node == null) continue;
                if (node.Guid.IsEmpty)
                {
                    Issues.Add($"Tag '{node.Name}' has no GUID and is ignored.");
                    continue;
                }

                if (IndexByGuid.ContainsKey(node.Guid))
                {
                    Issues.Add($"Tag '{node.Name}' has a duplicate GUID {node.Guid} and is ignored.");
                    continue;
                }

                if ((uint)node.Index >= Capacity)
                {
                    Issues.Add($"Tag '{node.Name}' has index {node.Index} outside 0..255 and is ignored.");
                    continue;
                }

                if (NodeByIndex[node.Index] != null)
                {
                    Issues.Add($"Tags '{NodeByIndex[node.Index]!.Name}' and '{node.Name}' share index {node.Index}; " +
                               $"'{node.Name}' is ignored.");
                    continue;
                }

                NodeByIndex[node.Index] = node;
                IndexByGuid.Add(node.Guid, node.Index);
                Used = Used.WithBit(node.Index);
            }

            // Parents are resolved after all nodes are known, so the list order does not matter.
            foreach (var node in nodes)
            {
                if (node == null || !IndexByGuid.TryGetValue(node.Guid, out var index) || NodeByIndex[index] != node)
                    continue;

                var parent = ResolveParent(node);
                ParentByIndex[index] = parent;
                if (parent < 0) Roots.Add(index);
                else (ChildrenByIndex[parent] ??= new List<int>()).Add(index);
            }

            var subtrees = new TagMask256[Capacity];
            foreach (var root in Roots) Build(root, null, subtrees);

            foreach (var index in Used)
                ByIndex[index] = new TagHandle(sourceId, index, subtrees[index]);
        }

        private int ResolveParent(TagNode node)
        {
            if (node.ParentGuid.IsEmpty) return -1;
            if (!IndexByGuid.TryGetValue(node.ParentGuid, out var parent))
            {
                Issues.Add($"Tag '{node.Name}' refers to a missing parent and is shown at the root.");
                return -1;
            }

            // Walk up the chain: a cycle would make the tree infinite.
            var current = parent;
            for (var steps = 0; steps <= Capacity; steps++)
            {
                if (current == node.Index)
                {
                    Issues.Add($"Tag '{node.Name}' is part of a parent cycle and is shown at the root.");
                    return -1;
                }

                var currentNode = NodeByIndex[current]!;
                if (currentNode.ParentGuid.IsEmpty || !IndexByGuid.TryGetValue(currentNode.ParentGuid, out current))
                    return parent;
            }

            Issues.Add($"Tag '{node.Name}' is part of a parent cycle and is shown at the root.");
            return -1;
        }

        private void Build(int index, string? parentPath, TagMask256[] subtrees)
        {
            var node = NodeByIndex[index]!;
            var fullName = parentPath == null ? node.Name : parentPath + TagNameRules.PathSeparator + node.Name;
            FullNameByIndex[index] = fullName;
            if (!IndexByFullName.TryAdd(fullName, index))
                Issues.Add($"Full name '{fullName}' is used by more than one tag.");

            var subtree = TagMask256.Bit(index);
            var children = ChildrenByIndex[index];
            if (children != null)
            {
                foreach (var child in children)
                {
                    Build(child, fullName, subtrees);
                    subtree |= subtrees[child];
                }
            }

            subtrees[index] = subtree;
        }
    }
}
