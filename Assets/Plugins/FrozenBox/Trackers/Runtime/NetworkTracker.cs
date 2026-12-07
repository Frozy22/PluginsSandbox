#if HAS_NETCODE_GO
using System;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Trackers
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Trackers", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public struct NetworkTracker : INetworkTracker, IEquatable<NetworkTracker>
    {
        public NetworkTransform Transform;

        public bool IsValid => Transform != null;
        public Vector3 Position => Transform.transform.position;
        public Quaternion Rotation => Transform.transform.rotation;

        private NetworkBehaviourReference _reference;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsWriter)
                _reference = new NetworkBehaviourReference(Transform);

            serializer.SerializeValue(ref _reference);

            if (serializer.IsReader)
                _reference.TryGet(out Transform);
        }

        public static implicit operator NetworkTracker(NetworkTransform transform) => new() { Transform = transform };

        [MovedFrom(false, sourceNamespace: "FrozenBox.Trackers", sourceAssembly: "Assembly-CSharp",
            sourceClassName: "NetworkTracker/Wrapper")]
        [Serializable]
        public class Wrapper : ITrackerWrapper<NetworkTracker>
        {
            [field: SerializeField] public NetworkTracker ExactTracker { get; private set; }
        }

        public bool Equals(NetworkTracker other) => Transform.Equals(other.Transform);
        public bool Equals(ITracker? obj) => obj is NetworkTracker other && Equals(other);
        public override bool Equals(object? obj) => obj is NetworkTracker other && Equals(other);
        public override int GetHashCode() => Transform.GetHashCode();
    }
}
#endif
