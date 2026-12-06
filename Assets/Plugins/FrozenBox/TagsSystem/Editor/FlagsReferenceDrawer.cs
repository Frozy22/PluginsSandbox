using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FrozenBox.TagsSystem.Editor
{
    /// <summary>Source field, a searchable "add/remove tag" dropdown and a list of the selected tags.</summary>
    [CustomPropertyDrawer(typeof(FlagsReference))]
    public sealed class FlagsReferenceDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var sourceProperty = property.FindPropertyRelative("_source");
            var tagsProperty = property.FindPropertyRelative("_tags");

            var root = new VisualElement();
            var field = new TagFieldRow(preferredLabel);
            var input = field.Input;
            root.Add(field);

            var sourceField = new ObjectField { objectType = typeof(TagsSource), allowSceneObjects = false };
            sourceField.style.flexGrow = 1;
            sourceField.style.flexBasis = 0;
            sourceField.BindProperty(sourceProperty);
            input.Add(sourceField);

            var editButton = new Button { tooltip = "Add or remove tags" };
            editButton.style.flexGrow = 1;
            editButton.style.flexBasis = 0;
            editButton.style.unityTextAlign = TextAnchor.MiddleLeft;
            input.Add(editButton);

            var list = new VisualElement();
            list.style.marginLeft = 18;
            root.Add(list);

            editButton.clicked += () =>
            {
                if (sourceProperty.objectReferenceValue is not TagsSource source) return;
                var selected = new HashSet<TagGuid>(ReadAll(tagsProperty));
                new TagsDropdown(source, selected.Contains, guid => Toggle(tagsProperty, guid), includeNone: false)
                    .Show(editButton.worldBound);
            };

            void Refresh()
            {
                list.Clear();
                var source = sourceProperty.objectReferenceValue as TagsSource;
                var mixed = sourceProperty.hasMultipleDifferentValues || tagsProperty.hasMultipleDifferentValues;
                editButton.SetEnabled(source != null && !sourceProperty.hasMultipleDifferentValues);
                if (mixed)
                {
                    editButton.text = "—";
                    return;
                }

                var guids = ReadAll(tagsProperty);
                editButton.text = guids.Count == 0 ? "Nothing" : $"{guids.Count} tag(s)";
                foreach (var guid in guids)
                {
                    var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                    var label = new Label(TagGuidProperty.Describe(source, guid, out var missing)) { style = { flexGrow = 1 } };
                    if (missing) label.style.color = new Color(0.9f, 0.35f, 0.35f);
                    row.Add(label);
                    var captured = guid;
                    row.Add(new Button(() => Toggle(tagsProperty, captured)) { text = "×", tooltip = "Remove" });
                    list.Add(row);
                }
            }

            root.TrackPropertyValue(property, _ => Refresh());
            Refresh();
            return root;
        }

        private static List<TagGuid> ReadAll(SerializedProperty tagsProperty)
        {
            var result = new List<TagGuid>(tagsProperty.arraySize);
            for (var i = 0; i < tagsProperty.arraySize; i++)
                result.Add(TagGuidProperty.Read(tagsProperty.GetArrayElementAtIndex(i)));
            return result;
        }

        /// <summary>Adds the tag, or removes it when already present. Recorded for Undo through the SerializedObject.</summary>
        internal static void Toggle(SerializedProperty tagsProperty, TagGuid guid)
        {
            tagsProperty.serializedObject.Update();
            var guids = ReadAll(tagsProperty);
            var index = guids.IndexOf(guid);
            if (index >= 0)
            {
                tagsProperty.DeleteArrayElementAtIndex(index);
            }
            else
            {
                tagsProperty.InsertArrayElementAtIndex(tagsProperty.arraySize);
                TagGuidProperty.Write(tagsProperty.GetArrayElementAtIndex(tagsProperty.arraySize - 1), guid);
            }

            tagsProperty.serializedObject.ApplyModifiedProperties();
        }
    }
}
