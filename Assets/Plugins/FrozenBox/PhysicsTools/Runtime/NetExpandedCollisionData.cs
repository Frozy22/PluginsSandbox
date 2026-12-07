#if HAS_NETCODE_GO
using System;
using System.Linq;
using FrozenBox.Networking;
using JetBrains.Annotations;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.PhysicsTools
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.PhysicPackage", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public struct NetExpandedCollisionData : INetworkSerializable
    {
        public Vector3 Point;
        public Vector3 Normal;

        public Collider? SelfCollider => _selfColliderHolder?.Component;
        public Collider? OtherCollider => _otherColliderHolder?.Component;

        private NetColliderHolder? _selfColliderHolder;
        private NetworkBehaviourReference _selfBehaviourReference;

        private NetColliderHolder? _otherColliderHolder;
        private NetworkBehaviourReference _otherBehaviourReference;

        public NetExpandedCollisionData(Vector3 point, Vector3 normal,
            Collider? selfCollider = null, Collider? otherCollider = null)
        {
            Point = point;
            Normal = normal;

            _selfColliderHolder = null;
            _otherColliderHolder = null;
            _selfBehaviourReference = default;
            _otherBehaviourReference = default;

            if (selfCollider != null)
            {
                _selfColliderHolder = TryFindHolder(selfCollider);
                _selfBehaviourReference = new NetworkBehaviourReference(_selfColliderHolder!);
            }

            if (otherCollider != null)
            {
                _otherColliderHolder = TryFindHolder(otherCollider);
                _otherBehaviourReference = new NetworkBehaviourReference(_otherColliderHolder!);
            }
        }

        public static NetExpandedCollisionData FromContact(ContactPoint contactPoint,
            bool requiredSelfCollider = false, bool requiredOtherCollider = false)
        {
            var selfCollider = requiredSelfCollider ? contactPoint.thisCollider : null;
            var otherCollider = requiredOtherCollider ? contactPoint.otherCollider : null;

            return new NetExpandedCollisionData(contactPoint.point, contactPoint.normal, selfCollider, otherCollider);
        }

        public static NetExpandedCollisionData FromHit(RaycastHit hit,
            bool requiredOtherCollider = false, Collider? selfCollider = null)
        {
            var otherCollider = requiredOtherCollider ? hit.collider : null;

            return new NetExpandedCollisionData(hit.point, hit.normal, selfCollider, otherCollider);
        }

        private static NetColliderHolder? TryFindHolder(Collider collider)
            => collider.GetComponents<NetColliderHolder>().FirstOrDefault(component => component.Component == collider);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Point);
            serializer.SerializeValue(ref Normal);

            if (serializer.IsWriter)
            {
                _selfBehaviourReference = new NetworkBehaviourReference(_selfColliderHolder!);
                serializer.SerializeValue(ref _selfBehaviourReference);

                _otherBehaviourReference = new NetworkBehaviourReference(_otherColliderHolder!);
                serializer.SerializeValue(ref _otherBehaviourReference);
            }
            else
            {
                serializer.SerializeValue(ref _selfBehaviourReference);

                if (!_selfBehaviourReference.TryGet<NetColliderHolder>(out _selfColliderHolder))
                    _selfColliderHolder = null;

                serializer.SerializeValue(ref _otherBehaviourReference);

                if (!_otherBehaviourReference.TryGet<NetColliderHolder>(out _otherColliderHolder))
                    _otherColliderHolder = null;
            }
        }
    }
}
#endif
