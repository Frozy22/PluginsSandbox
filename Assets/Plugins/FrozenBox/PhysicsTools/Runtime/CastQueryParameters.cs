using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public struct CastQueryParameters
    {
        /// <summary>
        ///   <para>Create a default QueryParameters struct.</para>
        /// </summary>
        public static CastQueryParameters Default => new(Physics.DefaultRaycastLayers);

        /// <summary>
        ///   <para>A LayerMask that is used to selectively filter which colliders are considered when casting a ray.</para>
        /// </summary>
        public LayerMask LayerMask;

        /// <summary>
        ///   <para>Whether raycast batch query should hit multiple faces.</para>
        /// </summary>
        public bool HitMultipleFaces;

        /// <summary>
        ///   <para>Whether queries hit Triggers by default.</para>
        /// </summary>
        public QueryTriggerInteraction HitTriggers;

        /// <summary>
        ///   <para>Whether physics queries should hit back-face triangles.</para>
        /// </summary>
        public bool HitBackfaces;

        public CastQueryParameters(int layerMask = -5, bool hitMultipleFaces = false,
            QueryTriggerInteraction hitTriggers = QueryTriggerInteraction.UseGlobal, bool hitBackfaces = false)
        {
            LayerMask = layerMask;
            HitMultipleFaces = hitMultipleFaces;
            HitTriggers = hitTriggers;
            HitBackfaces = hitBackfaces;
        }

        public static implicit operator QueryParameters(CastQueryParameters castQueryParameters)
            => new(castQueryParameters.LayerMask, castQueryParameters.HitMultipleFaces,
                castQueryParameters.HitTriggers, castQueryParameters.HitBackfaces);

        public static implicit operator CastQueryParameters(QueryParameters queryParameters)
            => new(queryParameters.layerMask, queryParameters.hitMultipleFaces,
                queryParameters.hitTriggers, queryParameters.hitBackfaces);
    }
}