using System;
using System.Collections.Generic;
using FrozenBox.Utils;
using R3;
using Unity.Netcode;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Assertions;

namespace FrozenBox.Networking
{
    [AutoStaticsCleanup]
    public abstract partial class NetworkSingleton<TInstance> : NetworkBehaviour
        where TInstance : NetworkSingleton<TInstance>
    {
        public static event Action<TInstance>? OnInstanceCreated;
        public static event Action<TInstance>? OnInstanceDestroying;

        public static IDisposable CreateProxy(Action<TInstance>? onCreated, Action<TInstance>? onDestroying)
        {
            if (onCreated != null) OnInstanceCreated += onCreated;
            if (onDestroying != null) OnInstanceDestroying += onDestroying;
            if (Instance != null) onCreated?.Invoke(Instance);

            return Disposable.Create(() =>
            {
                if (onCreated != null) OnInstanceCreated -= onCreated;
                if (onDestroying != null) OnInstanceDestroying -= onDestroying;
            });
        }

        private static readonly Dictionary<NetworkManager, TInstance> Instances = new();
        public static TInstance? Instance => GetInstance(NetworkManager.Singleton);

        public static TInstance? GetInstance(NetworkManager manager)
            => manager != null && Instances.TryGetValue(manager, out var instance) ? instance : null;

        protected override void OnNetworkPreSpawn(ref NetworkManager networkManager)
        {
            base.OnNetworkPreSpawn(ref networkManager);

            FrAssert.IsNull(GetInstance(networkManager), "Singleton already created for this NetworkManager");
            Instances[networkManager] = (TInstance)this;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            FrAssert.IsNotNull(GetInstance(NetworkManager), "Singleton instance not created");
            Assert.AreEqual(GetInstance(NetworkManager), this, "This instance not is actual Singleton instance");
            OnInstanceCreated?.Invoke((TInstance)this);
        }

        public override void OnNetworkPreDespawn()
        {
            FrAssert.IsNotNull(GetInstance(NetworkManager), "Singleton instance not created");
            Assert.AreEqual(GetInstance(NetworkManager), this, "This instance not is actual Singleton instance");
            OnInstanceDestroying?.Invoke((TInstance)this);
            base.OnNetworkPreDespawn();
        }

        public override void OnNetworkDespawn()
        {
            FrAssert.IsNotNull(GetInstance(NetworkManager), "Singleton instance not created");
            Assert.AreEqual(GetInstance(NetworkManager), this, "This instance not is actual Singleton instance");
            Instances.Remove(NetworkManager);
            base.OnNetworkDespawn();
        }
    }
}