using UnityEditor;
using UnityEngine.UIElements;

namespace FrozenBox.TagsSystem.Editor
{
    /// <summary>Inspector row with an aligned label and a horizontal input area for custom controls.</summary>
    internal sealed class TagFieldRow : BaseField<string>
    {
        public readonly VisualElement Input;

        public TagFieldRow(string label) : base(label, new VisualElement())
        {
            AddToClassList(alignedFieldUssClassName);
            Input = this.Q(className: inputUssClassName);
            Input.style.flexDirection = FlexDirection.Row;
        }
    }

    /// <summary>Reads and writes a serialized <see cref="TagGuid"/> and describes it for the inspector.</summary>
    internal static class TagGuidProperty
    {
        public const string MissingText = "Missing tag";
        public const string NoneText = "None";

        public static TagGuid Read(SerializedProperty property)
            => new(property.FindPropertyRelative("_hi").ulongValue, property.FindPropertyRelative("_lo").ulongValue);

        public static void Write(SerializedProperty property, TagGuid guid)
        {
            property.FindPropertyRelative("_hi").ulongValue = guid.Hi;
            property.FindPropertyRelative("_lo").ulongValue = guid.Lo;
        }

        public static bool HasMixedValue(SerializedProperty property)
            => property.FindPropertyRelative("_hi").hasMultipleDifferentValues
               || property.FindPropertyRelative("_lo").hasMultipleDifferentValues;

        /// <summary>Full name of the tag, <see cref="NoneText"/> or <see cref="MissingText"/>.</summary>
        public static string Describe(TagsSource? source, TagGuid guid, out bool missing)
        {
            missing = false;
            if (guid.IsEmpty) return NoneText;
            if (source != null && source.TryGetTag(guid, out var tag)) return source.GetFullName(tag);
            missing = true;
            return MissingText;
        }
    }
}
