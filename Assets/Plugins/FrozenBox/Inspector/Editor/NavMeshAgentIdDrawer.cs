using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UIElements;

namespace FrozenBox.Inspector.Editor
{
    [CustomPropertyDrawer(typeof(NavMeshAgentIdAttribute))]
    public class NavMeshAgentIdDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            if (property.propertyType != SerializedPropertyType.Integer)
            {
                return new HelpBox("NavMeshAgentId can use only with int.", HelpBoxMessageType.Error);
            }

            var settingsCount = NavMesh.GetSettingsCount();
            var choices = new List<string>(settingsCount);
            var nameToId = new Dictionary<string, int>();

            for (var i = 0; i < settingsCount; i++)
            {
                var settings = NavMesh.GetSettingsByIndex(i);
                var name = NavMesh.GetSettingsNameFromID(settings.agentTypeID);
                choices.Add(name);
                nameToId.Add(name, settings.agentTypeID);
            }

            var currentChoice = NavMesh.GetSettingsNameFromID(property.intValue);

            var typeField = new DropdownField(choices, currentChoice)
            {
                label = property.displayName
            };
            typeField.AddToClassList("unity-base-field__aligned");

            typeField.RegisterValueChangedCallback(evt =>
            {
                property.intValue = nameToId.GetValueOrDefault(evt.newValue);
                property.serializedObject.ApplyModifiedProperties();
            });

            return typeField;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.Integer)
            {
                EditorGUI.HelpBox(position, "NavMeshAgentId can use only with int.", MessageType.Error);
                return;
            }

            EditorGUI.BeginProperty(position, label, property);
            var settingsCount = NavMesh.GetSettingsCount();
            var choices = new GUIContent[settingsCount];
            var nameToId = new Dictionary<string, int>();
            var currentIndex = 0;

            for (var i = 0; i < settingsCount; i++)
            {
                var settings = NavMesh.GetSettingsByIndex(i);
                var name = NavMesh.GetSettingsNameFromID(settings.agentTypeID);
                choices[i] = new GUIContent(name);
                nameToId.Add(name, settings.agentTypeID);

                if (settings.agentTypeID == property.intValue)
                    currentIndex = i;
            }

            currentIndex = EditorGUI.Popup(position, label, currentIndex, choices);
            property.intValue = nameToId.GetValueOrDefault(choices[currentIndex].text);
            EditorGUI.EndProperty();
        }
    }
}
