using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FrozenBox.TagsSystem.Editor
{
    [CustomEditor(typeof(TagsSource))]
    public sealed class TagsSourceEditor : UnityEditor.Editor
    {
        private const string UndoAdd = "Add Tag";
        private const string UndoRemove = "Remove Tag";
        private const string UndoMove = "Move Tag";
        private const string UndoRename = "Rename Tag";
        private const string UndoCompact = "Compact Tags Source";
        private const string UndoRepair = "Repair Tags Source";
        private const string DragDataKey = "FrozenBox.TagIds";

        [SerializeField] private StyleSheet? _styleSheet;

        private TagsTreeController _controller = null!;
        private Label _summary = null!;
        private Label _status = null!;
        private HelpBox _dataIssues = null!;
        private Button _repairButton = null!;
        private HelpBox _nameIssues = null!;
        private Button _addButton = null!;
        private VisualElement _retiredRow = null!;
        private PopupField<int> _retiredPopup = null!;

        private TagsSource Source => (TagsSource)target;

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            root.AddToClassList("tags-source");
            if (_styleSheet != null) root.styleSheets.Add(_styleSheet);

            _summary = new Label();
            _summary.AddToClassList("tags-source__summary");
            root.Add(_summary);

            _dataIssues = new HelpBox(string.Empty, HelpBoxMessageType.Error);
            _repairButton = new Button(Repair) { text = "Repair" };
            _dataIssues.Add(_repairButton);
            root.Add(_dataIssues);

            _nameIssues = new HelpBox(string.Empty, HelpBoxMessageType.Warning);
            _nameIssues.Add(new Button(FixNames) { text = "Fix Names" });
            root.Add(_nameIssues);

            TagsSourceImportProcessor.EnsureSourceId(Source);

            var treeView = new TreeView
            {
                reorderable = true,
                selectionType = SelectionType.Multiple,
                virtualizationMethod = CollectionVirtualizationMethod.FixedHeight,
                fixedItemHeight = 22,
            };
            treeView.AddToClassList("tags-source__tree");
            _controller = new TagsTreeController(serializedObject, treeView);
            treeView.makeItem = MakeItem;
            treeView.bindItem = BindItem;
            treeView.setupDragAndDrop += SetupDrag;
            treeView.dragAndDropUpdate += UpdateDrop;
            treeView.handleDrop += HandleDrop;
            root.Add(treeView);

            _status = new Label();
            _status.AddToClassList("tags-source__status");
            root.Add(_status);

            var buttons = new VisualElement();
            buttons.AddToClassList("tags-source__buttons");
            _addButton = new Button(() => AddTag(default)) { text = "Add Tag" };
            buttons.Add(_addButton);
            buttons.Add(new Button(Compact) { text = "Compact..." });
            root.Add(buttons);

            _retiredRow = new VisualElement();
            _retiredRow.AddToClassList("tags-source__buttons");
            _retiredPopup = new PopupField<int>("Retired Index", new List<int> { 0 }, 0);
            _retiredPopup.AddToClassList("tags-source__retired");
            _retiredRow.Add(_retiredPopup);
            _retiredRow.Add(new Button(ReuseRetired) { text = "Add Tag With This Index" });
            root.Add(_retiredRow);

            // The code generation block is docked to the bottom of the Inspector window.
            root.Add(new VisualElement { style = { flexGrow = 1, minHeight = 10 } });
            root.Add(CreateCodeGenSection());
            InspectorBottomDock.Apply(root);

            Undo.undoRedoEvent += OnUndoRedo;
            root.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                Undo.undoRedoEvent -= OnUndoRedo;
                _controller.SaveExpanded();
            });

            Refresh();
            return root;
        }

        private void OnUndoRedo(in UndoRedoInfo info)
        {
            if (target != null) Refresh();
        }

        private void Refresh()
        {
            _controller.Rebuild();
            var source = Source;

            var id = source.SourceId.IsValid ? source.SourceId.ToString() : "not assigned (repair the data first)";
            _summary.text = $"Source ID {id}    Tags {source.Count} / {TagsSource.Capacity}    " +
                            $"Free {source.FreeCount}    Retired {source.RetiredCount}";
            _addButton.SetEnabled(source.CanAddTag);

            var dataIssues = source.DataIssues;
            _dataIssues.text = Summarize(dataIssues, "Data problems (usually after a merge or an old asset format). " +
                                                     "Repair assigns missing GUIDs and indices and moves orphans to the root.");
            _dataIssues.style.display = dataIssues.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            var nameIssues = source.Validate().Except(dataIssues).ToList();
            _nameIssues.text = Summarize(nameIssues, "Name problems. Fix Names makes every name a valid, unique C# identifier.");
            _nameIssues.style.display = nameIssues.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            var retired = source._retiredIndices;
            _retiredRow.style.display = retired.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (retired.Count > 0)
            {
                _retiredPopup.choices = new List<int>(retired);
                if (!retired.Contains(_retiredPopup.value)) _retiredPopup.SetValueWithoutNotify(retired[0]);
            }

            RefreshCodeGenStatus();
        }

        private Label _codeGenStatus = null!;
        private VisualElement _codeGenOptions = null!;

        private VisualElement CreateCodeGenSection()
        {
            var section = new VisualElement();
            section.AddToClassList("tags-source__section");

            var header = new Label("Code Generation");
            header.AddToClassList("tags-source__section-header");
            section.Add(header);

            section.Add(new PropertyField(serializedObject.FindProperty(nameof(TagsSource._generateCode)), "Generate Code"));

            // Options that only matter when code generation is on.
            _codeGenOptions = new VisualElement();
            _codeGenOptions.Add(new PropertyField(serializedObject.FindProperty(nameof(TagsSource._className)), "Class Name"));
            _codeGenOptions.Add(new PropertyField(serializedObject.FindProperty(nameof(TagsSource._namespace)), "Namespace"));
            _codeGenOptions.Add(new PropertyField(serializedObject.FindProperty(nameof(TagsSource._generateEcsComponent)), "ECS Component"));
            section.Add(_codeGenOptions);

            _codeGenStatus = new Label();
            _codeGenStatus.AddToClassList("tags-source__section-status");
            section.Add(_codeGenStatus);

            var buttons = new VisualElement();
            buttons.AddToClassList("tags-source__buttons");
            buttons.Add(new Button(() =>
            {
                serializedObject.ApplyModifiedProperties();
                AssetDatabase.SaveAssetIfDirty(Source);
                var errors = TagsCodeGenService.Regenerate(Source);
                SetStatus(errors.Count > 0 ? "Code was not generated: " + errors[0] : null);
                RefreshCodeGenStatus();
            }) { text = "Generate Now" });
            buttons.Add(new Button(() => SettingsService.OpenProjectSettings("Project/FrozenBox/TagsSystem/Code Generation"))
                { text = "Settings..." });
            section.Add(buttons);

            // A default class name the first time code generation is enabled.
            section.TrackPropertyValue(serializedObject.FindProperty(nameof(TagsSource._generateCode)), property =>
            {
                if (property.boolValue && string.IsNullOrWhiteSpace(Source._className))
                {
                    var name = serializedObject.FindProperty(nameof(TagsSource._className));
                    name.stringValue = TagNameRules.Sanitize(Source.name.Replace(" ", string.Empty), "Game") + (Source.name.EndsWith("Tags") ? "" : "Tags");
                    serializedObject.ApplyModifiedProperties();
                }
            });
            section.TrackSerializedObjectValue(serializedObject, _ => RefreshCodeGenStatus());
            section.Bind(serializedObject);
            return section;
        }

        private void RefreshCodeGenStatus()
        {
            if (_codeGenStatus == null) return;
            _codeGenOptions.SetEnabled(Source._generateCode);
            var status = TagsCodeGenService.GetStatus(Source);
            _codeGenStatus.EnableInClassList("tags-source__section-status--ok", status.State == TagsCodeGenService.State.UpToDate);
            _codeGenStatus.EnableInClassList("tags-source__section-status--warning",
                status.State is TagsCodeGenService.State.OutOfDate or TagsCodeGenService.State.Error);
            _codeGenStatus.text = status.State switch
            {
                TagsCodeGenService.State.Disabled => "Code generation is off.",
                TagsCodeGenService.State.UpToDate => $"Up to date: {status.FilePath}",
                TagsCodeGenService.State.OutOfDate => "Out of date. Save the asset or press Generate Now.",
                _ => "Cannot generate: " + string.Join("; ", status.Errors.Take(3)),
            };
        }

        private const int MaxListedIssues = 6;

        private static string Summarize(IReadOnlyList<string> issues, string header)
        {
            var lines = issues.Distinct().Take(MaxListedIssues).ToList();
            var text = $"{header}\n\n{string.Join("\n", lines)}";
            if (issues.Count > lines.Count) text += $"\n... and {issues.Count - lines.Count} more.";
            return text;
        }

        private void FixNames()
        {
            var renamed = 0;
            Modify(UndoRename, () => renamed = Source.FixNames());
            SetStatus($"Renamed {renamed} tag(s).");
        }

        private void Modify(string undoName, System.Action action)
        {
            Undo.RecordObject(Source, undoName);
            action();
            EditorUtility.SetDirty(Source);
            Refresh();
        }

        private void SetStatus(string? message) => _status.text = message ?? string.Empty;

        private VisualElement MakeItem()
        {
            var row = new VisualElement();
            row.AddToClassList("tag-row");

            var index = new Label();
            index.AddToClassList("tag-row__index");
            row.Add(index);

            var nameField = new TextField { isDelayed = true };
            nameField.AddToClassList("tag-row__name");
            nameField.RegisterValueChangedCallback(evt =>
            {
                if (nameField.userData is not TagNode node) return;
                // Refresh rebinds every row, so a rejected name is replaced by the stored one.
                string? error = null;
                Modify(UndoRename, () => error = Source.TryRename(node.Guid, evt.newValue));
                SetStatus(error != null ? $"Cannot rename '{node.Name}' to '{evt.newValue}': {error}" : null);
            });
            row.Add(nameField);

            row.Add(new Button(() =>
            {
                if (nameField.userData is TagNode node) AddTag(node.Guid);
            }) { text = "+", tooltip = "Add a child tag" });

            row.Add(new Button(() =>
            {
                if (nameField.userData is TagNode node) RemoveTag(node);
            }) { text = "×", tooltip = "Delete this tag and its children" });

            return row;
        }

        private void BindItem(VisualElement element, int index)
        {
            var node = _controller.treeView.GetItemDataForIndex<TagNode>(index);
            element.Q<Label>(className: "tag-row__index").text = node.Index.ToString();
            var nameField = element.Q<TextField>();
            nameField.userData = node;
            nameField.SetValueWithoutNotify(node.Name);
            var error = TagNameRules.Validate(node.Name);
            nameField.EnableInClassList("tag-row__name--invalid", error != null);
            nameField.tooltip = error ?? string.Empty;
        }

        private void AddTag(TagGuid parent)
        {
            if (!Source.CanAddTag)
            {
                SetStatus("No free indices left. Reuse a retired index or compact the source.");
                return;
            }

            Modify(UndoAdd, () => _controller.pendingFocus = Source.AddTag(parent).Guid);
            SetStatus(null);
        }

        private void RemoveTag(TagNode node)
        {
            var descendants = Source.TryGetTag(node.Guid, out var tag) ? tag.Subtree.Count - 1 : 0;
            if (descendants > 0 && !EditorUtility.DisplayDialog("Delete Tag",
                    $"Delete '{node.Name}' and its {descendants} descendant tag(s)?\n\n" +
                    "Their indices become retired and are not reused automatically.", "Delete", "Cancel"))
                return;

            Modify(UndoRemove, () => Source.RemoveTag(node.Guid));
            SetStatus(null);
        }

        private void Compact()
        {
            if (!EditorUtility.DisplayDialog("Compact Tags Source",
                    "Renumber all tags to remove gaps left by deleted tags?\n\n" +
                    "Generated code must be regenerated, baked subscenes rebaked, and builds made before " +
                    "this change become network-incompatible.", "Compact", "Cancel"))
                return;

            Modify(UndoCompact, Source.Compact);
            SetStatus("Source compacted.");
        }

        private void ReuseRetired()
        {
            var index = _retiredPopup.value;
            if (!Source._retiredIndices.Contains(index)) return;
            if (!EditorUtility.DisplayDialog("Reuse Retired Index",
                    $"Give index {index} to a new tag?\n\nBaked data, saved games and peers that still " +
                    "contain the deleted tag will read it as the new one.", "Reuse", "Cancel"))
                return;

            Modify(UndoAdd, () => _controller.pendingFocus = Source.AddTagReusingIndex(index).Guid);
            SetStatus(null);
        }

        private void Repair()
        {
            if (!EditorUtility.DisplayDialog("Repair Tags Source",
                    "Assign new GUIDs and indices where they are missing or duplicated and move orphan tags to the root?\n\n" +
                    "Data this version cannot read (for example an older asset format) is dropped when the asset is " +
                    "saved. Make a copy or commit the asset first if you may need it.", "Repair", "Cancel"))
                return;

            var fixes = 0;
            Modify(UndoRepair, () => fixes = Source.RepairData());
            TagsSourceImportProcessor.EnsureSourceId(Source);
            SetStatus($"Repaired {fixes} problem(s).");
        }

        /// <summary>Item ids are tag indices of one source, so the payload remembers which source they belong to.</summary>
        private sealed class DragPayload
        {
            public readonly TagsSource Source;
            public readonly List<int> Ids;

            public DragPayload(TagsSource source, List<int> ids)
            {
                Source = source;
                Ids = ids;
            }
        }

        private StartDragArgs SetupDrag(SetupDragAndDropArgs args)
        {
            var dragArgs = new StartDragArgs(args.startDragArgs.title, DragVisualMode.Move);
            dragArgs.SetGenericData(DragDataKey, new DragPayload(Source, args.selectedIds.ToList()));
            return dragArgs;
        }

        private List<int>? OwnDraggedIds(HandleDragAndDropArgs args)
            => args.dragAndDropData.GetGenericData(DragDataKey) is DragPayload payload && payload.Source == Source
                                                                                 && payload.Ids.Count > 0
                ? payload.Ids
                : null;

        private DragVisualMode UpdateDrop(HandleDragAndDropArgs args)
            => OwnDraggedIds(args) != null ? DragVisualMode.Move : DragVisualMode.Rejected;

        private DragVisualMode HandleDrop(HandleDragAndDropArgs args)
        {
            // Tags dragged from another source's inspector are rejected: their ids mean other tags here.
            if (OwnDraggedIds(args) is not { } draggedIds) return DragVisualMode.Rejected;

            var model = Source.Model;
            var parentId = args.parentId;
            var newParent = parentId >= 0 && model.NodeByIndex[parentId] != null ? model.NodeByIndex[parentId]!.Guid : default;

            // Insert before the first non-dragged sibling at the drop position; append when there is none.
            var siblings = parentId >= 0 ? model.ChildrenByIndex[parentId] ?? new List<int>() : model.Roots;
            var insertBefore = default(TagGuid);
            if (args.childIndex >= 0)
            {
                for (var i = args.childIndex; i < siblings.Count; i++)
                {
                    if (draggedIds.Contains(siblings[i])) continue;
                    insertBefore = model.NodeByIndex[siblings[i]]!.Guid;
                    break;
                }
            }

            // Move in tree order so that the dragged tags keep their relative order.
            var dragged = Source.AllTags.Where(tag => draggedIds.Contains(tag.Index))
                .Select(tag => model.NodeByIndex[tag.Index]!).ToList();
            var errors = new List<string>();
            Modify(UndoMove, () =>
            {
                foreach (var node in dragged)
                {
                    var error = Source.TryMove(node.Guid, newParent, insertBefore);
                    if (error != null) errors.Add($"'{node.Name}': {error}");
                }
            });
            SetStatus(errors.Count > 0 ? "Cannot move " + string.Join("; ", errors) : null);
            return DragVisualMode.Move;
        }
    }
}
