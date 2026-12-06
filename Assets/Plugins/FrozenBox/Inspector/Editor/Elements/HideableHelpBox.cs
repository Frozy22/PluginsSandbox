using FrozenBox.Inspector.Editor;
using FrozenBox.Utils;
using Unity.Properties;
using UnityEngine.UIElements;

namespace FrozenBox.Inspector.Runtime.Elements
{
    [UxmlElement]
    public partial class HideableHelpBox : HelpBox
    {
        [UxmlAttribute]
        public bool IsHidden
        {
            get => ClassListContains(StyleConstants.CLASS_HIDDEN_ELEMENT);
            set => this.SetClassPresence(StyleConstants.CLASS_HIDDEN_ELEMENT, value);
        }

        public HideableHelpBox() : this(string.Empty, HelpBoxMessageType.None)
        {
        }

        public HideableHelpBox(string text, HelpBoxMessageType messageType) : base(text, messageType)
        {
        }
    }
}