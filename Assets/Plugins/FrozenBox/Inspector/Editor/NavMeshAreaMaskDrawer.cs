using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UIElements;

namespace FrozenBox.Inspector.Editor
{
    [CustomPropertyDrawer(typeof(NavMeshAreaMaskAttribute))]
    public class NavMeshAreaMaskDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            if (property.propertyType != SerializedPropertyType.Integer)
            {
                return new HelpBox("NavMeshAreaMask can use only with int.", HelpBoxMessageType.Error);
            }

            var areaNames = NavMesh.GetAreaNames();
            var choices = new List<string>(areaNames);

            var maskField = new MaskField(choices, NavMesh.AllAreas)
            {
                label = property.displayName
            };
            maskField.AddToClassList("unity-base-field__aligned");

            int currentRealMask = property.intValue;
            int editorMask = 0;

            for (int i = 0; i < areaNames.Length; i++)
            {
                int realBit = 1 << NavMesh.GetAreaFromName(areaNames[i]);

                if ((currentRealMask & realBit) != 0)
                    editorMask |= (1 << i);
            }

            maskField.value = editorMask;

            maskField.RegisterValueChangedCallback(evt =>
            {
                int newEditorMask = evt.newValue;
                int newRealMask = 0;

                for (int i = 0; i < areaNames.Length; i++)
                {
                    if ((newEditorMask & (1 << i)) != 0)
                        newRealMask |= 1 << NavMesh.GetAreaFromName(areaNames[i]);
                }

                property.intValue = newRealMask;
                property.serializedObject.ApplyModifiedProperties();
            });

            return maskField;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.Integer)
            {
                EditorGUI.HelpBox(position, "NavMeshAreaMask can use only with int.", MessageType.Error);
                return;
            }

            EditorGUI.BeginProperty(position, label, property);

            string[] areaNames = NavMesh.GetAreaNames();
            int editorMask = 0;

            for (int i = 0; i < areaNames.Length; i++)
            {
                int realBit = 1 << NavMesh.GetAreaFromName(areaNames[i]);

                if ((property.intValue & realBit) != 0)
                    editorMask |= (1 << i);
            }

            editorMask = EditorGUI.MaskField(position, label, editorMask, areaNames);
            int newRealMask = 0;

            for (int i = 0; i < areaNames.Length; i++)
            {
                if ((editorMask & (1 << i)) != 0)
                    newRealMask |= 1 << NavMesh.GetAreaFromName(areaNames[i]);
            }

            property.intValue = newRealMask;
            EditorGUI.EndProperty();
        }
    }
}
