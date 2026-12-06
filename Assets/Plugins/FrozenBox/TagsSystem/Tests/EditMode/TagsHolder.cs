using UnityEngine;

namespace FrozenBox.TagsSystem.Tests
{
    /// <summary>Test-only container for serialized tag references.</summary>
    public sealed class TagsHolder : ScriptableObject
    {
        public TagReference tag = new();
        public FlagsReference flags = new();
    }
}
