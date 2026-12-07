using System;
#if HAS_NETCODE_GO
using Unity.Netcode;
#endif
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Trackers
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Trackers", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public struct ValueTracker : IEquatable<ValueTracker>,
#if HAS_NETCODE_GO
        INetworkTracker
#else
        ITracker
#endif
    {
        public Vector3 PositionValue;
        public Quaternion RotationValue;

        public bool IsValid => true;
        public Vector3 Position => PositionValue;
        public Quaternion Rotation => RotationValue;

#if HAS_NETCODE_GO
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref PositionValue);
            serializer.SerializeValue(ref RotationValue);
        }
#endif

        public static implicit operator ValueTracker(Vector3 position) => new()
            { PositionValue = position, RotationValue = Quaternion.identity };

        [MovedFrom(false, sourceNamespace: "FrozenBox.Trackers", sourceAssembly: "Assembly-CSharp",
            sourceClassName: "ValueTracker/Wrapper")]
        [Serializable]
        public class Wrapper : ITrackerWrapper<ValueTracker>
        {
            [field: SerializeField] public ValueTracker ExactTracker { get; private set; }
        }

        public bool Equals(ValueTracker other) =>
            PositionValue.Equals(other.PositionValue) && RotationValue.Equals(other.RotationValue);

        public bool Equals(ITracker? obj) => obj is ValueTracker other && Equals(other);
        public override bool Equals(object? obj) => obj is ValueTracker other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(PositionValue, RotationValue);
    }
}