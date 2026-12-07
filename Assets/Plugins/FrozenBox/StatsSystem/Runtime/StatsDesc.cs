using System;
using System.Collections.Generic;
using System.Linq;
using FrozenBox.Utils;
using UnityEngine;
using UnityEngine.Assertions;

namespace FrozenBox.StatsSystem
{
    [Serializable]
    public sealed class StatsDesc : IDesc<Stats>
    {
        [SerializeField] private List<StatDesc> _statDescs;

        public IReadOnlyList<StatDesc> StatDescs => _statDescs;

        public StatsDesc(IEnumerable<StatDesc> statDescs)
        {
            _statDescs = statDescs.ToList();
            Assert.AreEqual(_statDescs.Count, _statDescs.Distinct(new AssetsComparer()).Count());
        }

        public Stats Create()
        {
            return new Stats(_statDescs.Select(desc => desc.Create()).ToDictionary(stat => stat.SourceAsset));
        }

        public class AssetsComparer : IEqualityComparer<StatDesc>
        {
            public bool Equals(StatDesc? x, StatDesc? y)
            {
                if (x == null)
                    return y == null;

                return y != null && x.StatAsset == y.StatAsset;
            }

            public int GetHashCode(StatDesc obj)
                => obj.StatAsset.GetHashCode();
        }
    }
}