using System;
using System.Collections.Generic;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// Explicit tags of one object by source, with the query logic shared by local and networked components.
    /// Empty masks are not stored.
    /// </summary>
    internal sealed class TagsState
    {
        private readonly Dictionary<TagsSourceId, TagMask256> _masks = new();

        public IEnumerable<KeyValuePair<TagsSourceId, TagMask256>> Entries => _masks;
        public int SourceCount => _masks.Count;

        public TagMask256 GetMask(TagsSourceId source) => _masks.TryGetValue(source, out var mask) ? mask : TagMask256.Empty;
        public FlagsHandle GetFlags(TagsSourceId source) => new(source, GetMask(source));

        /// <summary>Returns the previous mask.</summary>
        public TagMask256 SetMask(TagsSourceId source, TagMask256 mask)
        {
            var previous = GetMask(source);
            if (mask.IsEmpty) _masks.Remove(source);
            else _masks[source] = mask;
            return previous;
        }

        public void Clear() => _masks.Clear();

        public bool HasTag(in TagHandle tag) => tag.IsValid && GetMask(tag.Source).Intersects(tag.Subtree);
        public bool HasTagExact(in TagHandle tag) => tag.IsValid && GetMask(tag.Source).HasBit(tag.Index);
        public bool HasAnyExact(in FlagsHandle tags) => tags.IsValid && GetFlags(tags.Source).HasAnyExact(tags);
        public bool HasAllExact(in FlagsHandle tags) => tags.IsValid && GetFlags(tags.Source).HasAllExact(tags);

        public bool HasAny(in FlagsHandle tags) => tags.IsValid && RequireSource(tags.Source).HasAny(GetFlags(tags.Source), tags);
        public bool HasAll(in FlagsHandle tags) => tags.IsValid && RequireSource(tags.Source).HasAll(GetFlags(tags.Source), tags);

        internal static TagsSource RequireSource(TagsSourceId id)
        {
            if (TagsConfig.TryGetSource(id, out var source)) return source;
            throw new InvalidOperationException(
                $"Tags source {id} is not loaded. Hierarchical set queries need the source asset: add it to TagsConfig.");
        }

        /// <summary>Raises removed, then added tag events, then one flags event. Call after the state is committed.</summary>
        public static void Notify(TagsSourceId source, TagMask256 previous, TagMask256 current,
            Action<TagHandle>? removed, Action<TagHandle>? added, Action<FlagsHandle>? changed)
        {
            if (previous == current) return;
            TagsConfig.TryGetSource(source, out var asset);
            if (removed != null)
            {
                foreach (var index in previous & ~current) removed(HandleOf(asset, source, index));
            }

            if (added != null)
            {
                foreach (var index in current & ~previous) added(HandleOf(asset, source, index));
            }

            changed?.Invoke(new FlagsHandle(source, current));
        }

        // Without the asset the handle still identifies the tag, but its subtree contains the tag only.
        private static TagHandle HandleOf(TagsSource? asset, TagsSourceId source, int index)
            => asset != null && asset.TryGetTagByIndex(index, out var tag) ? tag : new TagHandle(source, index, TagMask256.Bit(index));
    }
}
