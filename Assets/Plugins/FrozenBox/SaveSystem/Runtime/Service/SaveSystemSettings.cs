using System.Collections.Generic;
using UnityEngine;

namespace FrozenBox.SaveSystem
{
    /// <summary>Every storage of the game and the platform profile it runs with.</summary>
    [CreateAssetMenu(menuName = "FrozenBox/Save System/Settings", fileName = "SaveSystemSettings")]
    public sealed class SaveSystemSettings : ScriptableObject
    {
        [Tooltip("Profile of the Editor and of builds. A build fails unless the profile's define is set for it.")]
        [SerializeField] private PlatformProfile? _profile;

        [SerializeField] private List<StorageAsset> _storages = new();

        public PlatformProfile? Profile => _profile;
        public IReadOnlyList<StorageAsset> Storages => _storages;
    }
}
