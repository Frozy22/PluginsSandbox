using System;
using R3;
using Unity.Netcode;
using UnityEngine.SceneManagement;

namespace FrozenBox.Utils
{
    public static class NetworkUtils
    {
        public static bool IsSessionAuthority(NetworkManager manager)
            => manager != null && manager.IsListening && (manager.DistributedAuthorityMode
                ? manager.LocalClient.IsSessionOwner
                : manager.IsServer);

        public static ulong SessionAuthorityId(NetworkManager manager)
            => manager.DistributedAuthorityMode ? manager.CurrentSessionOwner : NetworkManager.ServerClientId;

        public static IDisposable NetworkManagerProxy(Action<NetworkManager>? onInstantiated,
            Action<NetworkManager>? onDestroying = null)
        {
            if (onInstantiated != null) NetworkManager.OnInstantiated += onInstantiated;
            if (onDestroying != null) NetworkManager.OnDestroying += onDestroying;
            if (NetworkManager.Singleton != null) onInstantiated?.Invoke(NetworkManager.Singleton);

            return Disposable.Create(() =>
            {
                if (onInstantiated != null) NetworkManager.OnInstantiated -= onInstantiated;
                if (onDestroying != null) NetworkManager.OnDestroying -= onDestroying;
            });
        }

        public static IDisposable StartServerProxy(NetworkManager networkManager, Action? onStarted,
            Action<bool>? onStopped = null)
        {
            if (onStarted != null) networkManager.OnServerStarted += onStarted;
            if (onStopped != null) networkManager.OnServerStopped += onStopped;
            if (networkManager.IsServer) onStarted?.Invoke();

            return Disposable.Create(() =>
            {
                if (networkManager == null) return;
                if (onStarted != null) networkManager.OnServerStarted -= onStarted;
                if (onStopped != null) networkManager.OnServerStopped -= onStopped;
            });
        }

        public static IDisposable StartClientProxy(NetworkManager networkManager, Action? onStarted,
            Action<bool>? onStopped = null)
        {
            if (onStarted != null) networkManager.OnClientStarted += onStarted;
            if (onStopped != null) networkManager.OnClientStopped += onStopped;
            if (networkManager.IsClient) onStarted?.Invoke();

            return Disposable.Create(() =>
            {
                if (networkManager == null) return;
                if (onStarted != null) networkManager.OnClientStarted -= onStarted;
                if (onStopped != null) networkManager.OnClientStopped -= onStopped;
            });
        }

        public static IDisposable StartProxy(NetworkManager networkManager, Action? onStarted,
            Action<bool>? onStopped = null)
        {
            var clientProxy = StartClientProxy(networkManager, onStarted, onStopped);
            var serverProxy = StartServerProxy(networkManager, onStarted, onStopped);

            return Disposable.Create(() =>
            {
                clientProxy.Dispose();
                serverProxy.Dispose();
            });
        }

        public static IDisposable SceneLoadedProxy(NetworkManager networkManager, Action<Scene>? onLoaded,
            Action<Scene>? onUnloaded = null)
        {
            NetworkSceneManager.SceneEventDelegate eventDelegate = sceneEvent =>
            {
                if (sceneEvent.SceneEventType == SceneEventType.LoadEventCompleted) onLoaded?.Invoke(sceneEvent.Scene);
                else if (sceneEvent.SceneEventType == SceneEventType.UnloadEventCompleted)
                    onUnloaded?.Invoke(sceneEvent.Scene);
            };
            networkManager.SceneManager.OnSceneEvent += eventDelegate;

            return Disposable.Create(() =>
            {
                if (networkManager?.SceneManager != null)
                    networkManager.SceneManager.OnSceneEvent -= eventDelegate;
            });
        }

        public static IDisposable SceneLoadedProxy(NetworkManager networkManager, Scene targetScene, Action? onLoaded,
            Action? onUnloaded = null)
        {
            NetworkSceneManager.SceneEventDelegate eventDelegate = sceneEvent =>
            {
                if (sceneEvent.SceneName != targetScene.name) return;
                if (sceneEvent.SceneEventType == SceneEventType.LoadEventCompleted) onLoaded?.Invoke();
                else if (sceneEvent.SceneEventType == SceneEventType.UnloadEventCompleted) onUnloaded?.Invoke();
            };
            networkManager.SceneManager.OnSceneEvent += eventDelegate;
            if (networkManager.SceneManager.GetSynchronizedScenes().Contains(targetScene)) onLoaded?.Invoke();

            return Disposable.Create(() =>
            {
                if (networkManager?.SceneManager != null)
                    networkManager.SceneManager.OnSceneEvent -= eventDelegate;
            });
        }
    }
}