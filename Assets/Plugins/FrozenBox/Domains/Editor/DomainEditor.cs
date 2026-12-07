using System.Linq;
using FrozenBox.Serialization.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace FrozenBox.Domains.Editor
{
    [CustomEditor(typeof(Domain))]
    [CanEditMultipleObjects]
    public class DomainEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            var iterator = serializedObject.GetIterator();

            foreach (var property in iterator.GetVisibleChildren(false))
            {
                var propertyField = new PropertyField(property);
                propertyField.name = property.name;
                propertyField.AddToClassList("unity-base-field__aligned");
                propertyField.BindProperty(property);

                if (property is { propertyType: SerializedPropertyType.ObjectReference, name: "m_Script" })
                    propertyField.enabledSelf = false;

                root.Add(propertyField);
            }

            var button = new Button(() =>
            {
                foreach (var domain in targets.Cast<Domain>())
                    domain.Editor_Bake();
            })
            {
                text = "Bake"
            };
            root.Add(button);

            return root;
        }
    }
}