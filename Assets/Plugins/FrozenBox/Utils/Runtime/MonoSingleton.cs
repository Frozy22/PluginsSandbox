using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Assertions;

namespace FrozenBox.Utils
{
    [AutoStaticsCleanup]
    public abstract partial class MonoSingleton<TInstance> : MonoBehaviour
        where TInstance : MonoSingleton<TInstance>
    {
        [AutoStaticsCleanup] public static event Action<TInstance>? OnInstanceCreated;
        [AutoStaticsCleanup] public static event Action<TInstance>? OnInstanceDestroying;

        public IDisposable CreateProxy(Action<TInstance>? onCreated, Action<TInstance>? onDestroying)
        {
            if (onCreated != null) OnInstanceCreated += onCreated;
            if (onDestroying != null) OnInstanceDestroying += onDestroying;
            if (Instance != null) onCreated?.Invoke(Instance);

            return new ActionDisposable(() =>
            {
                if (onCreated != null) OnInstanceCreated -= onCreated;
                if (onDestroying != null) OnInstanceDestroying -= onDestroying;
            });
        }

        [SerializeField] private bool _dontDestroyOnLoad;

        public static TInstance? Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null)
            {
                enabled = false;
                Assert.IsNull(Instance, "Instance already exists.");
                return;
            }

            Instance = (TInstance)this;

            if (_dontDestroyOnLoad)
                DontDestroyOnLoad(this);

            AwakeInner();
            OnInstanceCreated?.Invoke(Instance);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                OnInstanceDestroying?.Invoke(Instance);
                DestroyInner();
                Instance = null;
            }
            else
            {
                DestroyInner();
            }
        }

        protected virtual void AwakeInner()
        {
        }

        protected virtual void DestroyInner()
        {
        }

        private sealed class ActionDisposable : IDisposable
        {
            private Action? _dispose;

            public ActionDisposable(Action dispose) => _dispose = dispose;

            public void Dispose()
            {
                var dispose = _dispose;
                _dispose = null;
                dispose?.Invoke();
            }
        }
    }
}