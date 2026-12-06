using System.Collections.Generic;
using UnityEngine.UIElements;

namespace FrozenBox.TagsSystem.Editor
{
    /// <summary>
    /// Stretches a custom inspector to the full height of the Inspector window, so that a block after a
    /// flex-growing spacer sits at the bottom, right above the Asset Labels panel. When the content is taller
    /// than the window, it simply scrolls. Styles changed on the window's elements are restored on detach.
    /// </summary>
    internal static class InspectorBottomDock
    {
        public static void Apply(VisualElement root)
        {
            root.style.flexGrow = 1;
            var restore = new List<(VisualElement element, StyleFloat grow)>();
            ScrollView? scrollView = null;
            StyleLength previousMinHeight = default;

            void OnViewportChanged(GeometryChangedEvent evt)
            {
                if (scrollView != null) scrollView.contentContainer.style.minHeight = scrollView.contentViewport.layout.height;
            }

            root.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                for (var element = root.parent; element != null; element = element.parent)
                {
                    if (element is ScrollView found)
                    {
                        scrollView = found;
                        break;
                    }

                    restore.Add((element, element.style.flexGrow));
                    element.style.flexGrow = 1;
                }

                if (scrollView == null) return;
                previousMinHeight = scrollView.contentContainer.style.minHeight;
                scrollView.contentViewport.RegisterCallback<GeometryChangedEvent>(OnViewportChanged);
                scrollView.contentContainer.style.minHeight = scrollView.contentViewport.layout.height;
            });

            root.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                foreach (var (element, grow) in restore) element.style.flexGrow = grow;
                restore.Clear();
                if (scrollView == null) return;
                scrollView.contentViewport.UnregisterCallback<GeometryChangedEvent>(OnViewportChanged);
                scrollView.contentContainer.style.minHeight = previousMinHeight;
                scrollView = null;
            });
        }
    }
}
