using System;
using System.Buffers;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// Main-thread registry of active tagged objects in this process, with tags as this peer currently sees them.
    /// Queries are lazy, unordered linear scans. <c>Get</c>, <c>GetAny</c>, <c>GetAll</c> and <c>Watch*</c> are
    /// hierarchical (a query for <c>Damage</c> matches <c>Damage.Fire</c>); <c>*Exact</c> compare explicit tags.
    /// Cleared on entering Play Mode; active objects are registered again.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class TaggedObjects
    {
        private sealed class IdentityComparer : IEqualityComparer<ITaggedObject>
        {
            public bool Equals(ITaggedObject x, ITaggedObject y) => ReferenceEquals(x, y);
            public int GetHashCode(ITaggedObject obj) => RuntimeHelpers.GetHashCode(obj);
        }

        // Stateless, safe to keep across Play Mode sessions.
        [NoAutoStaticsCleanup] private static readonly IdentityComparer Comparer = new();

        private static Dictionary<ITaggedObject, Action<FlagsHandle>>? _objects;
        private static Dictionary<ITaggedObject, Action<FlagsHandle>> Objects => _objects ??= new Dictionary<ITaggedObject, Action<FlagsHandle>>(Comparer);

        public static event Action<ITaggedObject>? ObjectAdded;
        public static event Action<ITaggedObject>? ObjectRemoved;
        public static event Action<ITaggedObject, FlagsHandle>? TagsChanged;

        public static int Count => Objects.Count;

        /// <summary>Live queries. Direct foreach uses a struct enumerator without allocating.</summary>
        public static Query GetAll() => new(Filter.Unfiltered);

        public static Query Get(in TagHandle tag) => new(Filter.ForTag(tag, exact: false));
        public static Query GetExact(in TagHandle tag) => new(Filter.ForTag(tag, exact: true));
        public static Query GetAny(in FlagsHandle tags) => new(Filter.ForSet(tags, all: false, exact: false));
        public static Query GetAll(in FlagsHandle tags) => new(Filter.ForSet(tags, all: true, exact: false));
        public static Query GetAnyExact(in FlagsHandle tags) => new(Filter.ForSet(tags, all: false, exact: true));
        public static Query GetAllExact(in FlagsHandle tags) => new(Filter.ForSet(tags, all: true, exact: true));

        public static bool Register(ITaggedObject obj)
        {
            if (obj == null || obj is UnityEngine.Object unityObject && unityObject == null)
                throw new ArgumentNullException(nameof(obj));
            if (Objects.ContainsKey(obj)) return false;
            Action<FlagsHandle> changed = flags =>
            {
                if (Objects.ContainsKey(obj)) TagsChanged?.Invoke(obj, flags);
            };
            Objects.Add(obj, changed);
            obj.OnFlagsChanged += changed;
            ObjectAdded?.Invoke(obj);
            return true;
        }

        public static bool Unregister(ITaggedObject obj)
        {
            if (ReferenceEquals(obj, null) || !Objects.Remove(obj, out var changed)) return false;
            obj.OnFlagsChanged -= changed;
            ObjectRemoved?.Invoke(obj);
            return true;
        }

        /// <summary>
        /// Calls <paramref name="added"/> when an object enters the selection and <paramref name="removed"/> when it
        /// leaves (tag change, unregister). Dispose the subscription when its owner is disabled or destroyed;
        /// Dispose does not call <paramref name="removed"/>.
        /// </summary>
        public static IDisposable Watch(in TagHandle tag, Action<ITaggedObject> added, Action<ITaggedObject> removed,
            bool includeExisting = true) => new Subscription(Filter.ForTag(tag, exact: false), added, removed, includeExisting);

        public static IDisposable WatchExact(in TagHandle tag, Action<ITaggedObject> added, Action<ITaggedObject> removed,
            bool includeExisting = true) => new Subscription(Filter.ForTag(tag, exact: true), added, removed, includeExisting);

        public static IDisposable WatchAny(in FlagsHandle tags, Action<ITaggedObject> added, Action<ITaggedObject> removed,
            bool includeExisting = true) => new Subscription(Filter.ForSet(tags, all: false, exact: false), added, removed, includeExisting);

        public static IDisposable WatchAll(in FlagsHandle tags, Action<ITaggedObject> added, Action<ITaggedObject> removed,
            bool includeExisting = true) => new Subscription(Filter.ForSet(tags, all: true, exact: false), added, removed, includeExisting);

        internal readonly struct Filter
        {
            private enum Kind : byte
            {
                Unfiltered,
                None,
                Any,     // object mask intersects _mask
                All,     // object mask intersects every mask of _required
                AllBits, // object mask contains _mask
            }

            // Properties, not static fields: statics of this type are reset by [AutoStaticsCleanup] of the registry.
            public static Filter Unfiltered => new(Kind.Unfiltered, default, default, null);
            private static Filter None => new(Kind.None, default, default, null);

            private readonly Kind _kind;
            private readonly TagsSourceId _source;
            private readonly TagMask256 _mask;
            private readonly TagMask256[]? _required;

            private Filter(Kind kind, TagsSourceId source, TagMask256 mask, TagMask256[]? required)
            {
                _kind = kind;
                _source = source;
                _mask = mask;
                _required = required;
            }

            public static Filter ForTag(in TagHandle tag, bool exact)
                => tag.IsValid ? new Filter(Kind.Any, tag.Source, exact ? tag.Bit : tag.Subtree, null) : None;

            /// <summary>Empty set: "all" matches every object, "any" matches none. Hierarchical sets need the source asset.</summary>
            public static Filter ForSet(in FlagsHandle tags, bool all, bool exact)
            {
                if (!tags.IsValid) return None;
                if (tags.IsEmpty) return all ? Unfiltered : None;
                if (exact) return new Filter(all ? Kind.AllBits : Kind.Any, tags.Source, tags.Mask, null);

                var source = TagsState.RequireSource(tags.Source);
                if (!all) return new Filter(Kind.Any, tags.Source, source.ExpandSubtrees(tags.Mask), null);

                var required = new List<TagMask256>();
                foreach (var index in tags.Mask)
                {
                    if (source.TryGetTagByIndex(index, out var tag)) required.Add(tag.Subtree);
                    else return None; // a tag that no longer exists can never be matched
                }

                return new Filter(Kind.All, tags.Source, default, required.ToArray());
            }

            public bool IsEmpty => _kind == Kind.None;
            public bool IsUnfiltered => _kind == Kind.Unfiltered;
            public bool IsAffectedBy(TagsSourceId source) => _kind is Kind.Any or Kind.All or Kind.AllBits && _source == source;

            public bool Matches(ITaggedObject obj)
            {
                switch (_kind)
                {
                    case Kind.Unfiltered: return true;
                    case Kind.Any: return obj.GetFlags(_source).Mask.Intersects(_mask);
                    case Kind.AllBits: return obj.GetFlags(_source).Mask.ContainsAll(_mask);
                    case Kind.All:
                        var mask = obj.GetFlags(_source).Mask;
                        foreach (var required in _required!)
                        {
                            if (!mask.Intersects(required)) return false;
                        }

                        return true;
                    default: return false;
                }
            }
        }

        /// <summary>
        /// Deferred, repeatable view of the registry. Do not change registration while enumerating (take a
        /// snapshot with ToArray). Direct foreach does not allocate; LINQ and interface enumeration box.
        /// </summary>
        public readonly struct Query : IEnumerable<ITaggedObject>
        {
            private readonly Filter _filter;
            internal Query(Filter filter) => _filter = filter;
            public Enumerator GetEnumerator() => new(_filter);
            IEnumerator<ITaggedObject> IEnumerable<ITaggedObject>.GetEnumerator() => GetEnumerator();
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

            public struct Enumerator : IEnumerator<ITaggedObject>
            {
                private Dictionary<ITaggedObject, Action<FlagsHandle>>.Enumerator _objects;
                private readonly Filter _filter;

                internal Enumerator(Filter filter)
                {
                    _filter = filter;
                    _objects = Objects.GetEnumerator();
                }

                public ITaggedObject Current => _objects.Current.Key;
                object IEnumerator.Current => Current;

                public bool MoveNext()
                {
                    if (_filter.IsEmpty) return false;
                    while (_objects.MoveNext())
                    {
                        if (_filter.IsUnfiltered || _filter.Matches(_objects.Current.Key)) return true;
                    }

                    return false;
                }

                public void Dispose() => _objects.Dispose();
                void IEnumerator.Reset() => throw new NotSupportedException();
            }
        }

        // OnEnable may not run when both domain reload and scene reload are disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterExisting()
        {
            foreach (var component in UnityEngine.Object.FindObjectsByType<MonoBehaviour>())
            {
                if (!component.isActiveAndEnabled || component is not ITaggedObject tagged) continue;
#if HAS_NETCODE_GO
                if (component is Unity.Netcode.NetworkBehaviour network && !network.IsSpawned) continue;
#endif
                Register(tagged);
            }
        }

        private sealed class Subscription : IDisposable
        {
            private readonly Filter _filter;
            private readonly Action<ITaggedObject> _added;
            private readonly Action<ITaggedObject> _removed;
            private readonly HashSet<ITaggedObject> _members = new(Comparer);
            private bool _disposed;

            public Subscription(Filter filter, Action<ITaggedObject> added, Action<ITaggedObject> removed, bool includeExisting)
            {
                _filter = filter;
                _added = added ?? throw new ArgumentNullException(nameof(added));
                _removed = removed ?? throw new ArgumentNullException(nameof(removed));
                ObjectAdded += Refresh;
                ObjectRemoved += Refresh;
                TagsChanged += OnTagsChanged;

                // Initial callbacks may register or unregister objects: iterate over a pooled snapshot.
                var count = Objects.Count;
                var snapshot = ArrayPool<ITaggedObject>.Shared.Rent(Math.Max(count, 1));
                try
                {
                    Objects.Keys.CopyTo(snapshot, 0);
                    for (var i = 0; i < count && !_disposed; i++)
                    {
                        var obj = snapshot[i];
                        if (!Objects.ContainsKey(obj) || !_filter.Matches(obj) || !_members.Add(obj)) continue;
                        if (includeExisting) _added(obj);
                    }
                }
                catch
                {
                    Dispose();
                    throw;
                }
                finally
                {
                    ArrayPool<ITaggedObject>.Shared.Return(snapshot, clearArray: true);
                }
            }

            private void OnTagsChanged(ITaggedObject obj, FlagsHandle flags)
            {
                if (!_disposed && _filter.IsAffectedBy(flags.Source)) Refresh(obj);
            }

            private void Refresh(ITaggedObject obj)
            {
                if (_disposed) return;
                if (Objects.ContainsKey(obj) && _filter.Matches(obj))
                {
                    if (_members.Add(obj)) _added(obj);
                }
                else if (_members.Remove(obj)) _removed(obj);
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                ObjectAdded -= Refresh;
                ObjectRemoved -= Refresh;
                TagsChanged -= OnTagsChanged;
                _members.Clear();
            }
        }
    }
}
