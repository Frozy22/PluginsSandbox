using UnityEngine;

namespace FrozenBox.PhysicsTools.CastFilters
{
    public interface ICastHitFilter
    {
        public bool CanPass(RaycastHit hit);
    }
}