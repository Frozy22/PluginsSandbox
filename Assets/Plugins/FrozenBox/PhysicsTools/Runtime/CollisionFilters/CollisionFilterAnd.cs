using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools.CollisionFilters
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage.CollisionFilters", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public class CollisionFilterAnd : CollisionFilterBase
    {
        [SerializeReference, SerializeReferenceDropdown]
        private ICollisionFilter[] _collisionFilters = null!;

        public override bool CanPass(Collision other)
            => _collisionFilters.All(filter => filter.CanPass(other));

        public override bool CanPass(Collider other)
            => _collisionFilters.All(filter => filter.CanPass(other));
    }
}