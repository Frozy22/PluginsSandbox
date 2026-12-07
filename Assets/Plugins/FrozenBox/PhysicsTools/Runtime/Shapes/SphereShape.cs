using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage", sourceAssembly: "Assembly-CSharp")]
    [System.Serializable]
    public struct SphereShape : ISphereShape
    {
        [field: SerializeField] public float Radius { get; set; }
        [field: SerializeField] public Vector3 Offset { get; set; }
    }
}