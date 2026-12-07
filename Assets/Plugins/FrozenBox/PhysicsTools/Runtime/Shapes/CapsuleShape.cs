using FrozenBox.Utils;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage", sourceAssembly: "Assembly-CSharp")]
    [System.Serializable]
    public struct CapsuleShape : ICapsuleShape
    {
        [field: SerializeField] public float Radius { get; set; }
        [field: SerializeField] public float Height { get; set; }
        [field: SerializeField] public CapsuleAttach Attach { get; set; }
        [field: SerializeField] public Axis Direction { get; set; }
        [field: SerializeField] public Vector3 Offset { get; set; }
    }
}