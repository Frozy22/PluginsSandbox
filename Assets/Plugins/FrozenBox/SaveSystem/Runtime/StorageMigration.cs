using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace FrozenBox.SaveSystem
{
    /// <summary>
    /// One operation that upgrades stored data by a version. Implement it in code for anything the built-in
    /// steps cannot express; it then appears in the Inspector dropdown of a migration set.
    /// </summary>
    public interface IStorageMigration
    {
        void Apply(JObject data, JsonSerializer serializer);
    }

    /// <summary>Operations that turn data of <see cref="FromVersion"/> into data of the next version.</summary>
    [Serializable]
    public sealed class StorageMigrationSet
    {
        [SerializeField, Min(1)] private int _fromVersion = 1;

        [SerializeReference, SerializeReferenceDropdown]
        private List<IStorageMigration?> _steps = new();

        public StorageMigrationSet()
        {
        }

        public StorageMigrationSet(int fromVersion, params IStorageMigration[] steps)
        {
            _fromVersion = fromVersion;
            _steps = new List<IStorageMigration?>(steps);
        }

        public int FromVersion => _fromVersion;
        public IReadOnlyList<IStorageMigration?> Steps => _steps;
    }

    /// <summary>Moves a value to a new key; an existing value under the new key is replaced.</summary>
    [Serializable]
    public sealed class RenameKeyMigration : IStorageMigration
    {
        [SerializeField] private string _from = "";
        [SerializeField] private string _to = "";

        public RenameKeyMigration()
        {
        }

        public RenameKeyMigration(string from, string to)
        {
            _from = from;
            _to = to;
        }

        public void Apply(JObject data, JsonSerializer serializer)
        {
            if (!data.TryGetValue(_from, out var value)) return;
            data.Remove(_from);
            data[_to] = value;
        }
    }

    [Serializable]
    public sealed class RemoveKeyMigration : IStorageMigration
    {
        [SerializeField] private string _key = "";

        public RemoveKeyMigration()
        {
        }

        public RemoveKeyMigration(string key) => _key = key;

        public void Apply(JObject data, JsonSerializer serializer) => data.Remove(_key);
    }

    /// <summary>Writes a value, by default only when the key has no stored value yet.</summary>
    [Serializable]
    public sealed class SetValueMigration : IStorageMigration
    {
        [SerializeField] private string _key = "";

        [SerializeReference, SerializeReferenceDropdown]
        private StorageValue? _value;

        [SerializeField] private bool _overwrite;

        public SetValueMigration()
        {
        }

        public SetValueMigration(string key, StorageValue value, bool overwrite = false)
        {
            _key = key;
            _value = value;
            _overwrite = overwrite;
        }

        public void Apply(JObject data, JsonSerializer serializer)
        {
            if (_value == null) throw new InvalidOperationException($"Migration value of '{_key}' is not set.");
            if (!_overwrite && data.ContainsKey(_key)) return;
            data[_key] = _value.ToToken(serializer);
        }
    }
}
