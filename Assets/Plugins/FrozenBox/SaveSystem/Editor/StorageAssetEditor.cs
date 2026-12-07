using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FrozenBox.SaveSystem.Editor
{
    /// <summary>
    /// Inspector of a storage: the usual fields, problems found by validation, and platform overrides shown
    /// next to the common default they replace. Overrides can be added only for declared keys and reverted.
    /// </summary>
    [CustomEditor(typeof(StorageAsset))]
    public sealed class StorageAssetEditor : UnityEditor.Editor
    {
        private const string OverridesProperty = "_overrides";
        private const string DefaultsProperty = "_defaults";

        private VisualElement? _overrides;
        private HelpBox? _problems;

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            _problems = new HelpBox("", HelpBoxMessageType.Error);
            root.Add(_problems);

            var property = serializedObject.GetIterator();
            for (var enter = true; property.NextVisible(enter); enter = false)
            {
                if (property.name == OverridesProperty) continue;
                var field = new PropertyField(property.Copy());
                if (property.name == "m_Script") field.SetEnabled(false);
                root.Add(field);
            }

            root.Add(new Label("Platform Overrides") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 8 } });
            _overrides = new VisualElement();
            root.Add(_overrides);
            root.Add(new Button(AddProfile) { text = "Add Platform Profile" });

            RebuildOverrides();
            RefreshProblems();
            root.TrackSerializedObjectValue(serializedObject, _ => RefreshProblems());
            Undo.undoRedoPerformed += HandleUndo;
            root.RegisterCallback<DetachFromPanelEvent>(_ => Undo.undoRedoPerformed -= HandleUndo);
            return root;
        }

        private void HandleUndo()
        {
            serializedObject.Update();
            RebuildOverrides();
            RefreshProblems();
        }

        private void RefreshProblems()
        {
            if (_problems == null) return;
            var problems = ((StorageAsset)target).Validate();
            _problems.text = string.Join("\n", problems);
            _problems.style.display = problems.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void RebuildOverrides()
        {
            if (_overrides == null) return;
            _overrides.Clear();
            serializedObject.Update();
            var asset = (StorageAsset)target;
            var overrides = serializedObject.FindProperty(OverridesProperty);
            for (var index = 0; index < overrides.arraySize; index++)
                _overrides.Add(CreateOverrideBox(asset, overrides, index));
            _overrides.Bind(serializedObject);
        }

        private VisualElement CreateOverrideBox(StorageAsset asset, SerializedProperty overrides, int index)
        {
            var element = overrides.GetArrayElementAtIndex(index);
            var box = new VisualElement
            {
                style =
                {
                    marginTop = 4, paddingLeft = 6, paddingRight = 6, paddingTop = 4, paddingBottom = 4,
                    borderLeftWidth = 1, borderRightWidth = 1, borderTopWidth = 1, borderBottomWidth = 1,
                    borderLeftColor = Color.gray, borderRightColor = Color.gray, borderTopColor = Color.gray,
                    borderBottomColor = Color.gray
                }
            };

            var profileField = new PropertyField(element.FindPropertyRelative("_profile"), "Profile");
            box.Add(profileField);

            var values = element.FindPropertyRelative(DefaultsProperty);
            var used = new HashSet<string>();
            for (var valueIndex = 0; valueIndex < values.arraySize; valueIndex++)
            {
                var entry = values.GetArrayElementAtIndex(valueIndex);
                var key = entry.FindPropertyRelative("_key").stringValue;
                used.Add(key);
                var row = new VisualElement { style = { marginTop = 4 } };
                var header = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                header.Add(new Label(key) { style = { unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1 } });
                header.Add(new Label("Common: " + DescribeCommon(asset, key)) { style = { color = Color.gray, marginRight = 6 } });
                var capturedIndex = valueIndex;
                header.Add(new Button(() => RemoveValue(index, capturedIndex)) { text = "Revert" });
                row.Add(header);
                row.Add(new PropertyField(entry.FindPropertyRelative("_value"), "Value"));
                box.Add(row);
            }

            var footer = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 4 } };
            var addButton = new Button { text = "Override Key..." };
            addButton.clicked += () => ShowKeyMenu(asset, index, used);
            footer.Add(addButton);
            footer.Add(new Button(() => RemoveProfile(index)) { text = "Remove Profile" });
            box.Add(footer);
            return box;
        }

        private static string DescribeCommon(StorageAsset asset, string key) =>
            asset.TryGetDefault(key, out var token) ? token.ToString(Formatting.None) : "(not declared)";

        private void ShowKeyMenu(StorageAsset asset, int overrideIndex, HashSet<string> used)
        {
            var menu = new GenericMenu();
            foreach (var common in asset.Defaults)
            {
                if (string.IsNullOrEmpty(common.Key) || common.Value == null) continue;
                if (used.Contains(common.Key)) menu.AddDisabledItem(new GUIContent(common.Key));
                else menu.AddItem(new GUIContent(common.Key), false, () => AddValue(overrideIndex, common));
            }

            if (menu.GetItemCount() == 0) menu.AddDisabledItem(new GUIContent("No common defaults"));
            menu.ShowAsContext();
        }

        private void AddProfile()
        {
            serializedObject.Update();
            var overrides = serializedObject.FindProperty(OverridesProperty);
            overrides.arraySize++;
            var element = overrides.GetArrayElementAtIndex(overrides.arraySize - 1);
            element.FindPropertyRelative("_profile").objectReferenceValue = null;
            element.FindPropertyRelative(DefaultsProperty).arraySize = 0;
            serializedObject.ApplyModifiedProperties();
            RebuildOverrides();
        }

        private void RemoveProfile(int index)
        {
            serializedObject.Update();
            serializedObject.FindProperty(OverridesProperty).DeleteArrayElementAtIndex(index);
            serializedObject.ApplyModifiedProperties();
            RebuildOverrides();
        }

        // The override starts as a copy of the common value, so only what differs has to be edited.
        private void AddValue(int overrideIndex, StorageDefault common)
        {
            serializedObject.Update();
            var values = serializedObject.FindProperty(OverridesProperty).GetArrayElementAtIndex(overrideIndex)
                .FindPropertyRelative(DefaultsProperty);
            values.arraySize++;
            var entry = values.GetArrayElementAtIndex(values.arraySize - 1);
            entry.FindPropertyRelative("_key").stringValue = common.Key;
            entry.FindPropertyRelative("_value").managedReferenceValue =
                JsonUtility.FromJson(JsonUtility.ToJson(common.Value), common.Value!.GetType());
            serializedObject.ApplyModifiedProperties();
            RebuildOverrides();
        }

        private void RemoveValue(int overrideIndex, int valueIndex)
        {
            serializedObject.Update();
            serializedObject.FindProperty(OverridesProperty).GetArrayElementAtIndex(overrideIndex)
                .FindPropertyRelative(DefaultsProperty).DeleteArrayElementAtIndex(valueIndex);
            serializedObject.ApplyModifiedProperties();
            RebuildOverrides();
        }
    }
}
