using FrozenBox.Utils;
using UnityEngine;
using UnityEngine.Serialization;

namespace FrozenBox.StatsSystem
{
    [System.Serializable]
    public struct StatAttributeDesc : IDesc<StatAttribute, Stats>
    {
        [SerializeField] //[Required] TODO: create attribute [Required]
        private StatAsset _maxValueStatAsset;

        [SerializeField] // TODO: support stat asset range
        private float _initialValue;

        public StatAttribute Create(Stats value)
        {
            return new StatAttribute(_initialValue, value.Get(_maxValueStatAsset));
        }
    }
}