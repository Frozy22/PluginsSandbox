using System;
using System.Collections.Generic;
using System.Linq;
using FrozenBox.Utils;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace FrozenBox.Inspector.Editor.ComponentsManager
{
    /// <summary>
    /// Row of component buttons shown under the Transform editor.
    /// Click shows only that component, Shift+Click toggles it.
    /// Two modes, switched by the last button:
    /// <list type="bullet">
    /// <item><b>Hide</b>: editors are hidden with a USS class; the state is saved in <see cref="ComponentsManagerCache"/>.</item>
    /// <item><b>Fold</b>: editors are collapsed through <see cref="ActiveEditorTracker"/>; Unity keeps the state itself.</item>
    /// </list>
    /// </summary>
    internal sealed class ComponentsPanel : VisualElement
    {
        private const string PANEL_CLASS = "fr--components-panel";
        private const string BUTTON_CLASS = "fr--go-inspector-context__button";
        private const string BUTTON_TOGGLED_CLASS = "fr--go-inspector-context__toggled_button";
        private const string MODE_BUTTON_CLASS = "fr--components-panel__mode_button";
        private const string FOLD_MODE_PREF_KEY = "FrozenBox.Inspector.ComponentsPanel.FoldMode";

        private sealed class Entry
        {
            public Type Type = null!;
            public Button Button = null!;
            public bool IsHidden;
            public readonly List<int> EditorIndices = new();
            public readonly List<VisualElement> Elements = new();
        }

        private readonly Object[] _gameObjects;
        private readonly List<Entry> _entries = new();
        private readonly Button _modeButton;
        private ActiveEditorTracker? _tracker;

        private static bool IsFoldMode
        {
            get => EditorPrefs.GetBool(FOLD_MODE_PREF_KEY, false);
            set => EditorPrefs.SetBool(FOLD_MODE_PREF_KEY, value);
        }

        public ComponentsPanel(Object[] gameObjects, IReadOnlyList<Type> componentTypes)
        {
            _gameObjects = gameObjects;
            AddToClassList(PANEL_CLASS);
            AddToClassList("fr--go-inspector-context__component_selection");

            foreach (var componentType in componentTypes)
            {
                var entry = new Entry { Type = componentType };
                entry.Button = new Button
                {
                    text = componentType.Name,
                    tooltip = $"{componentType.FullName}\nClick: show only this component\nShift+Click: toggle",
                    iconImage = Background.FromTexture2D(AssetPreview.GetMiniTypeThumbnail(componentType))
                };
                entry.Button.AddToClassList(BUTTON_CLASS);
                // A single handler: Button.clicked does not fire with Shift held, ClickEvent always does.
                entry.Button.RegisterCallback<ClickEvent>(evt => HandleClick(entry, evt.shiftKey));

                _entries.Add(entry);
                Add(entry.Button);
            }

            _modeButton = new Button(ToggleMode);
            _modeButton.AddToClassList(BUTTON_CLASS);
            _modeButton.AddToClassList(MODE_BUTTON_CLASS);
            Add(_modeButton);

            if (!IsFoldMode)
                LoadHiddenState();

            UpdateModeButton();
        }

        public bool Matches(Object[] gameObjects, IReadOnlyList<Type> componentTypes)
            => ComponentsPanelInjector.IsSameSelection(_gameObjects, gameObjects)
               && _entries.Select(entry => entry.Type).SequenceEqual(componentTypes);

        /// <summary>Maps entries to the current editor elements and applies the state to them.</summary>
        public void Bind(ActiveEditorTracker tracker, IReadOnlyList<VisualElement> editorElements)
        {
            _tracker = tracker;
            var editors = tracker.activeEditors;

            foreach (var entry in _entries)
            {
                entry.EditorIndices.Clear();
                entry.Elements.Clear();

                for (var i = 0; i < editors.Length; i++)
                {
                    if (editors[i] == null || editors[i].target == null || editors[i].target.GetType() != entry.Type)
                        continue;

                    entry.EditorIndices.Add(i);
                    entry.Elements.Add(editorElements[i]);
                }

                if (IsFoldMode)
                    entry.IsHidden = entry.EditorIndices.Count > 0 && entry.EditorIndices.All(i => tracker.GetVisible(i) == 0);

                ApplyState(entry);
            }
        }

        private void HandleClick(Entry clicked, bool isToggle)
        {
            if (isToggle)
            {
                SetHidden(clicked, !clicked.IsHidden);
            }
            else
            {
                foreach (var entry in _entries)
                    SetHidden(entry, entry != clicked);
            }

            if (!IsFoldMode)
                SaveHiddenState();
        }

        private void SetHidden(Entry entry, bool isHidden)
        {
            if (entry.IsHidden == isHidden)
                return;

            entry.IsHidden = isHidden;

            if (IsFoldMode && _tracker != null)
                SetExpanded(entry, !isHidden);

            ApplyState(entry);
        }

        private void ApplyState(Entry entry)
        {
            entry.Button.SetClassPresence(BUTTON_TOGGLED_CLASS, entry.IsHidden);

            var hideElement = entry.IsHidden && !IsFoldMode;
            foreach (var element in entry.Elements)
                element.SetClassPresence(StyleConstants.CLASS_HIDDEN_ELEMENT, hideElement);
        }

        private void SetExpanded(Entry entry, bool isExpanded)
        {
            var editors = _tracker!.activeEditors;

            foreach (var index in entry.EditorIndices)
            {
                if (index >= editors.Length || editors[index] == null)
                    continue;

                _tracker.SetVisible(index, isExpanded ? 1 : 0);
                foreach (var target in editors[index].targets)
                    InternalEditorUtility.SetIsInspectorExpanded(target, isExpanded);
            }
        }

        private void ToggleMode()
        {
            IsFoldMode = !IsFoldMode;

            if (IsFoldMode)
            {
                // Take the real fold state; hidden editors become visible again.
                foreach (var entry in _entries)
                {
                    entry.IsHidden = _tracker != null && entry.EditorIndices.Count > 0
                                     && entry.EditorIndices.All(i => _tracker.GetVisible(i) == 0);
                    ApplyState(entry);
                }
            }
            else
            {
                LoadHiddenState();
                foreach (var entry in _entries)
                    ApplyState(entry);
            }

            UpdateModeButton();
        }

        private void UpdateModeButton()
        {
            _modeButton.text = IsFoldMode ? "Mode: Fold" : "Mode: Hide";
            _modeButton.tooltip = IsFoldMode
                ? "Components are collapsed. Click to hide them instead."
                : "Components are hidden. Click to collapse them instead.";
        }

        // The cache is keyed by the Transform, as in the previous Transform-editor based version.
        private GlobalObjectId[] GetCacheKeys()
        {
            var transforms = _gameObjects.OfType<GameObject>().Select(gameObject => (Object)gameObject.transform).ToArray();
            var ids = new GlobalObjectId[transforms.Length];
            GlobalObjectId.GetGlobalObjectIdsSlow(transforms, ids);
            return ids;
        }

        private void LoadHiddenState()
        {
            foreach (var entry in _entries)
                entry.IsHidden = false;

            var keys = GetCacheKeys();
            if (keys.Length == 0 || !ComponentsManagerCache.Instance.TryGetValue(keys[0], out var savedString))
                return;

            var hiddenTypes = new HashSet<Type>(ResolveSavedTypes(savedString, _entries.Select(entry => entry.Type)));
            foreach (var entry in _entries)
                entry.IsHidden = hiddenTypes.Contains(entry.Type);
        }

        private void SaveHiddenState()
        {
            var cache = ComponentsManagerCache.Instance;
            var hiddenComponents = string.Join('|', _entries.Where(entry => entry.IsHidden)
                .Select(entry => entry.Type.FullName ?? entry.Type.Name));

            foreach (var key in GetCacheKeys())
            {
                if (string.IsNullOrEmpty(hiddenComponents))
                    cache.Remove(key);
                else
                    cache.Add(key, hiddenComponents);
            }
        }

        // Types are saved by full name; short names are still accepted for entries written by
        // older versions, but only when they identify a single type on the object.
        internal static IEnumerable<Type> ResolveSavedTypes(string savedString, IEnumerable<Type> types)
        {
            var byFullName = new Dictionary<string, Type>();
            var byShortName = new Dictionary<string, Type?>();

            foreach (var type in types)
            {
                byFullName[type.FullName ?? type.Name] = type;
                byShortName[type.Name] = byShortName.ContainsKey(type.Name) ? null : type;
            }

            foreach (var name in savedString.Split('|'))
            {
                if (byFullName.TryGetValue(name, out var type)
                    || (byShortName.TryGetValue(name, out var shortType) && (type = shortType) != null))
                    yield return type;
            }
        }
    }
}
