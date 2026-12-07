using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public struct CastData
    {
        public Vector3 GlobalOffset;
        public Vector3 Direction;
        public float Skin;
        public float MaxDistance;
        public CastQueryParameters QueryParameters;

        public CastData(Vector3 direction, Vector3 globalOffset = default, float skin = 0.05f,
            float maxDistance = Mathf.Infinity, QueryParameters? queryParameters = null)
        {
            GlobalOffset = globalOffset;
            Direction = direction;
            Skin = skin;
            MaxDistance = Mathf.Approximately(maxDistance, Mathf.Infinity) ? Mathf.Infinity : maxDistance + skin;
            QueryParameters = queryParameters ?? CastQueryParameters.Default;
        }

        public CastData WithLocalDirection(Transform origin)
        {
            var localDirection = origin.TransformDirection(Direction);
            return new CastData(localDirection, GlobalOffset, Skin, MaxDistance, QueryParameters);
        }
    }
}