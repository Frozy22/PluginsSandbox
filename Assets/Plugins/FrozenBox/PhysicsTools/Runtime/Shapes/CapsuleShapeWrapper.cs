using System;
using FrozenBox.Utils;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public struct CapsuleShapeWrapper : ICapsuleShape
    {
        [field: SerializeField] public CapsuleCollider Collider { get; private set; }

        public float Radius => Collider.radius;
        public float Height => Collider.height;
        public Vector3 Offset => Collider.center;
        public CapsuleAttach Attach => CapsuleAttach.Center;
        public Axis Direction => (Axis)Collider.direction;

        public CapsuleShapeWrapper(CapsuleCollider collider)
        {
            Collider = collider;
        }

        public static implicit operator CapsuleShapeWrapper(CapsuleCollider collider) => new(collider);
    }
}