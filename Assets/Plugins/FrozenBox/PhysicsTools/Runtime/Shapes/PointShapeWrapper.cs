using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public struct PointShapeWrapper : IPointShape
    {
        [field: SerializeField] public Transform Transform { get; private set; }

        public Vector3 Position => Transform.position;

        public PointShapeWrapper(Transform transform)
        {
            Transform = transform;
        }

        public static implicit operator PointShapeWrapper(Transform transform) => new(transform);
    }
}