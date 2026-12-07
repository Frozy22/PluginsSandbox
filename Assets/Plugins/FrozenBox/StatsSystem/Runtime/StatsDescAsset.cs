using UnityEngine;

namespace FrozenBox.StatsSystem
{
    [CreateAssetMenu(menuName = "FrozenBox/Stats System/Stats Desc", fileName = "New StatsDesc")]
    public class StatsDescAsset : ScriptableObject
    {
        [field: SerializeField] public StatsDesc Desc { get; private set; } = null!;
    }
}