using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools.CollisionFilters
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage.CollisionFilters", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public class CollisionFilterOr : CollisionFilterBase
    {
        [SerializeReference, SerializeReferenceDropdown]
        private ICollisionFilter[] _collisionFilters = null!;

        public override bool CanPass(Collision other)
            => _collisionFilters.Any(filter => filter.CanPass(other));

        public override bool CanPass(Collider other)
            => _collisionFilters.Any(filter => filter.CanPass(other));
    }
}