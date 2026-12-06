using System;

namespace FrozenBox.TagsSystem
{
    /// <summary>Serialized tree node of a <see cref="TagsSource"/>. Order in the list is the sibling order.</summary>
    [Serializable]
    internal sealed class TagNode
    {
        public TagGuid Guid;
        public TagGuid ParentGuid;
        public string Name = "";

        /// <summary>Bit index, assigned once at creation and kept on rename, reorder and reparent.</summary>
        public int Index = -1;

        public bool IsRoot => ParentGuid.IsEmpty;
    }
}
