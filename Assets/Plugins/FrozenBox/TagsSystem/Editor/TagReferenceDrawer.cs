using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace FrozenBox.TagsSystem.Editor
{
    [CustomPropertyDrawer(typeof(TagReference))]
    public sealed class TagReferenceDrawer : PropertyDrawer
    {
        internal const string MissingClass = "tag-field--missing";

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var sourceProperty = property.FindPropertyRelative("_source");
            var tagProperty = property.FindPropertyRelative("_tag");

            var field = new TagFieldRow(preferredLabel);
            var input = field.Input;

            var sourceField = new ObjectField { objectType = typeof(TagsSource), allowSceneObjects = false };
            sourceField.style.flexGrow = 1;
            sourceField.style.flexBasis = 0;
            sourceField.BindProperty(sourceProperty);
            input.Add(sourceField);

            var tagButton = new Button { tooltip = "Select a tag" };
            tagButton.style.flexGrow = 1;
            tagButton.style.flexBasis = 0;
            tagButton.style.unityTextAlign = UnityEngine.TextAnchor.MiddleLeft;
            input.Add(tagButton);

            tagButton.clicked += () =>
            {
                if (sourceProperty.objectReferenceValue is not TagsSource source) return;
                var current = TagGuidProperty.Read(tagProperty);
                new TagsDropdown(source, guid => guid == current, guid =>
                {
                    tagProperty.serializedObject.Update();
                    TagGuidProperty.Write(tagProperty, guid);
                    tagProperty.serializedObject.ApplyModifiedProperties();
                }, includeNone: true).Show(tagButton.worldBound);
            };

            void Refresh()
            {
                var source = sourceProperty.objectReferenceValue as TagsSource;
                var mixed = sourceProperty.hasMultipleDifferentValues || TagGuidProperty.HasMixedValue(tagProperty);
                tagButton.SetEnabled(source != null && !sourceProperty.hasMultipleDifferentValues);
                var text = TagGuidProperty.Describe(source, TagGuidProperty.Read(tagProperty), out var missing);
                tagButton.text = mixed ? "—" : text;
                tagButton.EnableInClassList(MissingClass, missing && !mixed);
                tagButton.style.color = missing && !mixed ? new StyleColor(new UnityEngine.Color(0.9f, 0.35f, 0.35f)) : StyleKeyword.Null;
            }

            field.TrackPropertyValue(property, _ => Refresh());
            Refresh();
            return field;
        }
    }
}
