using Unity.Netcode;
using UnityEngine;

namespace FrozenBox.Networking
{
    public interface INetObjectDesc
    {
        public NetworkObject Spawn(Vector3 position, Quaternion rotation);
    }
}