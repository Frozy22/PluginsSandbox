using System;
using FrozenBox.Utils;
using R3;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Assertions;

namespace FrozenBox.StatsSystem.Network
{
    /// <summary>
    /// Replicated stats. Only the authority (the owner in Distributed Authority) mutates them;
    /// every change is published as a full snapshot that other peers and late joiners apply.
    /// </summary>
    public class NetworkStatsController : NetworkBehaviour
    {
        [SerializeField] private StatsDescAsset _statsDescAsset = null!;
        [SerializeField] private bool _isRequireSync = true;

        private readonly NetworkVariable<NetworkStatsSnapshot> _snapshot = new(default,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private Stats? _stats;
        private NetworkStatsSnapshot _initialState;
        private DisposableBag _statsObservers;
        private bool _isApplyingSnapshot;

        public bool CanWrite => IsSpawned && HasAuthority;

        /// <summary>Mutable stats of the authority. Changes replicate automatically.</summary>
        public Stats GetStats()
        {
            Assert.IsTrue(HasAuthority);
            FrAssert.IsNotNull(_stats);
            return _stats;
        }

        /// <summary>Current stats on any peer: the authority's own state or the replicated snapshot.</summary>
        public Stats.IReadOnly GetReadonlyStats()
        {
            Assert.IsTrue(HasAuthority || _isRequireSync);
            FrAssert.IsNotNull(_stats);
            return _stats;
        }

        private void Awake()
        {
            NetworkStatsSnapshot.RegisterDeltaSerialization();
            _stats = _statsDescAsset.Desc.Create();
            _initialState = NetworkStatsSnapshot.Capture(_stats, 0);
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            FrAssert.IsNotNull(_stats);
            if (!_isRequireSync) return;

            _snapshot.OnValueChanged += HandleSnapshotChanged;
            if (HasAuthority) PublishSnapshot();
            else ApplySnapshot(_snapshot.Value);

            // Observe every local instance so that gaining ownership does not require resubscribing.
            foreach (var (_, stat) in _stats)
                stat.OnChanged.Subscribe(_ => HandleLocalChange()).AddTo(ref _statsObservers);
        }

        private void HandleLocalChange()
        {
            if (_isApplyingSnapshot || !IsSpawned || !_isRequireSync || !HasAuthority) return;
            PublishSnapshot();
        }

        private void PublishSnapshot()
        {
            FrAssert.IsNotNull(_stats);
            _snapshot.Value = NetworkStatsSnapshot.Capture(_stats, _snapshot.Value.Revision + 1);
        }

        private void HandleSnapshotChanged(NetworkStatsSnapshot previousValue, NetworkStatsSnapshot newValue)
        {
            if (!HasAuthority) ApplySnapshot(newValue);
        }

        private void ApplySnapshot(NetworkStatsSnapshot snapshot)
        {
            FrAssert.IsNotNull(_stats);
            _isApplyingSnapshot = true;
            try
            {
                snapshot.ApplyTo(_stats);
            }
            finally
            {
                _isApplyingSnapshot = false;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (_isRequireSync) _snapshot.OnValueChanged -= HandleSnapshotChanged;
            _statsObservers.Dispose();
            _statsObservers = default;
            ApplySnapshot(_initialState);
            base.OnNetworkDespawn();
        }

        public override void OnDestroy()
        {
            _statsObservers.Dispose();
            _stats?.Dispose();
            base.OnDestroy();
        }
    }
}