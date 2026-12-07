using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Trackers
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Trackers", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public struct TransformTracker : ITracker, IEquatable<TransformTracker>
    {
        public Transform Transform;

        public bool IsValid => Transform != null;
        public Vector3 Position => Transform.transform.position;
        public Quaternion Rotation => Transform.transform.rotation;

        public static implicit operator TransformTracker(Transform transform) => new() { Transform = transform };

        [MovedFrom(false, sourceNamespace: "FrozenBox.Trackers", sourceAssembly: "Assembly-CSharp",
            sourceClassName: "TransformTracker/Wrapper")]
        [Serializable]
        public class Wrapper : ITrackerWrapper<TransformTracker>
        {
            [field: SerializeField] public TransformTracker ExactTracker { get; private set; }
        }

        public bool Equals(TransformTracker other) => Transform.Equals(other.Transform);
        public bool Equals(ITracker? obj) => obj is TransformTracker other && Equals(other);
        public override bool Equals(object? obj) => obj is TransformTracker other && Equals(other);
        public override int GetHashCode() => Transform.GetHashCode();
    }
}