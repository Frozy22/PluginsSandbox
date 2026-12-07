using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UIElements;

namespace FrozenBox.Inspector.Editor
{
    [CustomPropertyDrawer(typeof(NavMeshAreaIdAttribute))]
    public class NavMeshAreaIdDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            if (property.propertyType != SerializedPropertyType.Integer)
            {
                return new HelpBox("NavMeshAreaId can use only with int.", HelpBoxMessageType.Error);
            }

            var areaNames = NavMesh.GetAreaNames();
            var choices = new List<string>(areaNames);
            var currentChoice = property.intValue < choices.Count
                ? choices[property.intValue]
                : choices.FirstOrDefault();

            var typeField = new DropdownField(choices, currentChoice)
            {
                label = property.displayName
            };
            typeField.AddToClassList("unity-base-field__aligned");

            typeField.RegisterValueChangedCallback(evt =>
            {
                property.intValue = NavMesh.GetAreaFromName(evt.newValue);
                property.serializedObject.ApplyModifiedProperties();
            });

            return typeField;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.Integer)
            {
                EditorGUI.HelpBox(position, "NavMeshAreaId can use only with int.", MessageType.Error);
                return;
            }

            EditorGUI.BeginProperty(position, label, property);
            var areaNames = NavMesh.GetAreaNames().Select(name => new GUIContent(name)).ToArray();
            property.intValue = EditorGUI.Popup(position, label, property.intValue, areaNames);
            EditorGUI.EndProperty();
        }
    }
}
