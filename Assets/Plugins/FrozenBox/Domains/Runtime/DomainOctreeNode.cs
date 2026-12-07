using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Domains
{
    [Serializable]
    [MovedFrom(false, sourceNamespace: "FrozenBox", sourceAssembly: "Assembly-CSharp")]
    public class DomainOctreeNode
    {
        public Bounds Bounds;
        public List<Collider> IncludeColliders = new();
        public List<Collider> ExcludeColliders = new();
        [SerializeReference] public DomainOctreeNode[]? Children = null;
    }
}