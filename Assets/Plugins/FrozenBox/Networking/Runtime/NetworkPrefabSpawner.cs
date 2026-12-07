using System;
using FrozenBox.Networking;
using FrozenBox.Networking.FrozenBox.Networking.Runtime;
using R3;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Assertions;

namespace FrozenBox
{
    public class NetworkPrefabSpawner : NetworkBehaviour
    {
        [SerializeReference, SerializeReferenceDropdown]
        private INetObjectDesc _objectDesc = new NetObjectDesc();

        [SerializeField] private bool _spawnOnStart;

        public void SpawnFree()
        {
            Spawn();
        }

        public NetworkObject Spawn()
        {
            Assert.IsTrue(HasAuthority);
            return _objectDesc.Spawn(transform.position, transform.rotation);
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (_spawnOnStart && HasAuthority) Spawn();
        }
    }
}