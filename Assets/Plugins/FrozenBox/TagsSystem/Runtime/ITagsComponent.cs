using System;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// Runtime tags of an object, grouped by source. Single-tag checks are hierarchical (<c>HasTag(Damage)</c> is
    /// true for <c>Damage.Fire.Dot</c>); <c>*Exact</c> methods compare explicit tags only. Mutations return true only
    /// when the state changed; events are raised after the state is committed, removals before additions.
    /// </summary>
    public interface ITagsComponent
    {
        event Action<TagHandle>? OnTagAdded;
        event Action<TagHandle>? OnTagRemoved;

        /// <summary>Raised once per change with the new explicit tags of the changed source.</summary>
        event Action<FlagsHandle>? OnFlagsChanged;

        bool HasTag(in TagHandle tag);
        bool HasTagExact(in TagHandle tag);

        /// <summary>Hierarchical: at least one tag of the set, or a descendant of it.</summary>
        bool HasAny(in FlagsHandle tags);

        /// <summary>Hierarchical: every tag of the set, or a descendant of each.</summary>
        bool HasAll(in FlagsHandle tags);

        bool HasAnyExact(in FlagsHandle tags);
        bool HasAllExact(in FlagsHandle tags);

        /// <summary>Explicit tags of one source; empty when the object has none.</summary>
        FlagsHandle GetFlags(TagsSourceId source);

        bool AddTag(in TagHandle tag);
        bool RemoveTag(in TagHandle tag);
        bool AddTags(in FlagsHandle tags);
        bool RemoveTags(in FlagsHandle tags);
    }
}
