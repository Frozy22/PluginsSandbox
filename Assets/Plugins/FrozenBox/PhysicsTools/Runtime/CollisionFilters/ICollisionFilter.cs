using UnityEngine;

namespace FrozenBox.PhysicsTools.CollisionFilters
{
    public interface ICollisionFilter
    {
        public bool CanPass(Collision other);
        public bool CanPass(Collider other);
    }
}