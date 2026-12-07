#if HAS_NETCODE_GO
using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public struct NetCollisionData : INetworkSerializable
    {
        public Vector3 Point;
        public Vector3 Normal;

        public NetCollisionData(Vector3 point, Vector3 normal)
        {
            Point = point;
            Normal = normal;
        }

        public NetCollisionData(ContactPoint contactPoint)
        {
            Point = contactPoint.point;
            Normal = contactPoint.normal;
        }

        public NetCollisionData(RaycastHit hit)
        {
            Point = hit.point;
            Normal = hit.normal;
        }

        public static NetCollisionData FromContact(ContactPoint contactPoint)
        {
            return new NetCollisionData(contactPoint);
        }

        public static NetCollisionData FromHit(RaycastHit hit)
        {
            return new NetCollisionData(hit);
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Point);
            serializer.SerializeValue(ref Normal);
        }
    }
}
#endif
