using System;
using Unity.Netcode;
using UnityEngine;

namespace FrozenBox.Networking
{
    public class NetComponentHolder<T> : NetworkBehaviour where T : Component
    {
        [SerializeField] private T _component = null!;

        public T Component => _component;

        private void OnValidate()
        {
            if (_component != null && _component.gameObject != gameObject)
            {
                Debug.LogError("Components must be the same game object");
                _component = null!;
            }
        }
    }
}