using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FrozenBox.TagsSystem.Editor
{
    /// <summary>Project-wide code generation settings, stored in ProjectSettings (shared through version control).</summary>
    [FilePath("ProjectSettings/FrozenBoxTagsCodeGen.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class TagsCodeGenSettings : ScriptableSingleton<TagsCodeGenSettings>
    {
        public const string DefaultOutputFolder = "Assets/Generated/Tags";
        public const string DefaultAssemblyName = "Generated.Tags";

        [SerializeField] private string _outputFolder = DefaultOutputFolder;
        [SerializeField] private string _assemblyName = DefaultAssemblyName;

        public string OutputFolder => string.IsNullOrWhiteSpace(_outputFolder) ? DefaultOutputFolder : _outputFolder.TrimEnd('/');
        public string AssemblyName => string.IsNullOrWhiteSpace(_assemblyName) ? DefaultAssemblyName : _assemblyName;

        public void Save() => Save(true);

        [SettingsProvider]
        private static SettingsProvider CreateProvider() => new("Project/FrozenBox/TagsSystem/Code Generation", SettingsScope.Project)
        {
            activateHandler = (_, root) =>
            {
                var settings = instance;
                settings.hideFlags &= ~HideFlags.NotEditable;
                var serialized = new SerializedObject(settings);

                root.Add(new Label("Tags Code Generation") { style = { fontSize = 19, unityFontStyleAndWeight = FontStyle.Bold, marginLeft = 9, marginTop = 2, marginBottom = 8 } });
                var body = new VisualElement { style = { marginLeft = 9, marginRight = 9 } };
                root.Add(body);

                var folder = new TextField("Output Folder") { bindingPath = "_outputFolder", isDelayed = true, tooltip = "Folder under Assets for generated tag code and its assembly definition." };
                var assembly = new TextField("Assembly Name") { bindingPath = "_assemblyName", isDelayed = true, tooltip = "Name of the generated assembly. Custom asmdefs that use generated tags must reference it." };
                body.Add(folder);
                body.Add(assembly);
                body.Add(new Button(TagsCodeGenService.RegenerateAll) { text = "Regenerate All", style = { alignSelf = Align.FlexStart, marginTop = 6 } });
                body.Add(new HelpBox("Changing the assembly name replaces the generated assembly definition on the next regeneration. " +
                                     "Changing the folder leaves the old folder in place: delete it after regenerating.", HelpBoxMessageType.Info));

                body.Bind(serialized);
                body.TrackSerializedObjectValue(serialized, _ => settings.Save());
            },
        };
    }
}
