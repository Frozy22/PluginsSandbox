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

            var status = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            root.Add(status);
            UpdateStatus();
            status.schedule.Execute(UpdateStatus).Every(1000);

            var button = new Button(() =>
            {
                foreach (var domain in targets.Cast<Domain>())
                {
                    domain.Editor_Bake();
                    if (domain.Surface != null) DomainSurfaceBaker.Bake(domain.Surface);
                }

                UpdateStatus();
            })
            {
                text = "Bake",
                tooltip = "Collect the Include/Exclude colliders, bake the octree and the Domain Surface, if any."
            };
            root.Add(button);

            return root;

            void UpdateStatus()
            {
                if (target is not Domain domain) return;
                var octree = domain.Octree;
                var octreeText = !serializedObject.FindProperty("_useOctree").boolValue
                    ? "Octree: off, Contains tests the colliders."
                    : octree.IsBuilt
                        ? $"Octree: {octree.NodeCount} nodes, depth {octree.Depth}."
                        : "Octree: not baked.";
                var upToDate = domain.IsOctreeUpToDate();
                status.text = upToDate ? octreeText : octreeText + " Out of date: bake the Domain.";
                status.messageType = upToDate ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning;
            }
        }
    }
}
