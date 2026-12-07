using System;
using UnityEngine;

namespace FrozenBox.StatsSystem
{
    [Serializable]
    public struct StatModifier : IEquatable<StatModifier>
    {
        [SerializeField] private int _order;
        [SerializeField] private StatModifierType _type;
        [SerializeField] private float _value;

        public StatModifier(StatModifierType type, float value, int order = 0)
        {
            _type = type;
            _value = value;
            _order = order;
        }

        public int Order => _order;
        public StatModifierType Type => _type;
        public float Value => _value;

        public bool Equals(StatModifier other)
        {
            return _order == other._order && _type == other._type && _value.Equals(other._value);
        }

        public override bool Equals(object? obj)
        {
            return obj is StatModifier other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(_order, (int)_type, _value);
        }
    }
}