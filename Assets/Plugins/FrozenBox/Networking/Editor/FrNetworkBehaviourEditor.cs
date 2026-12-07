using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FrozenBox.Networking.FrozenBox.Networking.Runtime;
using FrozenBox.Serialization.Editor;
using Unity.Netcode;
#if HAS_NETCODE_GO_3
using Unity.Netcode.GameObjects.Editor;
#else
using Unity.Netcode.Editor;
#endif
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FrozenBox.Networking.Editor
{
    [CustomEditor(typeof(NetworkBehaviour), true)]
    [CanEditMultipleObjects]
    public class FrNetworkBehaviourEditor : NetworkBehaviourEditor
    {
        private FieldInfo? _initField;
        private MethodInfo? _initMethod;
        private FieldInfo? _namesField;
        private MethodInfo? _drawMethod;

        public override VisualElement CreateInspectorGUI()
        {
            TryInit();
            var root = new VisualElement();
            _namesField ??= typeof(NetworkBehaviourEditor).GetField("m_NetworkVariableNames",
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (_namesField?.GetValue(this) is not List<string> names) return new Label("failed init names");

            var iterator = serializedObject.GetIterator();

            foreach (var property in iterator.GetVisibleChildren(false))
            {
                if (names.Contains(ObjectNames.NicifyVariableName(property.name)))
                {
                    // Skip rendering of NetworkVars, they have special rendering
                    continue;
                }

                var propertyField = new PropertyField(property);
                propertyField.name = property.name;
                propertyField.AddToClassList("unity-base-field__aligned");
                propertyField.BindProperty(property);

                if (property is { propertyType: SerializedPropertyType.ObjectReference, name: "m_Script" })
                    propertyField.enabledSelf = false;

                root.Add(propertyField);
            }

            var baseInspector = new IMGUIContainer(OnGUI)
            {
                style = { paddingTop = root.childCount > 0 && names.Count > 0 ? 16 : 0 }
            };

            root.Add(baseInspector);
            return root;
        }

        private void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            serializedObject.Update();

            _namesField ??= typeof(NetworkBehaviourEditor).GetField("m_NetworkVariableNames",
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (_namesField?.GetValue(this) is not List<string> names) return;

            _drawMethod ??= typeof(NetworkBehaviourEditor).GetMethod("RenderNetworkVariable",
                BindingFlags.NonPublic | BindingFlags.Instance);

            for (int i = 0; i < names.Count; i++)
                _drawMethod?.Invoke(this, new object[] { i });

            EditorGUI.EndChangeCheck();
            serializedObject.ApplyModifiedProperties();
        }

        private void TryInit()
        {
            _initField ??=
                typeof(NetworkBehaviourEditor).GetField("m_Initialized",
                    BindingFlags.NonPublic | BindingFlags.Instance);

            if (_initField != null && !(bool)_initField.GetValue(this))
            {
                serializedObject.Update();
                var scriptProperty = serializedObject.FindProperty("m_Script");
                if (scriptProperty == null)
                {
                    return;
                }

                _initMethod ??=
                    typeof(NetworkBehaviourEditor).GetMethod("Init", BindingFlags.NonPublic | BindingFlags.Instance);
                var targetScript = scriptProperty.objectReferenceValue as MonoScript;
                _initMethod?.Invoke(this, new[] { targetScript });
            }
        }
    }
}