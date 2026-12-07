using FrozenBox.Utils;
using UnityEngine;

namespace FrozenBox.StatsSystem
{
    [CreateAssetMenu(menuName = "FrozenBox/Stats System/Stat", fileName = "New Stat")]
    public sealed class StatAsset : ScriptableObject
    {
        [SerializeField] private FloatRange _valueRange = FloatRange.PositiveUnlimited;
        [SerializeField] private float _defaultValue;

        public float DefaultValue => _defaultValue;
        public FloatRange ValueRange => _valueRange;
    }
}