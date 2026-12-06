#if HAS_NETCODE_GO
using System;
using Unity.Netcode;

namespace FrozenBox.TagsSystem.Networking
{
    /// <summary>
    /// A tag for RPCs and network variables: source id and index only (5 bytes). The receiver rebuilds the
    /// subtree from its own source asset; without the asset the subtree contains the tag only.
    /// </summary>
    public struct NetTagHandle : INetworkSerializeByMemcpy, IEquatable<NetTagHandle>
    {
        public uint Source;
        public byte Index;

        public static implicit operator NetTagHandle(TagHandle tag) => new() { Source = tag.Source.Value, Index = (byte)tag.Index };

        public static implicit operator TagHandle(NetTagHandle tag)
        {
            var source = new TagsSourceId(tag.Source);
            if (!source.IsValid) return default;
            return TagsConfig.TryGetSource(source, out var asset) && asset.TryGetTagByIndex(tag.Index, out var handle)
                ? handle
                : new TagHandle(source, tag.Index, TagMask256.Bit(tag.Index));
        }

        public bool Equals(NetTagHandle other) => Source == other.Source && Index == other.Index;
        public override bool Equals(object? obj) => obj is NetTagHandle other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Source, Index);
    }

    /// <summary>A set of explicit tags of one source for RPCs and network variables (36 bytes).</summary>
    public struct NetFlagsHandle : INetworkSerializeByMemcpy, IEquatable<NetFlagsHandle>
    {
        public uint Source;
        public TagMask256 Mask;

        public static implicit operator NetFlagsHandle(FlagsHandle flags) => new() { Source = flags.Source.Value, Mask = flags.Mask };
        public static implicit operator FlagsHandle(NetFlagsHandle flags) => new(new TagsSourceId(flags.Source), flags.Mask);

        public bool Equals(NetFlagsHandle other) => Source == other.Source && Mask == other.Mask;
        public override bool Equals(object? obj) => obj is NetFlagsHandle other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Source, Mask);
    }
}
#endif
