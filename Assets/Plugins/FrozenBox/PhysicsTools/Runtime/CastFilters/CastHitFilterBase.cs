using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools.CastFilters
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage.CastFilters", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public abstract class CastHitFilterBase : ICastHitFilter
    {
        public abstract bool CanPass(RaycastHit hit);
    }
}