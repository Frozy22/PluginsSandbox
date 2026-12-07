using System;
using FrozenBox.Utils;
using UnityEditor;
using UnityEditor.Search;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
#if HAS_NETCODE_GO
using Unity.Netcode;
#endif

namespace FrozenBox.Inspector.Editor
{
    [CustomPropertyDrawer(typeof(PrefabWithComponentAttribute))]
    public class PrefabWithComponentDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var baseType = property.type switch
            {
                nameof(GameObject) => typeof(GameObject),
#if HAS_NETCODE_GO
                nameof(NetworkObject) => typeof(NetworkObject),
#endif
                _ => null
            };

            if (baseType == null || attribute is not PrefabWithComponentAttribute exactAttribute)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            EditorGUI.BeginProperty(position, label, property);

            EditorGUI.BeginChangeCheck();
            var newObj = EditorGUI.ObjectField(position.WithWidth(position.width - 60), label,
                property.objectReferenceValue, baseType, false);
            if (EditorGUI.EndChangeCheck())
            {
                if (baseType == typeof(GameObject))
                {
                    ValidateObject(newObj, exactAttribute.ComponentType, out GameObject? gameObj);
                    property.objectReferenceValue = gameObj;
                }
#if HAS_NETCODE_GO
                else
                {
                    ValidateObject(newObj, exactAttribute.ComponentType, out NetworkObject? netObj);
                    property.objectReferenceValue = netObj;
                }
#endif

                property.serializedObject.ApplyModifiedProperties();
            }

            if (GUI.Button(position.WithWidth(60, Alignment.TopRight), "Search"))
                HandleSearchButton(property, exactAttribute.ComponentType, baseType);

            EditorGUI.EndProperty();
        }

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var baseType = property.type switch
            {
                nameof(GameObject) => typeof(GameObject),
#if HAS_NETCODE_GO
                nameof(NetworkObject) => typeof(NetworkObject),
#endif
                _ => null
            };

            if (baseType == null || attribute is not PrefabWithComponentAttribute exactAttribute)
                return new PropertyField(property);

            var root = new VisualElement()
            {
                style =
                {
                    flexDirection = FlexDirection.Column,
                }
            };

            var propertyField = new PropertyField(property);
            root.Add(propertyField);
            propertyField.RegisterValueChangeCallback(evt =>
            {
                if (baseType == typeof(GameObject))
                {
                    if (!ValidateObject(evt.changedProperty.objectReferenceValue, exactAttribute.ComponentType,
                            out GameObject? _))
                    {
                        property.serializedObject.Update();
                        property.objectReferenceValue = null;
                        property.serializedObject.ApplyModifiedProperties();
                    }
                }
#if HAS_NETCODE_GO
                else
                {
                    if (!ValidateObject(evt.changedProperty.objectReferenceValue, exactAttribute.ComponentType,
                            out NetworkObject? _))
                    {
                        property.serializedObject.Update();
                        property.objectReferenceValue = null;
                        property.serializedObject.ApplyModifiedProperties();
                    }
                }
#endif
            });

            var searchButton = new Button(() => HandleSearchButton(property, exactAttribute.ComponentType, baseType));
            root.Add(searchButton);

            return root;
        }

        private void HandleSearchButton(SerializedProperty property, Type componentType, Type baseType)
        {
            SearchService.ShowObjectPicker(
                trackingHandler: null,
                selectHandler: (selectedObj, _) =>
                {
                    property.serializedObject.Update();

                    if (baseType == typeof(GameObject))
                    {
                        ValidateObject(selectedObj, componentType, out GameObject? gameObj);
                        property.objectReferenceValue = gameObj;
                    }
#if HAS_NETCODE_GO
                    else
                    {
                        ValidateObject(selectedObj, componentType, out NetworkObject? netObj);
                        property.objectReferenceValue = netObj;
                    }
#endif

                    property.serializedObject.ApplyModifiedProperties();
                },
                typeName: "",
                searchText: $"t:{componentType.Name} prefab:Base",
#if HAS_NETCODE_GO
                filterType: typeof(NetworkObject)
#else
                filterType: typeof(GameObject)
#endif
            );
        }

        private bool ValidateObject(Object obj, Type componentType, out GameObject? networkObject)
        {
            switch (obj)
            {
                case GameObject gameObj when gameObj.TryGetComponent(componentType, out _):
                    networkObject = gameObj;
                    break;
#if HAS_NETCODE_GO
                case NetworkObject netObj when netObj.TryGetComponent(componentType, out _):
                    networkObject = netObj.gameObject;
                    break;
#endif
                case Component component when componentType.IsInstanceOfType(obj):
                    networkObject = component.gameObject;
                    break;
                default:
                    networkObject = null;
                    break;
            }

            // An empty field is valid; an object without the component is not.
            if (networkObject == null)
                return obj == null;

            return PrefabUtility.IsPartOfPrefabAsset(networkObject);
        }

#if HAS_NETCODE_GO
        private bool ValidateObject(Object obj, Type componentType, out NetworkObject? networkObject)
        {
            switch (obj)
            {
                case GameObject gameObj when gameObj.TryGetComponent(componentType, out _):
                    gameObj.TryGetComponent(out networkObject);
                    break;
                case NetworkObject netObj when netObj.TryGetComponent(componentType, out _):
                    networkObject = netObj;
                    break;
                case Component component when componentType.IsInstanceOfType(obj):
                    component.TryGetComponent(out networkObject);
                    break;
                default:
                    networkObject = null;
                    break;
            }

            if (networkObject == null)
                return obj == null;

            return PrefabUtility.IsPartOfPrefabAsset(networkObject);
        }
#endif
    }
}
