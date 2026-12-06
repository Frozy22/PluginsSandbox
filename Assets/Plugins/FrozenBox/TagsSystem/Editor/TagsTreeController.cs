using System.Collections.Generic;
using UnityEditor;
using UnityEngine.UIElements;

namespace FrozenBox.TagsSystem.Editor
{
    /// <summary>
    /// Builds the TreeView from the source model (which tolerates corrupt data) and keeps the expanded state
    /// in <see cref="TagsSourceEditorCache"/>. Item ids are tag indices: unique and stable across rebuilds.
    /// </summary>
    internal sealed class TagsTreeController
    {
        public readonly TagsSource tagsSource;
        public readonly SerializedObject serializedObject;
        public readonly TreeView treeView;

        /// <summary>Tag to focus after the next rebuild (a just-added tag).</summary>
        public TagGuid pendingFocus;

        private readonly HashSet<TagGuid> _visible = new();

        public TagsTreeController(SerializedObject serializedObject, TreeView treeView)
        {
            this.serializedObject = serializedObject;
            tagsSource = (TagsSource)serializedObject.targetObject;
            this.treeView = treeView;
        }

        public void Rebuild()
        {
            serializedObject.Update();
            var expanded = CollectExpanded() ?? LoadExpanded();

            var model = tagsSource.Model;
            _visible.Clear();
            var roots = new List<TreeViewItemData<TagNode>>();
            foreach (var index in model.Roots) roots.Add(BuildItem(model, index));
            treeView.SetRootItems(roots);
            treeView.Rebuild();

            if (expanded != null)
            {
                foreach (var guid in expanded)
                {
                    if (model.IndexByGuid.TryGetValue(guid, out var id)) treeView.ExpandItem(id);
                }
            }

            FocusPending(model);
        }

        // Per-user UI state: kept in EditorPrefs (survives restarts, never enters version control).
        private string PrefsKey => "FrozenBox.TagsSystem.Expanded." + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(tagsSource));

        /// <summary>Stores the expanded state; call when the inspector goes away.</summary>
        public void SaveExpanded()
        {
            var expanded = CollectExpanded();
            if (expanded == null) return;
            if (expanded.Count > 0) EditorPrefs.SetString(PrefsKey, string.Join(",", expanded));
            else EditorPrefs.DeleteKey(PrefsKey);
        }

        private HashSet<TagGuid>? CollectExpanded()
        {
            if (_visible.Count == 0) return null;
            var model = tagsSource.Model;
            var expanded = new HashSet<TagGuid>();
            foreach (var guid in _visible)
            {
                if (model.IndexByGuid.TryGetValue(guid, out var id) && treeView.IsExpanded(id)) expanded.Add(guid);
            }

            return expanded;
        }

        private HashSet<TagGuid>? LoadExpanded()
        {
            var saved = EditorPrefs.GetString(PrefsKey, string.Empty);
            if (saved.Length == 0) return null;
            var expanded = new HashSet<TagGuid>();
            foreach (var text in saved.Split(','))
            {
                if (TagGuid.TryParse(text, out var guid)) expanded.Add(guid);
            }

            return expanded;
        }

        private TreeViewItemData<TagNode> BuildItem(TagsSourceModel model, int index)
        {
            var node = model.NodeByIndex[index]!;
            _visible.Add(node.Guid);
            var children = new List<TreeViewItemData<TagNode>>();
            var childIndices = model.ChildrenByIndex[index];
            if (childIndices != null)
            {
                foreach (var child in childIndices) children.Add(BuildItem(model, child));
            }

            return new TreeViewItemData<TagNode>(index, node, children);
        }

        private void FocusPending(TagsSourceModel model)
        {
            if (pendingFocus.IsEmpty) return;
            var guid = pendingFocus;
            pendingFocus = default;
            if (!model.IndexByGuid.TryGetValue(guid, out var id)) return;

            for (var parent = model.ParentByIndex[id]; parent >= 0; parent = model.ParentByIndex[parent])
                treeView.ExpandItem(parent);
            treeView.SetSelectionById(id);
            treeView.ScrollToItemById(id);
            // Elements exist only after layout; focus the name field on the next frame.
            treeView.schedule.Execute(() => treeView.GetRootElementForId(id)?.Q<TextField>()?.Focus());
        }
    }
}
