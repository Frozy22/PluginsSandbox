using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace FrozenBox.Inspector.Editor
{
    [CustomPropertyDrawer(typeof(Component), true)]
    public class ComponentReferenceDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var field = new ObjectField(property.displayName)
            {
                objectType = GetComponentType(),
                allowSceneObjects = AllowSceneObjects(property),
                tooltip = property.tooltip
            };
            field.AddToClassList("unity-base-field__aligned");
            field.BindProperty(property);
            field.RegisterCallback<DragUpdatedEvent>(evt =>
            {
                if (!field.enabledInHierarchy ||
                    !TryGetCandidates(field.objectType, field.allowSceneObjects, out var candidates))
                    return;

                DragAndDrop.visualMode =
                    candidates.Length > 0 ? DragAndDropVisualMode.Link : DragAndDropVisualMode.Rejected;
                evt.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            field.RegisterCallback<DragPerformEvent>(evt =>
            {
                if (!field.enabledInHierarchy ||
                    !TryGetCandidates(field.objectType, field.allowSceneObjects, out var candidates))
                    return;

                evt.StopImmediatePropagation();
                if (candidates.Length == 0)
                    return;

                DragAndDrop.AcceptDrag();
                SelectComponent(candidates, component =>
                {
                    if (field.panel != null && field.enabledInHierarchy && component != null)
                        field.value = component;
                });
            }, TrickleDown.TrickleDown);
            return field;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var componentType = GetComponentType();
            var allowSceneObjects = AllowSceneObjects(property);
            var evt = Event.current;
            if (GUI.enabled && position.Contains(evt.mousePosition) &&
                (evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform) &&
                TryGetCandidates(componentType, allowSceneObjects, out var candidates))
            {
                DragAndDrop.visualMode =
                    candidates.Length > 0 ? DragAndDropVisualMode.Link : DragAndDropVisualMode.Rejected;
                if (evt.type == EventType.DragPerform && candidates.Length > 0)
                {
                    DragAndDrop.AcceptDrag();
                    // The menu outlives this GUI pass, so do not capture the iterator property.
                    var targets = property.serializedObject.targetObjects;
                    var propertyPath = property.propertyPath;
                    SelectComponent(candidates, component => AssignComponent(targets, propertyPath, component));
                }

                evt.Use();
            }

            EditorGUI.BeginProperty(position, label, property);
            var previousMixedValue = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            var value = EditorGUI.ObjectField(position, label, property.objectReferenceValue, componentType,
                allowSceneObjects);
            if (EditorGUI.EndChangeCheck())
                property.objectReferenceValue = value;
            EditorGUI.showMixedValue = previousMixedValue;
            EditorGUI.EndProperty();
        }

        private Type GetComponentType()
        {
            var type = fieldInfo.FieldType;
            if (type.IsArray)
                type = type.GetElementType()!;
            else if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
                type = type.GetGenericArguments()[0];
            return type;
        }

        private static bool AllowSceneObjects(SerializedProperty property)
        {
            foreach (var target in property.serializedObject.targetObjects)
                if (EditorUtility.IsPersistent(target))
                    return false;
            return true;
        }

        private static bool TryGetCandidates(Type componentType, bool allowSceneObjects, out Component[] candidates)
        {
            candidates = Array.Empty<Component>();
            // An explicitly dragged component must keep Unity's direct assignment behaviour.
            if (DragAndDrop.objectReferences.Length != 1 ||
                DragAndDrop.objectReferences[0] is not GameObject gameObject)
                return false;
            if (allowSceneObjects || EditorUtility.IsPersistent(gameObject))
                candidates = Array.FindAll(gameObject.GetComponents(componentType), component => component != null);
            return true;
        }

        private static void SelectComponent(Component[] candidates, Action<Component> assign)
        {
            if (candidates.Length == 1)
            {
                assign(candidates[0]);
                return;
            }

            var menu = new GenericMenu();
            var counts = new Dictionary<Type, int>();
            foreach (var candidate in candidates)
            {
                var type = candidate.GetType();
                counts.TryGetValue(type, out var index);
                counts[type] = ++index;
                menu.AddItem(new GUIContent($"{type.FullName} ({index})"), false, () => assign(candidate));
            }

            menu.ShowAsContext();
        }

        private static void AssignComponent(Object[] targets, string propertyPath, Component component)
        {
            if (component == null || Array.Exists(targets, target => target == null))
                return;
            using var serializedObject = new SerializedObject(targets);
            serializedObject.Update();
            var property = serializedObject.FindProperty(propertyPath);
            if (property == null || property.propertyType != SerializedPropertyType.ObjectReference ||
                !property.editable)
                return;
            property.objectReferenceValue = component;
            serializedObject.ApplyModifiedProperties();
        }
    }
}