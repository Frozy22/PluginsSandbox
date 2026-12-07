using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools.CastFilters
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage.CastFilters", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public class CastHitFilterOr : CastHitFilterBase
    {
        [SerializeReference, SerializeReferenceDropdown]
        private ICastHitFilter[] _castHitFilters = null!;

        public override bool CanPass(RaycastHit hit)
            => _castHitFilters.Any(filter => filter.CanPass(hit));
    }
}