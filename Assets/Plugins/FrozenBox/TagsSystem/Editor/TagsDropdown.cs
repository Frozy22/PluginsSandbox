using System;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace FrozenBox.TagsSystem.Editor
{
    /// <summary>Searchable list of a source's tags by full name ("Damage.Fire.Dot"), in tree order.</summary>
    internal sealed class TagsDropdown : AdvancedDropdown
    {
        private sealed class TagItem : AdvancedDropdownItem
        {
            public readonly TagGuid Guid;
            public TagItem(string name, TagGuid guid) : base(name) => Guid = guid;
        }

        private readonly TagsSource _source;
        private readonly Func<TagGuid, bool> _isSelected;
        private readonly Action<TagGuid> _onSelected;
        private readonly bool _includeNone;

        public TagsDropdown(TagsSource source, Func<TagGuid, bool> isSelected, Action<TagGuid> onSelected, bool includeNone)
            : base(new AdvancedDropdownState())
        {
            _source = source;
            _isSelected = isSelected;
            _onSelected = onSelected;
            _includeNone = includeNone;
            minimumSize = new Vector2(240, 300);
        }

        protected override AdvancedDropdownItem BuildRoot()
        {
            var root = new AdvancedDropdownItem(_source.name);
            if (_includeNone) root.AddChild(new TagItem(TagGuidProperty.NoneText, default));
            foreach (var tag in _source.AllTags)
            {
                var guid = _source.GetGuid(tag);
                var mark = _isSelected(guid) ? "✓ " : string.Empty;
                root.AddChild(new TagItem(mark + _source.GetFullName(tag), guid));
            }

            return root;
        }

        protected override void ItemSelected(AdvancedDropdownItem item)
        {
            if (item is TagItem tagItem) _onSelected(tagItem.Guid);
        }
    }
}
