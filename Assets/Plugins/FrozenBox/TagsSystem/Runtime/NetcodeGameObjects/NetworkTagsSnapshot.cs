#if HAS_NETCODE_GO
using System;
using System.Linq;
using Unity.Netcode;

namespace FrozenBox.TagsSystem.Networking
{
    /// <summary>
    /// Full tag state of an object, sorted by source id, for late joiners. A published snapshot is never
    /// modified: every write creates a new instance, so NGO's change detection sees the difference.
    /// </summary>
    public sealed class NetworkTagsSnapshot : INetworkSerializable, IEquatable<NetworkTagsSnapshot>
    {
        public NetFlagsHandle[] Flags = Array.Empty<NetFlagsHandle>();

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            var count = Flags.Length;
            serializer.SerializeValue(ref count);
            if (serializer.IsReader)
            {
                if (count < 0 || count > 1024) throw new InvalidOperationException($"Invalid tags snapshot size {count}.");
                Flags = new NetFlagsHandle[count];
            }

            for (var i = 0; i < count; i++) serializer.SerializeValue(ref Flags[i]);
        }

        public bool Equals(NetworkTagsSnapshot? other) => other != null && Flags.SequenceEqual(other.Flags);
        public override bool Equals(object? obj) => obj is NetworkTagsSnapshot other && Equals(other);
        public override int GetHashCode() => Flags.Length;
    }
}
#endif
