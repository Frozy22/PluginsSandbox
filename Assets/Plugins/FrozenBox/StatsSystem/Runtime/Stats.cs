using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace FrozenBox.StatsSystem
{
    public sealed class Stats : IEnumerable<KeyValuePair<StatAsset, Stat>>, Stats.IReadOnly, IDisposable
    {
        private readonly Dictionary<StatAsset, Stat> _stats;

        public Stats(Dictionary<StatAsset, Stat> stats)
        {
            _stats = stats;
        }

        public Stat.IReadonly GetReadOnly(StatAsset statAsset) => _stats[statAsset];

        public Stat Get(StatAsset statAsset) => _stats[statAsset];

        /*public IEnumerable<KeyValuePair<StatAsset, Stat.IReadonly>> GetReadOnlyEnumerable()
        {
            return _stats.Select(pair => new KeyValuePair<StatAsset, Stat.IReadonly>(pair.Key, pair.Value));
        }*/

        public IEnumerator<KeyValuePair<StatAsset, Stat>> GetEnumerator()
        {
            return _stats.GetEnumerator();
        }

        public IEnumerable<KeyValuePair<StatAsset, Stat.IReadonly>> GetReadOnlyEnumerable()
        {
            return _stats.Select(stat => new KeyValuePair<StatAsset, Stat.IReadonly>(stat.Key, stat.Value));
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        public void Dispose()
        {
            foreach (var (_, stat) in _stats)
                stat.Dispose();
        }

        public override string ToString()
        {
            var statsString = string.Join("; ", _stats.Select(stat => stat.Value.ToString()));
            return $"Stats: {_stats.Count} {{ {statsString} }}";
        }

        public interface IReadOnly
        {
            public Stat.IReadonly GetReadOnly(StatAsset statAsset);
            public IEnumerable<KeyValuePair<StatAsset, Stat.IReadonly>> GetReadOnlyEnumerable();
        }
    }
}