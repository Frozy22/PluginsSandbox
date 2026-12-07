using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace FrozenBox.SaveSystem
{
    /// <summary>
    /// Declaration of one storage: where it lives (<see cref="Scope"/>, <see cref="Kind"/>), the version of its
    /// data with migrations to it, and default values of its keys. The runtime data lives in the save system.
    /// </summary>
    [CreateAssetMenu(menuName = "FrozenBox/Save System/Storage", fileName = "Storage")]
    public sealed class StorageAsset : ScriptableObject, IStorageDefaults
    {
        [Tooltip("File name of the storage. Changing it abandons the data saved under the old id.")]
        [SerializeField] private string _id = "";

        [SerializeField] private StorageScope _scope = StorageScope.User;

        [Tooltip("Ignored for platform storages, which are always local.")]
        [SerializeField] private StorageKind _kind = StorageKind.Local;

        [Tooltip("Encrypt the file when the FROZENBOX_SAVE_ENCRYPTION define is set.")]
        [SerializeField] private bool _encrypt;

        [Tooltip("Version of the data. Raise it together with a migration set from the previous version.")]
        [SerializeField, Min(1)] private int _version = 1;

        [Tooltip("Seconds between the first unsaved change and an automatic save.")]
        [SerializeField, Min(0f)] private float _autosaveDelay = 2f;

        [Tooltip("Temporary storages only: hours after the last save when the data expires. 0 keeps it until cleared.")]
        [SerializeField, Min(0f)] private float _lifetimeHours;

        [SerializeField] private List<StorageDefault> _defaults = new();

        [Tooltip("Defaults that differ on a platform. Only keys declared above can be overridden.")]
        [SerializeField] private List<StorageDefaultOverride> _overrides = new();

        [SerializeField] private List<StorageMigrationSet> _migrations = new();

        [NonSerialized] private Dictionary<string, JToken>? _defaultTokens;
        [NonSerialized] private Dictionary<PlatformProfile, Dictionary<string, JToken>>? _overrideTokens;

        public string Id => _id;
        public StorageScope Scope => _scope;
        public StorageKind Kind => _scope == StorageScope.Platform ? StorageKind.Local : _kind;
        public bool Encrypt => _encrypt;
        public int Version => _version;
        public float AutosaveDelay => _autosaveDelay;
        public float LifetimeHours => _lifetimeHours;
        public IReadOnlyList<StorageDefault> Defaults => _defaults;
        public IReadOnlyList<StorageDefaultOverride> Overrides => _overrides;
        public IReadOnlyList<StorageMigrationSet> Migrations => _migrations;

        /// <summary>Common default of <paramref name="key"/>, without platform overrides.</summary>
        public bool TryGetDefault(string key, out JToken value)
        {
            _defaultTokens ??= BuildTokens(_defaults);
            return _defaultTokens.TryGetValue(key, out value!);
        }

        /// <summary>
        /// Defaults as seen on <paramref name="profile"/>: its override, then the overrides of its parents, then
        /// the common default. Null means no platform, i.e. common defaults only.
        /// </summary>
        public IStorageDefaults ForProfile(PlatformProfile? profile) =>
            profile == null ? this : new ProfileDefaults(this, profile);

        /// <summary>Override of <paramref name="key"/> declared for exactly <paramref name="profile"/>.</summary>
        public bool TryGetOverride(PlatformProfile profile, string key, out JToken value)
        {
            if (_overrideTokens == null)
            {
                _overrideTokens = new Dictionary<PlatformProfile, Dictionary<string, JToken>>();
                foreach (var entry in _overrides)
                    if (entry.Profile != null && !_overrideTokens.ContainsKey(entry.Profile))
                        _overrideTokens.Add(entry.Profile, BuildTokens(entry.Defaults));
            }

            value = null!;
            return _overrideTokens.TryGetValue(profile, out var tokens) && tokens.TryGetValue(key, out value!);
        }

        /// <summary>Describes problems that make the storage unusable or ambiguous; empty when valid.</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            if (!IsValidId(_id))
                problems.Add($"Storage id '{_id}' must be non-empty and contain only letters, digits, '_', '-' or '.'.");

            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in _defaults)
            {
                if (string.IsNullOrEmpty(entry.Key)) problems.Add("A default has an empty key.");
                else if (!keys.Add(entry.Key)) problems.Add($"Default '{entry.Key}' is declared more than once.");
                if (entry.Value == null) problems.Add($"Default '{entry.Key}' has no value.");
            }

            var profiles = new HashSet<PlatformProfile>();
            foreach (var entry in _overrides)
            {
                if (entry.Profile == null)
                {
                    problems.Add("An override has no platform profile.");
                    continue;
                }

                var profileName = entry.Profile.name;
                if (!profiles.Add(entry.Profile)) problems.Add($"Overrides for '{profileName}' are declared more than once.");
                if (PlatformProfile.HasParentCycle(entry.Profile)) problems.Add($"Profile '{profileName}' is its own ancestor.");
                var overridden = new HashSet<string>(StringComparer.Ordinal);
                foreach (var value in entry.Defaults)
                {
                    if (!keys.Contains(value.Key)) problems.Add($"Override '{value.Key}' for '{profileName}' has no common default.");
                    else if (!overridden.Add(value.Key)) problems.Add($"Override '{value.Key}' for '{profileName}' is declared more than once.");
                    if (value.Value == null) problems.Add($"Override '{value.Key}' for '{profileName}' has no value.");
                }
            }

            var versions = new HashSet<int>();
            foreach (var set in _migrations)
            {
                if (set.FromVersion < 1 || set.FromVersion >= _version)
                    problems.Add($"Migration from version {set.FromVersion} is outside 1..{_version - 1}.");
                else if (!versions.Add(set.FromVersion))
                    problems.Add($"Migration from version {set.FromVersion} is declared more than once.");
                foreach (var step in set.Steps)
                    if (step == null)
                        problems.Add($"Migration from version {set.FromVersion} has an empty step.");
            }

            return problems;
        }

        public static bool IsValidId(string? id)
        {
            if (string.IsNullOrEmpty(id) || id == "." || id == "..") return false;
            foreach (var c in id)
                if (!(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-' or '.'))
                    return false;
            return true;
        }

        private Dictionary<string, JToken> BuildTokens(IEnumerable<StorageDefault> defaults)
        {
            var serializer = StorageJson.CreateSerializer();
            var tokens = new Dictionary<string, JToken>(StringComparer.Ordinal);
            foreach (var entry in defaults)
            {
                if (string.IsNullOrEmpty(entry.Key) || entry.Value == null || tokens.ContainsKey(entry.Key)) continue;
                try
                {
                    tokens.Add(entry.Key, entry.Value.ToToken(serializer));
                }
                catch (JsonException exception)
                {
                    Debug.LogError($"Default '{entry.Key}' of storage '{_id}' is not valid JSON: {exception.Message}", this);
                }
            }

            return tokens;
        }

        private void OnValidate()
        {
            _defaultTokens = null;
            _overrideTokens = null;
        }

        private sealed class ProfileDefaults : IStorageDefaults
        {
            private readonly StorageAsset _asset;
            private readonly PlatformProfile _profile;

            public ProfileDefaults(StorageAsset asset, PlatformProfile profile)
            {
                _asset = asset;
                _profile = profile;
            }

            public bool TryGetDefault(string key, out JToken value)
            {
                foreach (var profile in PlatformProfile.Chain(_profile))
                    if (_asset.TryGetOverride(profile, key, out value))
                        return true;
                return _asset.TryGetDefault(key, out value);
            }
        }
    }

    /// <summary>Defaults of one storage that differ on a platform profile (and on profiles inheriting from it).</summary>
    [Serializable]
    public sealed class StorageDefaultOverride
    {
        [SerializeField] private PlatformProfile? _profile;
        [SerializeField] private List<StorageDefault> _defaults = new();

        public StorageDefaultOverride()
        {
        }

        public StorageDefaultOverride(PlatformProfile profile, params StorageDefault[] defaults)
        {
            _profile = profile;
            _defaults = new List<StorageDefault>(defaults);
        }

        public PlatformProfile? Profile => _profile;
        public IReadOnlyList<StorageDefault> Defaults => _defaults;
    }
}
