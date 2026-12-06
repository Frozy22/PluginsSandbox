using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// Tags of a GameObject. Initial tags are set in the Inspector, one entry per source (an entry may be empty to
    /// declare the source, e.g. for baking an ECS component). Editing the Inspector at runtime does not change the
    /// runtime state and raises no events; use <see cref="ResetToInitial"/> to apply it.
    /// </summary>
    [AddComponentMenu("FrozenBox/Tags/Tags Component")]
    public class TagsComponent : MonoBehaviour, ITagsComponent
    {
        public event Action<TagHandle>? OnTagAdded;
        public event Action<TagHandle>? OnTagRemoved;
        public event Action<FlagsHandle>? OnFlagsChanged;

        [SerializeField] private FlagsReference[] _tags = Array.Empty<FlagsReference>();

        [NonSerialized] private TagsState? _state;

        /// <summary>Initial tags as set in the Inspector.</summary>
        public IReadOnlyList<FlagsReference> InitialTags => _tags;

        private TagsState State
        {
            get
            {
                if (_state != null) return _state;
                _state = new TagsState();
                foreach (var (source, mask) in ReadInitial()) _state.SetMask(source, _state.GetMask(source) | mask);
                return _state;
            }
        }

        public bool HasTag(in TagHandle tag) => State.HasTag(tag);
        public bool HasTagExact(in TagHandle tag) => State.HasTagExact(tag);
        public bool HasAny(in FlagsHandle tags) => State.HasAny(tags);
        public bool HasAll(in FlagsHandle tags) => State.HasAll(tags);
        public bool HasAnyExact(in FlagsHandle tags) => State.HasAnyExact(tags);
        public bool HasAllExact(in FlagsHandle tags) => State.HasAllExact(tags);
        public FlagsHandle GetFlags(TagsSourceId source) => State.GetFlags(source);

        public bool AddTag(in TagHandle tag) => tag.IsValid && SetMask(tag.Source, State.GetMask(tag.Source) | tag.Bit);
        public bool RemoveTag(in TagHandle tag) => tag.IsValid && SetMask(tag.Source, State.GetMask(tag.Source) & ~tag.Bit);
        public bool AddTags(in FlagsHandle tags) => tags.IsValid && SetMask(tags.Source, State.GetMask(tags.Source) | tags.Mask);
        public bool RemoveTags(in FlagsHandle tags) => tags.IsValid && SetMask(tags.Source, State.GetMask(tags.Source) & ~tags.Mask);

        /// <summary>Restores the Inspector tags, raising events for the difference (useful for pooling).</summary>
        public void ResetToInitial()
        {
            var target = new Dictionary<TagsSourceId, TagMask256>();
            foreach (var (source, mask) in ReadInitial())
                target[source] = target.TryGetValue(source, out var existing) ? existing | mask : mask;

            var sources = new HashSet<TagsSourceId>(target.Keys);
            foreach (var pair in State.Entries) sources.Add(pair.Key);
            foreach (var source in sources) SetMask(source, target.TryGetValue(source, out var mask) ? mask : TagMask256.Empty);
        }

        private bool SetMask(TagsSourceId source, TagMask256 mask)
        {
            var previous = State.SetMask(source, mask);
            if (previous == mask) return false;
            TagsState.Notify(source, previous, mask, OnTagRemoved, OnTagAdded, OnFlagsChanged);
            return true;
        }

        private IEnumerable<(TagsSourceId source, TagMask256 mask)> ReadInitial()
        {
            foreach (var reference in _tags)
            {
                if (reference?.Source == null) continue;
                var flags = reference.Flags;
                yield return (flags.Source, flags.Mask);
            }
        }
    }
}
