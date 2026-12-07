using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public struct SphereShapeWrapper : ISphereShape
    {
        [field: SerializeField] public SphereCollider Collider { get; private set; }

        public float Radius => Collider.radius;
        public Vector3 Offset => Collider.center;

        public SphereShapeWrapper(SphereCollider collider)
        {
            Collider = collider;
        }

        public static implicit operator SphereShapeWrapper(SphereCollider collider) => new(collider);
    }
}