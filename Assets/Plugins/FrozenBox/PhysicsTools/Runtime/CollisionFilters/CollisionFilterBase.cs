using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools.CollisionFilters
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage.CollisionFilters", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public abstract class CollisionFilterBase : ICollisionFilter
    {
        public abstract bool CanPass(Collision other);

        public abstract bool CanPass(Collider other);
    }
}