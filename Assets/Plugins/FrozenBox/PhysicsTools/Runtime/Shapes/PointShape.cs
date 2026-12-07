using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public struct PointShape : IPointShape
    {
        [field: SerializeField] public Vector3 Position { get; set; }
    }
}