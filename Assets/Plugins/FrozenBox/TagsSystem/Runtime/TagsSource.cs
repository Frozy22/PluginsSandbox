using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// A tree of up to 256 tags. Each tag keeps a stable GUID (identity in assets) and a stable bit index
    /// (identity in masks, baked data, network and generated code).
    /// </summary>
    [CreateAssetMenu(menuName = "FrozenBox/Tags Source", fileName = "New TagsSource")]
    public sealed partial class TagsSource : ScriptableObject, ISerializationCallbackReceiver
    {
        public const int Capacity = TagMask256.Capacity;

        [SerializeField] internal TagsSourceId _sourceId;
        [SerializeField] internal List<TagNode> _tags = new();

        /// <summary>Next never-used index. Stored explicitly so that concurrent edits conflict in version control.</summary>
        [SerializeField] internal int _nextIndex;

        /// <summary>Indices of deleted tags. Not reused automatically: baked data or peers may still use them.</summary>
        [SerializeField] internal List<int> _retiredIndices = new();

        [Tooltip("Generate a static class with typed tag constants for code access without strings.")]
        [SerializeField] internal bool _generateCode;

        [Tooltip("Name of the generated static class, e.g. DamageTags. Kept explicitly so renaming the asset does not break code.")]
        [SerializeField] internal string _className = "";

        [Tooltip("Namespace of the generated code. Empty means the global namespace.")]
        [SerializeField] internal string _namespace = "";

        [Tooltip("Also generate an ECS IComponentData with the tag mask (replicated by Netcode for Entities) and its baker.")]
        [SerializeField] internal bool _generateEcsComponent;

        [NonSerialized] private TagsSourceModel? _model;
        [NonSerialized] private int _version;

        // Loaded sources by id. Not reset on entering Play Mode on purpose: loaded assets stay loaded and their
        // OnEnable does not run again when domain reload is disabled. Destroyed entries are skipped on lookup.
        private static readonly Dictionary<TagsSourceId, TagsSource> Loaded = new();

        /// <summary>Finds a loaded source by id. In a player, sources are loaded through <see cref="TagsConfig"/>.</summary>
        public static bool TryGetLoaded(TagsSourceId id, out TagsSource source)
        {
            if (Loaded.TryGetValue(id, out source!) && source != null) return true;
            source = null!;
            return false;
        }

        private void OnEnable() => Register();

        private void OnDisable()
        {
            if (Loaded.TryGetValue(_sourceId, out var current) && ReferenceEquals(current, this)) Loaded.Remove(_sourceId);
        }

        private void Register()
        {
            if (_sourceId.IsValid) Loaded[_sourceId] = this;
        }

        public TagsSourceId SourceId => _sourceId;

        /// <summary>Number of tags in the tree.</summary>
        public int Count => Model.IndexByGuid.Count;

        /// <summary>Indices that can still be assigned without reusing retired ones.</summary>
        public int FreeCount => Math.Max(0, Capacity - _nextIndex);

        public int RetiredCount => _retiredIndices.Count;

        /// <summary>Changes whenever the tree changes; used to invalidate caches built on top of the source.</summary>
        internal int Version => _version;

        internal TagsSourceModel Model => _model ??= new TagsSourceModel(_sourceId, _tags);

        /// <summary>Problems found in the serialized data (duplicate indices, missing parents, ...).</summary>
        public IReadOnlyList<string> DataIssues => Model.Issues;

        public FlagsHandle EmptyFlags => FlagsHandle.Empty(_sourceId);

        public IEnumerable<TagHandle> Roots
        {
            get
            {
                foreach (var index in Model.Roots) yield return Model.ByIndex[index];
            }
        }

        /// <summary>All tags, parents before children, siblings in tree order.</summary>
        public IEnumerable<TagHandle> AllTags
        {
            get
            {
                var stack = new Stack<int>();
                for (var i = Model.Roots.Count - 1; i >= 0; i--) stack.Push(Model.Roots[i]);
                while (stack.Count > 0)
                {
                    var index = stack.Pop();
                    yield return Model.ByIndex[index];
                    var children = Model.ChildrenByIndex[index];
                    if (children == null) continue;
                    for (var i = children.Count - 1; i >= 0; i--) stack.Push(children[i]);
                }
            }
        }

        public IEnumerable<TagHandle> GetChildren(TagHandle tag)
        {
            var children = Model.ChildrenByIndex[Own(tag)];
            if (children == null) yield break;
            foreach (var index in children) yield return Model.ByIndex[index];
        }

        public bool Contains(in TagHandle tag) => tag.Source == _sourceId && tag.IsValid && Model.Used.HasBit(tag.Index);

        public bool TryGetTag(TagGuid guid, out TagHandle tag)
        {
            if (Model.IndexByGuid.TryGetValue(guid, out var index))
            {
                tag = Model.ByIndex[index];
                return true;
            }

            tag = default;
            return false;
        }

        public bool TryGetTagByIndex(int index, out TagHandle tag)
        {
            tag = (uint)index < Capacity ? Model.ByIndex[index] : default;
            return tag.IsValid;
        }

        /// <summary>Lookup by full name ("Damage.Fire.Dot"). For tools and debugging; game code should use generated tags.</summary>
        public bool TryFind(string fullName, out TagHandle tag)
        {
            if (fullName != null && Model.IndexByFullName.TryGetValue(fullName, out var index))
            {
                tag = Model.ByIndex[index];
                return true;
            }

            tag = default;
            return false;
        }

        public bool TryGetParent(TagHandle tag, out TagHandle parent)
        {
            var index = Model.ParentByIndex[Own(tag)];
            parent = index >= 0 ? Model.ByIndex[index] : default;
            return index >= 0;
        }

        public string GetName(TagHandle tag) => Model.NodeByIndex[Own(tag)]!.Name;
        public string GetFullName(TagHandle tag) => Model.FullNameByIndex[Own(tag)]!;
        public TagGuid GetGuid(TagHandle tag) => Model.NodeByIndex[Own(tag)]!.Guid;

        /// <summary>Union of the subtrees of every tag in <paramref name="tags"/>.</summary>
        public TagMask256 ExpandSubtrees(in TagMask256 tags)
        {
            var result = TagMask256.Empty;
            foreach (var index in tags & Model.Used) result |= Model.ByIndex[index].Subtree;
            return result;
        }

        /// <summary>Hierarchical: <paramref name="flags"/> has at least one tag of <paramref name="query"/> or its descendant.</summary>
        public bool HasAny(in FlagsHandle flags, in FlagsHandle query)
            => IsOwn(flags) && IsOwn(query) && flags.Mask.Intersects(ExpandSubtrees(query.Mask));

        /// <summary>Hierarchical: for every tag of <paramref name="query"/>, <paramref name="flags"/> has it or a descendant.</summary>
        public bool HasAll(in FlagsHandle flags, in FlagsHandle query)
        {
            if (!IsOwn(flags) || !IsOwn(query)) return false;
            // A tag that no longer exists (deleted, or from another build) can never be matched.
            if (!Model.Used.ContainsAll(query.Mask)) return false;
            foreach (var index in query.Mask)
            {
                if (!flags.Mask.Intersects(Model.ByIndex[index].Subtree)) return false;
            }

            return true;
        }

        public void OnBeforeSerialize() { }

        // Only invalidates: building here would touch other objects while Unity is still deserializing.
        public void OnAfterDeserialize() => Invalidate();

        internal void Invalidate()
        {
            _model = null;
            unchecked { _version++; }
        }

        private bool IsOwn(in FlagsHandle flags) => flags.Source == _sourceId && _sourceId.IsValid;

        private int Own(in TagHandle tag)
        {
            if (!Contains(tag))
                throw new ArgumentException($"{tag} does not belong to tags source '{name}'.", nameof(tag));
            return tag.Index;
        }
    }
}
