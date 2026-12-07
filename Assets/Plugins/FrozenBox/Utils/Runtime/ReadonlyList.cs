using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FrozenBox.Utils
{
    [Serializable]
    public class ReadonlyList<T> : IReadOnlyList<T>
    {
        // Shown disabled by ReadonlyListDrawer (FrozenBox.Utils.Editor).
        [SerializeField] private List<T> _list;

        public int Count => _list.Count;
        public T this[int index] => _list[index];

        public IEnumerator<T> GetEnumerator() => _list.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => _list.GetEnumerator();

        public ReadonlyList(IEnumerable<T>? range = null)
        {
            _list = range != null ? new List<T>(range) : new List<T>();
        }
    }
}