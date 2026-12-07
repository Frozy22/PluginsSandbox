using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FrozenBox.Utils.Editor
{
    [CustomPropertyDrawer(typeof(ReadonlyList<>))]
    public class ReadonlyListDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var listProperty = property.FindPropertyRelative("_list");
            var listField = new PropertyField(listProperty, property.displayName)
            {
                enabledSelf = false
            };
            listField.BindProperty(listProperty);
            return listField;
        }
    }
}