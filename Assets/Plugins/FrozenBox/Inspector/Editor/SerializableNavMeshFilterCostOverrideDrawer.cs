using FrozenBox.Utils;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FrozenBox.Inspector.Editor
{
    [CustomPropertyDrawer(typeof(SerializableNavMeshFilter.CostOverride))]
    public class SerializableNavMeshFilterCostOverrideDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = new PropertyField(property);
            root.BindProperty(property);
            root.style.flexDirection = FlexDirection.Row;
            return root;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var areaIdProperty = property.FindPropertyRelative("AreaId");
            var costProperty = property.FindPropertyRelative("Cost");

            EditorGUI.BeginProperty(position, label, property);
            EditorGUI.PropertyField(position.WithWidth(position.width * 0.5f, Alignment.TopLeft), areaIdProperty,
                GUIContent.none);
            EditorGUI.PropertyField(position.WithWidth(position.width * 0.5f, Alignment.TopRight), costProperty,
                GUIContent.none);
            EditorGUI.EndProperty();
        }
    }
}
