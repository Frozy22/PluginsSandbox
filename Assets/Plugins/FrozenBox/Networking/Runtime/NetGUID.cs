using System;
using Unity.Netcode;
using UnityEngine;

namespace FrozenBox.Networking.FrozenBox.Networking.Runtime
{
    public struct NetGuid : INetworkSerializeByMemcpy, IEquatable<NetGuid>
    {
        private GUID _guid;
        private NetGuid(GUID guid) => _guid = guid;

        public static implicit operator GUID(NetGuid guid) => guid._guid;
        public static implicit operator NetGuid(GUID guid) => new(guid);

        public bool Equals(NetGuid other) => _guid.Equals(other._guid);
        public override bool Equals(object? obj) => obj is NetGuid other && Equals(other);
        public override int GetHashCode() => _guid.GetHashCode();

        public static bool operator ==(NetGuid left, NetGuid right) => left.Equals(right);
        public static bool operator ==(NetGuid left, GUID right) => left._guid.Equals(right);
        public static bool operator !=(NetGuid left, NetGuid right) => !left.Equals(right);
        public static bool operator !=(NetGuid left, GUID right) => !left._guid.Equals(right);
    }
}