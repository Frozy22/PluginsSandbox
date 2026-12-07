using System;
using System.Linq;
using FrozenBox.Inspector.Editor;
using FrozenBox.Serialization.Editor;
using FrozenBox.Utils.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FrozenBox.StatsSystem.Editor
{
    [CustomPropertyDrawer(typeof(StatsDesc))]
    [Serializable]
    public class StatsDescDrawer : PropertyDrawer
    {
        [SerializeField] private VisualTreeAsset _statDescAsset = null!;

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var arrayProperty = property.FindPropertyRelative("_statDescs");
            var root = new PropertyField(arrayProperty, property.displayName);
            root.BindProperty(arrayProperty);

            root.ScheduledInit(TryInit, 30);
            InspectorStyleInjector.Instance.TryInject(root);
            return root;

            bool TryInit()
            {
                var listView = root.Q<ListView>();

                if (listView?.viewController == null)
                    return false;

                listView.viewController.itemsSourceSizeChanged += HandleItemsCountChanged;
                listView.makeItem = MakeItem;
                listView.showBoundCollectionSize = false;
                listView.overridingAddButtonBehavior += (_, button) =>
                {
                    var menu = new GenericDropdownMenu();
                    var assets = AssetDatabaseUtils.FindAssets<StatAsset>().ToHashSet();
                    assets.ExceptWith(arrayProperty.GetArrayElements()
                        .FindPropertyRelative("_statAsset")
                        .Select(assetProperty => assetProperty.objectReferenceValue as StatAsset)!);

                    foreach (var asset in assets)
                    {
                        var assetLocal = asset;
                        menu.AddItem(asset.name, false, () =>
                        {
                            arrayProperty.arraySize++;
                            arrayProperty.GetArrayElementAtIndex(arrayProperty.arraySize - 1)
                                .FindPropertyRelative("_statAsset").objectReferenceValue = assetLocal;
                            arrayProperty.serializedObject.ApplyModifiedProperties();
                            HandleItemsCountChanged();
                        });
                    }

                    menu.DropDown(button.worldBound, button, DropdownMenuSizeMode.Content);
                };
                HandleItemsCountChanged();
                return true;

                void HandleItemsCountChanged()
                    => listView.allowAdd = arrayProperty.arraySize < AssetDatabaseUtils.AssetsCount<StatAsset>();
            }

            VisualElement MakeItem()
            {
                var item = (BindableElement)_statDescAsset.CloneTree()[0];
                StatDescDrawer.SetupPropertyGUI(item);
                var assetField = item.Q<ObjectField>();
                assetField.enabledSelf = false;
                return item;
            }
        }
    }
}