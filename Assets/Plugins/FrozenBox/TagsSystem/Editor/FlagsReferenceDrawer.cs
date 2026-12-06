using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FrozenBox.TagsSystem.Editor
{
    /// <summary>Source field and a searchable "add/remove tag" dropdown showing the number of selected tags (names in the tooltip).</summary>
    [CustomPropertyDrawer(typeof(FlagsReference))]
    public sealed class FlagsReferenceDrawer : PropertyDrawer
    {
        internal const string NothingText = "Nothing";

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var sourceProperty = property.FindPropertyRelative("_source");
            var tagsProperty = property.FindPropertyRelative("_tags");

            var field = new TagFieldRow(preferredLabel);
            var input = field.Input;

            var sourceField = new ObjectField { objectType = typeof(TagsSource), allowSceneObjects = false };
            sourceField.style.flexGrow = 1;
            sourceField.style.flexBasis = 0;
            sourceField.BindProperty(sourceProperty);
            input.Add(sourceField);

            var editButton = new Button();
            editButton.style.flexGrow = 1;
            editButton.style.flexBasis = 0;
            editButton.style.minWidth = 0;
            editButton.style.unityTextAlign = TextAnchor.MiddleLeft;
            editButton.style.overflow = Overflow.Hidden;
            editButton.style.whiteSpace = WhiteSpace.NoWrap;
            editButton.style.textOverflow = TextOverflow.Ellipsis;
            input.Add(editButton);

            editButton.clicked += () =>
            {
                if (sourceProperty.objectReferenceValue is not TagsSource source) return;
                var selected = new HashSet<TagGuid>(ReadAll(tagsProperty));
                new TagsDropdown(source, selected.Contains, guid => Toggle(tagsProperty, guid), includeNone: false)
                    .Show(editButton.worldBound);
            };

            void Refresh()
            {
                var source = sourceProperty.objectReferenceValue as TagsSource;
                var mixed = sourceProperty.hasMultipleDifferentValues || tagsProperty.hasMultipleDifferentValues;
                editButton.SetEnabled(source != null && !sourceProperty.hasMultipleDifferentValues);
                if (mixed)
                {
                    editButton.text = "—";
                    editButton.tooltip = "Mixed values";
                    editButton.style.color = StyleKeyword.Null;
                    return;
                }

                var guids = ReadAll(tagsProperty);
                var names = Describe(source, guids, out var anyMissing);
                editButton.text = guids.Count == 0 ? NothingText : $"{guids.Count} tag(s)";
                editButton.tooltip = guids.Count == 0 ? "Add or remove tags" : names.Replace(", ", "\n");
                editButton.style.color = anyMissing ? new StyleColor(new Color(0.9f, 0.35f, 0.35f)) : StyleKeyword.Null;
            }

            field.TrackPropertyValue(property, _ => Refresh());
            Refresh();
            return field;
        }

        /// <summary>Selected tag names joined by ", ", or <see cref="NothingText"/> when empty.</summary>
        internal static string Describe(TagsSource? source, List<TagGuid> guids, out bool anyMissing)
        {
            anyMissing = false;
            if (guids.Count == 0) return NothingText;

            var names = new string[guids.Count];
            for (var i = 0; i < guids.Count; i++)
            {
                names[i] = TagGuidProperty.Describe(source, guids[i], out var missing);
                anyMissing |= missing;
            }

            return string.Join(", ", names);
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
