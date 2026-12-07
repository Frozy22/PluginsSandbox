using System;
using FrozenBox.Utils;
using UnityEngine;
using UnityEngine.Assertions;

namespace FrozenBox.StatsSystem
{
    [Serializable]
    public sealed class StatDesc : IDesc<Stat>
    {
        [SerializeField] private StatAsset _statAsset;

        [SerializeField] private bool _useDefaultValue;

        [SerializeField] private float _value;

        public StatAsset StatAsset => _statAsset;
        public bool UseDefaultValue => _useDefaultValue;
        public float RawValue => _value;
        public float Value => UseDefaultValue ? _statAsset.DefaultValue : _value;

        public StatDesc(StatAsset asset)
        {
            _statAsset = asset;
            _useDefaultValue = true;
            _value = _statAsset.DefaultValue;
        }

        public StatDesc(StatAsset asset, float value)
        {
            _statAsset = asset;
            _useDefaultValue = false;
            _value = value;
        }

        public Stat Create()
        {
            Assert.IsNotNull(_statAsset);
            return new Stat(_useDefaultValue ? _statAsset.DefaultValue : _value, _statAsset);
        }
    }
}