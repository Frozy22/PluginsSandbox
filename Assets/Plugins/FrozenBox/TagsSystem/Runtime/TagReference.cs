using System;
using UnityEngine;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// Serializable reference to one tag: source asset plus tag GUID, so it survives rename, reorder and reparent.
    /// Resolved lazily on first access and again after the source changes. A deleted tag resolves to an
    /// invalid handle and logs one warning.
    /// </summary>
    [Serializable]
    public sealed class TagReference : ISerializationCallbackReceiver
    {
        [SerializeField] internal TagsSource? _source;
        [SerializeField] internal TagGuid _tag;

        [NonSerialized] private TagHandle _cached;
        [NonSerialized] private TagsSource? _cachedSource;
        [NonSerialized] private int _cachedVersion;
        [NonSerialized] private bool _warned;

        public TagReference() { }

        public TagReference(TagsSource source, TagGuid tag)
        {
            _source = source;
            _tag = tag;
        }

        public TagsSource? Source => _source;
        public TagGuid TagGuid => _tag;

        public bool IsValid => TryGetTag(out _);

        /// <summary>The resolved tag, or <c>default</c> (invalid) when the source or the tag is missing.</summary>
        public TagHandle Tag => TryGetTag(out var tag) ? tag : default;

        public bool TryGetTag(out TagHandle tag)
        {
            if (_source == null || _tag.IsEmpty)
            {
                tag = default;
                return false;
            }

            if (!ReferenceEquals(_cachedSource, _source) || _cachedVersion != _source.Version)
            {
                _cachedSource = _source;
                _cachedVersion = _source.Version;
                if (!_source.TryGetTag(_tag, out _cached) && !_warned)
                {
                    _warned = true;
                    Debug.LogWarning($"Missing tag {_tag} in tags source '{_source.name}'.", _source);
                }
            }

            tag = _cached;
            return tag.IsValid;
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize() { }

        // Inspector edits deserialize into the same instance: drop the cache (no Unity API calls here).
        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            _cachedSource = null;
            _warned = false;
        }

        public static implicit operator TagHandle(TagReference reference) => reference.Tag;
    }
}
