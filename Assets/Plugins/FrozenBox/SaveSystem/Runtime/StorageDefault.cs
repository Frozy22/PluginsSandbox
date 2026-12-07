using System;
using UnityEngine;

namespace FrozenBox.SaveSystem
{
    /// <summary>Default value of one key of a storage.</summary>
    [Serializable]
    public sealed class StorageDefault
    {
        [SerializeField] private string _key = "";

        [SerializeReference, SerializeReferenceDropdown]
        private StorageValue? _value;

        public StorageDefault()
        {
        }

        public StorageDefault(string key, StorageValue value)
        {
            _key = key;
            _value = value;
        }

        public string Key => _key;
        public StorageValue? Value => _value;
    }
}
