using System;
using UnityEngine;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// Serializable set of tags of one source, stored by tag GUIDs. Resolved lazily like <see cref="TagReference"/>;
    /// deleted tags are skipped and reported by one warning.
    /// </summary>
    [Serializable]
    public sealed class FlagsReference : ISerializationCallbackReceiver
    {
        [SerializeField] internal TagsSource? _source;
        [SerializeField] internal TagGuid[] _tags = Array.Empty<TagGuid>();

        [NonSerialized] private FlagsHandle _cached;
        [NonSerialized] private TagsSource? _cachedSource;
        [NonSerialized] private int _cachedVersion;
        [NonSerialized] private bool _warned;

        public FlagsReference() { }

        public FlagsReference(TagsSource source, params TagGuid[] tags)
        {
            _source = source;
            _tags = tags;
        }

        public TagsSource? Source => _source;

        /// <summary>The resolved set, or <c>default</c> when no source is assigned.</summary>
        public FlagsHandle Flags
        {
            get
            {
                if (_source == null) return default;
                if (ReferenceEquals(_cachedSource, _source) && _cachedVersion == _source.Version) return _cached;

                _cachedSource = _source;
                _cachedVersion = _source.Version;
                var mask = TagMask256.Empty;
                var missing = 0;
                foreach (var guid in _tags)
                {
                    if (_source.TryGetTag(guid, out var tag)) mask |= tag.Bit;
                    else missing++;
                }

                if (missing > 0 && !_warned)
                {
                    _warned = true;
                    Debug.LogWarning($"{missing} missing tag(s) in a tags set of source '{_source.name}'.", _source);
                }

                _cached = new FlagsHandle(_source.SourceId, mask);
                return _cached;
            }
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize() { }

        // Inspector edits deserialize into the same instance: drop the cache (no Unity API calls here).
        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            _cachedSource = null;
            _warned = false;
        }

        public static implicit operator FlagsHandle(FlagsReference reference) => reference.Flags;
    }
}
