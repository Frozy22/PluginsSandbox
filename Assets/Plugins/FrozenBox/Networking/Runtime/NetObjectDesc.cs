using System;
using Unity.Netcode;
using UnityEngine;

namespace FrozenBox.Networking
{
    [Serializable]
    public class NetObjectDesc : INetObjectDesc
    {
        [SerializeField] private NetworkObject _prefab = null!;

        public NetworkObject Spawn(Vector3 position, Quaternion rotation)
            => _prefab.InstantiateAndSpawn(NetworkManager.Singleton, position: position, rotation: rotation);
    }
}