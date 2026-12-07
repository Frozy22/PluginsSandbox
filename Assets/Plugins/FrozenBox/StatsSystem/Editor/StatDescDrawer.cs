using System;
using FrozenBox.Inspector.Editor;
using FrozenBox.Inspector.Runtime.Elements;
using FrozenBox.Utils;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FrozenBox.StatsSystem.Editor
{
    [CustomPropertyDrawer(typeof(StatDesc))]
    [Serializable]
    public class StatDescDrawer : PropertyDrawer
    {
        private const string STAT_ASSET_NAME = "_statAsset";
        private const string USE_DEFAULT_NAME = "_useDefaultValue";
        private const string VALUE_NAME = "_value";

        [SerializeField] private VisualTreeAsset _statDescAsset = null!;

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = (BindableElement)_statDescAsset.CloneTree()[0];
            root.BindProperty(property);

            var foldout = new Foldout
            {
                text = property.displayName,
                value = property.isExpanded
            };
            foldout.BindProperty(property);
            foldout.contentContainer.Add(root);

            SetupPropertyGUI(root);
            InspectorStyleInjector.Instance.TryInject(root);
            return foldout;
        }

        public static void SetupPropertyGUI(BindableElement root)
        {
            var helpBox = root.Q<HideableHelpBox>();
            var assetField = root.Q<ObjectField>();
            var valueField = root.Q<FloatField>("Value");
            var defaultValueField = root.Q<FloatField>("DefaultValue");
            var useDefaultField = root.Q<Toggle>();

            valueField.RegisterValueChangedCallback(evt =>
            {
                if (assetField.value is not StatAsset statAsset)
                    return;

                if (!statAsset.ValueRange.Contains(evt.newValue))
                    valueField.value = statAsset.ValueRange.Clamp(evt.newValue);
            });

            useDefaultField.labelElement.style.minWidth = 0;
            useDefaultField.labelElement.style.paddingTop = 2;

            assetField.RegisterValueChangedCallback(evt =>
            {
                var isAssigned = evt.newValue != null;
                valueField.parent.SetClassPresence(StyleConstants.CLASS_HIDDEN_ELEMENT, !isAssigned);
                helpBox.IsHidden = isAssigned;

                if (!isAssigned)
                    helpBox.text = "Required to Assign value!";

                if (evt.newValue is StatAsset statAsset)
                    defaultValueField.value = statAsset.DefaultValue;
            });

            useDefaultField.RegisterValueChangedCallback(evt =>
            {
                valueField.SetClassPresence(StyleConstants.CLASS_HIDDEN_ELEMENT, evt.newValue);
                defaultValueField.SetClassPresence(StyleConstants.CLASS_HIDDEN_ELEMENT, !evt.newValue);

                if (assetField.value is StatAsset statAsset)
                    defaultValueField.value = statAsset.DefaultValue;
            });
        }
    }
}