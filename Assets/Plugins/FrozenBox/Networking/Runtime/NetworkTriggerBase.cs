using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

namespace FrozenBox.Networking.FrozenBox.Networking.Runtime
{
    [RequireComponent(typeof(Collider))]
    public abstract class NetworkTriggerBase<TTarget> : MonoBehaviour where TTarget : NetworkBehaviour
    {
        [SerializeField] private bool _canInvokeClientServerOnHost;
        [SerializeField] private UnityEvent _hostOnTriggerEnter = null!;
        [SerializeField] private UnityEvent _clientOnTriggerEnter = null!;
        [SerializeField] private UnityEvent _serverOnTriggerEnter = null!;
        [SerializeField] private UnityEvent<TTarget> _serverOnTriggerEnterWithTarget = null!;

        [SerializeField, ReadOnly] private Collider _collider = null!;

        private void OnValidate()
        {
            _collider = GetComponent<Collider>();
            _collider.isTrigger = true;
        }

        protected virtual void OnEnterHost(TTarget target)
        {
        }

        protected virtual void OnEnterClient(TTarget target)
        {
        }

        protected virtual void OnEnterServer(TTarget target)
        {
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.TryGetComponent<TTarget>(out var target))
            {
                if (!target.NetworkManager.DistributedAuthorityMode && target.IsHost)
                {
                    _hostOnTriggerEnter.Invoke();
                    OnEnterHost(target);
                    if (!_canInvokeClientServerOnHost) return;
                }

                if (target.HasAuthority)
                {
                    _serverOnTriggerEnter.Invoke();
                    OnEnterServer(target);
                }

                if (target.IsClient)
                {
                    _clientOnTriggerEnter.Invoke();
                    OnEnterClient(target);
                }
            }
        }
    }

    [RequireComponent(typeof(Collider))]
    public abstract class NetworkTriggerBase<TTarget, TGetter> : MonoBehaviour
        where TGetter : NetworkTriggerBase<TTarget, TGetter>.GetterBase, new()
    {
        [SerializeField] private bool _canInvokeClientServerOnHost;
        [SerializeField] private UnityEvent _hostOnTriggerEnter = null!;
        [SerializeField] private UnityEvent _clientOnTriggerEnter = null!;
        [SerializeField] private UnityEvent _serverOnTriggerEnter = null!;

        [SerializeField, ReadOnly] private Collider _collider = null!;

        private static readonly TGetter Getter = Activator.CreateInstance<TGetter>();

        private void OnValidate()
        {
            _collider = GetComponent<Collider>();
            _collider.isTrigger = true;
        }

        protected virtual void OnEnterHost(TTarget target)
        {
        }

        protected virtual void OnEnterClient(TTarget target)
        {
        }

        protected virtual void OnEnterServer(TTarget target)
        {
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.TryGetComponent<TTarget>(out var target))
            {
                var netTarget = Getter.GetFrom(target);

                if (!netTarget.NetworkManager.DistributedAuthorityMode && netTarget.IsHost)
                {
                    _hostOnTriggerEnter.Invoke();
                    OnEnterHost(target);
                    if (!_canInvokeClientServerOnHost) return;
                }

                if (netTarget.HasAuthority)
                {
                    _serverOnTriggerEnter.Invoke();
                    OnEnterServer(target);
                }

                if (netTarget.IsClient)
                {
                    _clientOnTriggerEnter.Invoke();
                    OnEnterClient(target);
                }
            }
        }

        public abstract class GetterBase
        {
            public abstract NetworkBehaviour GetFrom(TTarget target);
        }
    }
}