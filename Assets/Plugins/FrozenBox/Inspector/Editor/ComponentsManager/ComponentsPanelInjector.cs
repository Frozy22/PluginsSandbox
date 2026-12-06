using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace FrozenBox.Inspector.Editor.ComponentsManager
{
    /// <summary>
    /// Inserts <see cref="ComponentsPanel"/> into every Inspector/Properties window right below the
    /// Transform (or RectTransform) editor, without replacing any built-in editor.
    /// <para>
    /// <see cref="UnityEditor.Editor.finishedDefaultHeaderGUI"/> is used only as a signal that a
    /// GameObject inspector is being drawn; the actual work is idempotent and runs on the next
    /// editor tick, so an Inspector that rebuilds its tree simply gets the panel again.
    /// </para>
    /// <para>
    /// Relies on the Inspector layout: the <c>unity-inspector-editors-list</c> element holds one
    /// child per entry of the window's <see cref="ActiveEditorTracker"/>, in the same order.
    /// When this layout or <c>PropertyEditor.tracker</c> is not found, the panel is simply not shown.
    /// </para>
    /// </summary>
    [InitializeOnLoad]
    internal static class ComponentsPanelInjector
    {
        private const string EDITORS_LIST_CLASS = "unity-inspector-editors-list";

        private static readonly Type? PropertyEditorType =
            typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.PropertyEditor");

        private static readonly PropertyInfo? TrackerProperty = PropertyEditorType?.GetProperty("tracker",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        // Editor-only debounce flag, not [AutoStaticsCleanup]: it is reset by the delayCall it schedules,
        // and entering Play Mode without a domain reload does not drop pending delayCall callbacks.
        private static bool _isRefreshScheduled;

        static ComponentsPanelInjector()
        {
            if (PropertyEditorType == null || TrackerProperty == null)
            {
                Debug.LogWarning("FrozenBox Inspector: PropertyEditor.tracker was not found, " +
                                 "the components panel is disabled.");
                return;
            }

            UnityEditor.Editor.finishedDefaultHeaderGUI += HandleHeaderGUI;
        }

        private static void HandleHeaderGUI(UnityEditor.Editor editor)
        {
            if (_isRefreshScheduled || editor.target is not GameObject)
                return;

            _isRefreshScheduled = true;
            EditorApplication.delayCall += RefreshAllWindows;
        }

        private static void RefreshAllWindows()
        {
            _isRefreshScheduled = false;

            foreach (var window in Resources.FindObjectsOfTypeAll(PropertyEditorType!))
            {
                if (window is EditorWindow editorWindow
                    && TrackerProperty!.GetValue(editorWindow) is ActiveEditorTracker tracker)
                    Refresh(editorWindow, tracker);
            }
        }

        private static void Refresh(EditorWindow window, ActiveEditorTracker tracker)
        {
            var editorsList = window.rootVisualElement.Q(null, EDITORS_LIST_CLASS);
            if (editorsList == null)
                return;

            var panel = editorsList.Children().OfType<ComponentsPanel>().FirstOrDefault();
            var editors = tracker.activeEditors;
            var editorElements = editorsList.Children().Where(child => child is not ComponentsPanel).ToList();

            if (!TryGetComponentTypes(editors, editorElements, out var componentTypes))
            {
                panel?.RemoveFromHierarchy();
                return;
            }

            var gameObjects = editors[0].targets;

            if (panel == null || !panel.Matches(gameObjects, componentTypes))
            {
                panel?.RemoveFromHierarchy();
                panel = new ComponentsPanel(gameObjects, componentTypes);
            }

            var transformElement = editorElements[1];
            if (panel.parent != editorsList || editorsList.IndexOf(panel) != editorsList.IndexOf(transformElement) + 1)
            {
                panel.RemoveFromHierarchy();
                editorsList.Insert(editorsList.IndexOf(transformElement) + 1, panel);
            }

            InspectorStyleInjector.Instance.TryInject(editorsList);
            panel.Bind(tracker, editorElements);
        }

        private static bool TryGetComponentTypes(UnityEditor.Editor[] editors, List<VisualElement> editorElements,
            out List<Type> componentTypes)
        {
            componentTypes = new List<Type>();

            // The tree must mirror the tracker, otherwise elements cannot be matched to components.
            if (editors.Length < 3 || editorElements.Count != editors.Length
                || editors[0] == null || editors[0].target is not GameObject
                || editors[1] == null || editors[1].target is not Transform)
                return false;

            for (var i = 2; i < editors.Length; i++)
            {
                var target = editors[i] != null ? editors[i].target : null;
                if (target is not Component)
                    continue;

                var type = target.GetType();
                if (!componentTypes.Contains(type))
                    componentTypes.Add(type);
            }

            return componentTypes.Count > 1;
        }

        internal static bool IsSameSelection(Object[] left, Object[] right)
            => left.Length == right.Length && left.SequenceEqual(right);
    }
}
