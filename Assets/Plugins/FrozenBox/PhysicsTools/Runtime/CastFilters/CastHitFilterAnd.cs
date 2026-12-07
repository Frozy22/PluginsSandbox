using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools.CastFilters
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage.CastFilters", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public class CastHitFilterAnd : CastHitFilterBase
    {
        [SerializeReference, SerializeReferenceDropdown]
        private ICastHitFilter[] _castHitFilters = null!;

        public override bool CanPass(RaycastHit hit)
            => _castHitFilters.All(filter => filter.CanPass(hit));
    }
}