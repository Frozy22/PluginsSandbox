using System;
using FrozenBox.Utils;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.UIElements;
#endif
using UnityEngine;
using UnityEngine.UIElements;

namespace FrozenBox.Inspector.Runtime
{
    [AttributeUsage(AttributeTargets.Field)]
    public class GuidGenAttribute : PropertyAttribute
    {
    }

#if UNITY_EDITOR
    [CustomPropertyDrawer(typeof(GuidGenAttribute))]
    public class GuidGenDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.GUID)
            {
                GUI.Label(position, $"{property.displayName} is not a GUID.");
                return;
            }

            EditorGUI.PropertyField(position.WithWidth(position.width * 0.75f, Alignment.TopLeft), property, label);

            if (GUI.Button(position.WithWidth(position.width * 0.25f, Alignment.TopRight), "Gen"))
            {
                property.guidValue = GUID.Generate();
                property.serializedObject.ApplyModifiedProperties();
            }
        }

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            if (property.propertyType != SerializedPropertyType.GUID)
                return new Label($"{property.displayName} is not a GUID.");

            var root = new VisualElement
            {
                style = { flexDirection = FlexDirection.Row }
            };

            var propertyField = new PropertyField(property) { style = { flexGrow = 1 } };
            propertyField.BindProperty(property);
            root.Add(propertyField);

            var genButton = new Button(() =>
            {
                property.guidValue = GUID.Generate();
                property.serializedObject.ApplyModifiedProperties();
            })
            {
                text = "Gen"
            };
            root.Add(genButton);

            return root;
        }
    }
#endif
}