using System;
using FrozenBox.Inspector.Runtime.Elements;
using FrozenBox.Serialization.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace FrozenBox.Inspector.Editor.Elements
{
    public class AssignRequiredHelpBox : HideableHelpBox
    {
        public AssignRequiredHelpBox(SerializedProperty property, HelpBoxMessageType type = HelpBoxMessageType.Warning)
            : this(property, "Required to Assign value!", type)
        {
        }

        public AssignRequiredHelpBox(SerializedProperty property, string text,
            HelpBoxMessageType type = HelpBoxMessageType.Warning) : base(text, type)
        {
            this.TrackPropertyValue(property, HandlePropertyChanged);
            HandlePropertyChanged(property);
        }

        private void HandlePropertyChanged(SerializedProperty property)
        {
            var canHide = false;

            try
            {
                canHide = property.IsValueAssigned();
            }
            catch (NotImplementedException)
            {
                text = $"UNSUPPORTED PROPERTY TYPE: {property.propertyType}";
                messageType = HelpBoxMessageType.Error;
            }

            IsHidden = canHide;
        }
    }
}