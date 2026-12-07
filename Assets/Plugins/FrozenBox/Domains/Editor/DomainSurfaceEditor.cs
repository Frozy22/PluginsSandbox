using System.Linq;
using FrozenBox.Serialization.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace FrozenBox.Domains.Editor
{
    [CustomEditor(typeof(DomainSurface))]
    [CanEditMultipleObjects]
    public class DomainSurfaceEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            foreach (var property in serializedObject.GetIterator().GetVisibleChildren(false))
            {
                var propertyField = new PropertyField(property) { name = property.name };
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

            root.Add(new Button(() =>
            {
                foreach (var surface in targets.Cast<DomainSurface>()) DomainSurfaceBaker.Bake(surface);
                UpdateStatus();
            })
            {
                text = "Bake Surface",
                tooltip = "Sample the NavMesh inside the Domain and save the points to the data asset."
            });

            return root;

            void UpdateStatus()
            {
                if (target is not DomainSurface surface) return;
                var data = surface.Data;
                if (data == null)
                {
                    status.text = "Not baked.";
                    status.messageType = HelpBoxMessageType.Warning;
                    return;
                }

                var upToDate = surface.IsUpToDate();
                status.text = $"{data.PointCount} points, {data.SizeX}x{data.SizeZ} cells of {data.CellSize:0.##} m." +
                              (upToDate ? string.Empty : " The Domain colliders changed: bake again.");
                status.messageType = upToDate ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning;
            }
        }
    }
}
