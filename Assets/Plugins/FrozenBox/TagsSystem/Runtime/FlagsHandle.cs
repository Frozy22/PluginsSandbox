using System;
using System.Diagnostics;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// Set of explicitly added tags of one source. Blittable and Burst-compatible.
    /// <para>
    /// <see cref="HasTag"/> is hierarchical: a set with <c>Damage.Fire.Dot</c> has <c>Damage</c>.
    /// <see cref="HasTagExact"/> and the <c>*Exact</c> set operations compare explicit bits only.
    /// Hierarchical checks against a whole set need subtree data: see <see cref="TagsSource.HasAny"/>
    /// and <see cref="TagsSource.HasAll"/>.
    /// </para>
    /// Combining sets of different sources is an error, checked in the Editor and development builds.
    /// </summary>
    public readonly struct FlagsHandle : IEquatable<FlagsHandle>
    {
        private readonly TagsSourceId _source;
        private readonly TagMask256 _mask;

        public FlagsHandle(TagsSourceId source, TagMask256 mask)
        {
            _source = source;
            _mask = mask;
        }

        public static FlagsHandle Empty(TagsSourceId source) => new(source, TagMask256.Empty);
        public static FlagsHandle Of(in TagHandle tag) => tag.IsValid ? new FlagsHandle(tag.Source, tag.Bit) : default;

        public TagsSourceId Source => _source;

        /// <summary>Explicit tags only, one bit per tag.</summary>
        public TagMask256 Mask => _mask;

        public bool IsValid => _source.IsValid;
        public bool IsEmpty => _mask.IsEmpty;
        public int Count => _mask.Count;

        /// <summary>The tag or any of its descendants is in the set.</summary>
        public bool HasTag(in TagHandle tag) => tag.IsValid && tag.Source == _source && _mask.Intersects(tag.Subtree);

        /// <summary>The tag itself was added; descendants do not count.</summary>
        public bool HasTagExact(in TagHandle tag) => tag.IsValid && tag.Source == _source && _mask.HasBit(tag.Index);

        public bool HasAnyExact(in FlagsHandle other) => other._source == _source && _source.IsValid && _mask.Intersects(other._mask);
        public bool HasAllExact(in FlagsHandle other) => other._source == _source && _source.IsValid && _mask.ContainsAll(other._mask);

        public FlagsHandle With(in TagHandle tag)
        {
            if (!tag.IsValid) return this;
            var source = Combine(_source, tag.Source);
            return new FlagsHandle(source, _mask | tag.Bit);
        }

        public FlagsHandle Without(in TagHandle tag)
        {
            if (!tag.IsValid) return this;
            var source = Combine(_source, tag.Source);
            return new FlagsHandle(source, _mask & ~tag.Bit);
        }

        public FlagsHandle Union(in FlagsHandle other) => new(Combine(_source, other._source), _mask | other._mask);
        public FlagsHandle Intersect(in FlagsHandle other) => new(Combine(_source, other._source), _mask & other._mask);
        public FlagsHandle Except(in FlagsHandle other) => new(Combine(_source, other._source), _mask & ~other._mask);

        public static FlagsHandle operator |(FlagsHandle a, FlagsHandle b) => a.Union(b);
        public static FlagsHandle operator &(FlagsHandle a, FlagsHandle b) => a.Intersect(b);
        public static FlagsHandle operator |(FlagsHandle a, TagHandle b) => a.With(b);

        public bool Equals(FlagsHandle other) => _source == other._source && _mask == other._mask;
        public override bool Equals(object? obj) => obj is FlagsHandle other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(_source, _mask);
        public override string ToString() => $"Flags({_source}:{_mask})";

        public static bool operator ==(FlagsHandle left, FlagsHandle right) => left.Equals(right);
        public static bool operator !=(FlagsHandle left, FlagsHandle right) => !left.Equals(right);

        /// <summary>An invalid (default) side adopts the source of the other side.</summary>
        private static TagsSourceId Combine(TagsSourceId a, TagsSourceId b)
        {
            CheckSameSource(a, b);
            return a.IsValid ? a : b;
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_ASSERTIONS")]
        private static void CheckSameSource(TagsSourceId a, TagsSourceId b)
        {
            if (a.IsValid && b.IsValid && a != b)
                throw new InvalidOperationException("Cannot combine tags of different sources.");
        }
    }
}
