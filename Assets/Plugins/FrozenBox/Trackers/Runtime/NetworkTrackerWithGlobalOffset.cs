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
    public struct NetworkTrackerWithGlobalOffset : INetworkTracker, IEquatable<NetworkTrackerWithGlobalOffset>
    {
        public NetworkTransform Transform;
        public Vector3 OffsetPosition;
        public Quaternion OffsetRotation;

        public bool IsValid => Transform != null;
        public Vector3 Position => Transform.transform.position + OffsetPosition;
        public Quaternion Rotation => Transform.transform.rotation * OffsetRotation;

        private NetworkBehaviourReference _reference;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsWriter)
                _reference = new NetworkBehaviourReference(Transform);

            serializer.SerializeValue(ref _reference);
            serializer.SerializeValue(ref OffsetPosition);
            serializer.SerializeValue(ref OffsetRotation);

            if (serializer.IsReader)
                _reference.TryGet(out Transform);
        }

        [MovedFrom(false, sourceNamespace: "FrozenBox.Trackers", sourceAssembly: "Assembly-CSharp",
            sourceClassName: "NetworkTrackerWithGlobalOffset/Wrapper")]
        [Serializable]
        public class Wrapper : ITrackerWrapper<NetworkTrackerWithGlobalOffset>
        {
            [field: SerializeField] public NetworkTrackerWithGlobalOffset ExactTracker { get; private set; }
        }

        public bool Equals(NetworkTrackerWithGlobalOffset other)
            => Transform.Equals(other.Transform) && OffsetPosition.Equals(other.OffsetPosition)
                                                 && OffsetRotation.Equals(other.OffsetRotation);

        public bool Equals(ITracker? obj) => obj is NetworkTrackerWithGlobalOffset other && Equals(other);
        public override bool Equals(object? obj) => obj is NetworkTrackerWithGlobalOffset other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Transform, OffsetPosition, OffsetRotation);
    }
}
#endif
