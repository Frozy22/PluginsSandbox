using System;

namespace FrozenBox.StatsSystem
{
    [Serializable]
    public enum StatModifierType
    {
        Flat = 100,
        PercentAdd = 200,
        PercentMultiply = 300
    }
}