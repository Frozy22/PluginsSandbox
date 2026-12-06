using System;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// One tag: its source, its bit index and the mask of its subtree (the tag and all descendants).
    /// Blittable and Burst-compatible. Obtain it from a <see cref="TagsSource"/>, a <see cref="TagReference"/>
    /// or generated code; <c>default</c> is invalid.
    /// </summary>
    public readonly struct TagHandle : IEquatable<TagHandle>
    {
        private readonly TagsSourceId _source;
        private readonly TagMask256 _subtree;
        private readonly byte _index;

        /// <summary>
        /// For generated code and <see cref="TagsSource"/>. An index outside 0..255 gives an invalid handle
        /// instead of wrapping to another tag.
        /// </summary>
        public TagHandle(TagsSourceId source, int index, TagMask256 subtree)
        {
            var inRange = (uint)index < TagMask256.Capacity;
            _source = inRange ? source : TagsSourceId.None;
            _index = inRange ? (byte)index : (byte)0;
            _subtree = inRange ? subtree : TagMask256.Empty;
        }

        public TagsSourceId Source => _source;
        public int Index => _index;

        /// <summary>Bits of this tag and all its descendants.</summary>
        public TagMask256 Subtree => _subtree;

        /// <summary>Bit of this tag only.</summary>
        public TagMask256 Bit => TagMask256.Bit(_index);

        /// <summary>False for <c>default</c> and for handles that were not produced by a source.</summary>
        public bool IsValid => _source.IsValid && _subtree.HasBit(_index);

        /// <summary>True when <paramref name="other"/> is this tag or one of its descendants.</summary>
        public bool Contains(in TagHandle other)
            => IsValid && other.IsValid && _source == other._source && _subtree.HasBit(other._index);

        /// <summary>Identity is source and index; <see cref="Subtree"/> is derived data.</summary>
        public bool Equals(TagHandle other) => _source == other._source && _index == other._index;

        public override bool Equals(object? obj) => obj is TagHandle other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(_source, _index);
        public override string ToString() => IsValid ? $"Tag({_source}:{_index})" : "Tag(invalid)";

        public static bool operator ==(TagHandle left, TagHandle right) => left.Equals(right);
        public static bool operator !=(TagHandle left, TagHandle right) => !left.Equals(right);
    }
}
