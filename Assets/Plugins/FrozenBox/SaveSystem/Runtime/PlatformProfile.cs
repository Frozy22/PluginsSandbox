using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

namespace FrozenBox.SaveSystem
{
    /// <summary>Creates the <see cref="ISavePlatform"/> of a profile; implemented next to the platform SDK.</summary>
    public interface ISavePlatformBackend
    {
        /// <param name="allowCloud">False for Multiplayer Play Mode players, which share the account of the main Editor.</param>
        ISavePlatform Create(IObjectResolver resolver, bool allowCloud);
    }

    /// <summary>
    /// One target platform of the game (PC-Steam, a console...): its save backend, the scripting define that
    /// selects it in a build and an optional parent whose default overrides it inherits.
    /// </summary>
    [CreateAssetMenu(menuName = "FrozenBox/Save System/Platform Profile", fileName = "PlatformProfile")]
    public sealed class PlatformProfile : ScriptableObject
    {
        [Tooltip("Scripting define that selects this profile in a build, e.g. PLATFORM_STEAM.")]
        [SerializeField] private string _define = "";

        [Tooltip("Profile whose default overrides apply under the overrides of this one.")]
        [SerializeField] private PlatformProfile? _parent;

        [SerializeReference, SerializeReferenceDropdown]
        private ISavePlatformBackend? _backend = new OfflineSavePlatformBackend();

        public string Define => _define;
        public PlatformProfile? Parent => _parent;

        /// <summary>The profile and its ancestors, nearest first; stops at a cycle.</summary>
        public static IEnumerable<PlatformProfile> Chain(PlatformProfile profile)
        {
            var visited = new HashSet<PlatformProfile>();
            for (var current = profile; current != null && visited.Add(current); current = current._parent)
                yield return current;
        }

        public static bool HasParentCycle(PlatformProfile profile)
        {
            var visited = new HashSet<PlatformProfile>();
            for (var current = profile; current != null; current = current._parent)
                if (!visited.Add(current))
                    return true;
            return false;
        }

        public ISavePlatform CreatePlatform(IObjectResolver resolver, bool allowCloud)
        {
            if (_backend != null) return _backend.Create(resolver, allowCloud);
            Debug.LogError($"Platform profile '{name}' has no save backend; saving locally without a cloud.", this);
            return new OfflineSavePlatform();
        }
    }

    /// <summary>No platform services: the offline user and the local clock.</summary>
    [Serializable]
    public sealed class OfflineSavePlatformBackend : ISavePlatformBackend
    {
        public ISavePlatform Create(IObjectResolver resolver, bool allowCloud) => new OfflineSavePlatform();
    }

    public sealed class OfflineSavePlatform : ISavePlatform
    {
        public string UserId => StoragePaths.OfflineUserId;
        public ICloudStorage? Cloud => null;
        public long GetTimestamp() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    }
}
