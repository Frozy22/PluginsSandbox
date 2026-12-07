using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FrozenBox.Perforce.Editor
{
    /// <summary>
    /// Workspace overview: status, incoming changelists with author and time, Get Latest for the whole workspace,
    /// P4V shortcuts and who else has the selected asset opened. Pending changes, revert and diff stay in
    /// Unity's own Version Control window and Assets > Version Control.
    /// </summary>
    internal sealed class PerforceWindow : EditorWindow
    {
        // Editor/Resources/PerforceWindow.uss: found wherever the module is placed in the project.
        private const string StyleSheetResource = "PerforceWindow";
        private const int RowHeight = 22;
        private const int MaxVisibleRows = 8;
        private const long TimeRefreshMs = 30_000;
        private static readonly int[] PollOptions = { 0, 1, 5, 15, 30 };

        private readonly List<P4Change> _items = new();

        private ToolbarButton _checkButton = null!;
        private ToolbarButton _getLatestButton = null!;
        private VisualElement _statusCard = null!;
        private Label _statusTitle = null!;
        private Label _statusSubtitle = null!;
        private Button _statusAction = null!;
        private Action? _statusActionCallback;
        private Label _incomingCount = null!;
        private Label _incomingEmpty = null!;
        private ListView _list = null!;
        private VisualElement _details = null!;
        private Label _detailsTitle = null!;
        private Label _detailsText = null!;
        private VisualElement _assetCard = null!;
        private Label _assetHint = null!;
        private Label _assetName = null!;
        private Label _assetPath = null!;
        private VisualElement _assetLines = null!;
        private int _assetRequest;

        [MenuItem("Window/FrozenBox/Perforce")]
        public static void Open() => GetWindow<PerforceWindow>("Perforce");

        private void CreateGUI()
        {
            minSize = new Vector2(320, 200);
            var styleSheet = Resources.Load<StyleSheet>(StyleSheetResource);
            if (styleSheet != null) rootVisualElement.styleSheets.Add(styleSheet);

            rootVisualElement.Add(CreateToolbar());

            // Content scrolls instead of shrinking when the window is short.
            var scroll = new ScrollView(ScrollViewMode.Vertical) { style = { flexGrow = 1 } };
            rootVisualElement.Add(scroll);
            var content = scroll.contentContainer;
            content.AddToClassList("p4-content");

            content.Add(CreateStatusCard());
            content.Add(CreateIncomingSection());
            content.Add(CreateAssetSection());
            foreach (var child in content.Children())
                child.style.flexShrink = 0;

            PerforceStatus.Changed += Refresh;
            rootVisualElement.schedule.Execute(UpdateStatus).Every(TimeRefreshMs);
            Refresh();
            RefreshSelectedAsset();

            if (PerforceStatus.IsEnabled && !PerforceStatus.HasResult)
                PerforceStatus.CheckNow();
        }

        private void OnDisable() => PerforceStatus.Changed -= Refresh;

        private void OnSelectionChange() => RefreshSelectedAsset();

        private VisualElement CreateToolbar()
        {
            var toolbar = new Toolbar();
            _checkButton = new ToolbarButton(PerforceStatus.CheckNow) { text = "Check Now", tooltip = "Ask the server for incoming changelists." };
            _getLatestButton = new ToolbarButton(PerforceGetLatest.Run) { text = "Get Latest...", tooltip = "Sync the whole workspace (Assets, Packages, ProjectSettings)." };
            toolbar.Add(_checkButton);
            toolbar.Add(_getLatestButton);
            toolbar.Add(new VisualElement { pickingMode = PickingMode.Ignore }.WithClass("p4-toolbar-spacer"));
            toolbar.Add(new ToolbarButton(PerforceActions.OpenP4V) { text = "Open P4V" });
            toolbar.Add(new ToolbarButton(PerforceActions.OpenPendingChanges) { text = "Pending Changes", tooltip = "Open pending changelists in P4V." });

            var settings = new ToolbarMenu { text = "Settings" };
            foreach (var minutes in PollOptions)
            {
                var label = minutes == 0 ? "Auto Check/Off" : $"Auto Check/Every {minutes} min";
                settings.menu.AppendAction(label, _ => PerforceStatus.PollMinutes = minutes,
                    _ => PerforceStatus.PollMinutes == minutes ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            }

            settings.menu.AppendAction("Warn on Play When Behind", _ => PerforceStatus.WarnOnPlay = !PerforceStatus.WarnOnPlay,
                _ => PerforceStatus.WarnOnPlay ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            settings.menu.AppendAction("Ask Before Checking Out Files Opened by Others",
                _ => PerforceStatus.WarnOnCheckout = !PerforceStatus.WarnOnCheckout,
                _ => PerforceStatus.WarnOnCheckout ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            settings.menu.AppendSeparator();
            settings.menu.AppendAction("Version Control Settings...", _ => PerforceActions.OpenVersionControlSettings());
            toolbar.Add(settings);
            return toolbar;
        }

        private VisualElement CreateStatusCard()
        {
            _statusCard = new VisualElement().WithClass("p4-card", "p4-status");
            var text = new VisualElement().WithClass("p4-status-text");
            _statusTitle = new Label().WithClass("p4-status-title");
            _statusSubtitle = new Label().WithClass("p4-muted");
            text.Add(_statusTitle);
            text.Add(_statusSubtitle);
            _statusCard.Add(text);
            _statusAction = new Button(() => _statusActionCallback?.Invoke()).WithClass("p4-status-action");
            _statusCard.Add(_statusAction);
            return _statusCard;
        }

        private VisualElement CreateIncomingSection()
        {
            var section = new VisualElement();
            var header = new VisualElement().WithClass("p4-section-header");
            header.Add(new Label("Incoming changelists").WithClass("p4-section-title"));
            _incomingCount = new Label().WithClass("p4-muted");
            header.Add(_incomingCount);
            section.Add(header);

            _incomingEmpty = new Label().WithClass("p4-empty");
            section.Add(_incomingEmpty);

            _list = new ListView(_items, RowHeight, MakeRow, BindRow) { selectionType = SelectionType.Single };
            _list.AddToClassList("p4-list");
            _list.selectionChanged += _ => UpdateDetails();
            _list.itemsChosen += chosen =>
            {
                if (chosen.FirstOrDefault() is P4Change change) PerforceActions.OpenChange(change.Number);
            };
            section.Add(_list);

            _details = new VisualElement().WithClass("p4-card");
            _detailsTitle = new Label().WithClass("p4-details-title");
            _detailsText = new Label().WithClass("p4-details-text");
            _detailsText.selection.isSelectable = true;
            _details.Add(_detailsTitle);
            _details.Add(_detailsText);
            var buttons = new VisualElement().WithClass("p4-buttons");
            buttons.Add(new Button(() =>
            {
                if (_list.selectedItem is P4Change change) PerforceActions.OpenChange(change.Number);
            }) { text = "Open in P4V" });
            _details.Add(buttons);
            section.Add(_details);
            return section;
        }

        private VisualElement CreateAssetSection()
        {
            var section = new VisualElement();
            var header = new VisualElement().WithClass("p4-section-header");
            header.Add(new Label("Selected asset").WithClass("p4-section-title"));
            section.Add(header);

            _assetHint = new Label("Select an asset in the Project window to see who has it opened.").WithClass("p4-empty");
            section.Add(_assetHint);

            _assetCard = new VisualElement().WithClass("p4-card");
            _assetName = new Label().WithClass("p4-asset-name");
            _assetPath = new Label().WithClass("p4-muted");
            _assetLines = new VisualElement();
            _assetCard.Add(_assetName);
            _assetCard.Add(_assetPath);
            _assetCard.Add(_assetLines);
            var buttons = new VisualElement().WithClass("p4-buttons");
            buttons.Add(new Button(() => PerforceActions.OpenP4V(PerforceActions.SelectedAssetFullPath())) { text = "Show in P4V" });
            buttons.Add(new Button(() => PerforceActions.ShowHistory(PerforceActions.SelectedAssetFullPath())) { text = "History" });
            buttons.Add(new Button(() => PerforceActions.ShowTimelapse(PerforceActions.SelectedAssetFullPath())) { text = "Timelapse" });
            _assetCard.Add(buttons);
            section.Add(_assetCard);
            return section;
        }

        private void Refresh()
        {
            // Called from static events; the window may already be closed.
            if (_list == null) return;

            UpdateStatus();

            var busy = PerforceStatus.IsChecking || PerforceGetLatest.IsSyncing;
            _checkButton.SetEnabled(PerforceStatus.IsEnabled && !busy);
            _getLatestButton.SetEnabled(PerforceStatus.IsEnabled && !busy);

            var selected = (_list.selectedItem as P4Change)?.Number;
            _items.Clear();
            _items.AddRange(PerforceStatus.Incoming.Reverse()); // Newest first.
            _list.RefreshItems();

            var hasItems = _items.Count > 0;
            _incomingCount.text = hasItems ? _items.Count.ToString() : string.Empty;
            _incomingEmpty.text = !PerforceStatus.HasResult ? "Not checked yet."
                : PerforceStatus.Failure != P4FailureKind.None ? "Unknown: the last check failed."
                : "None. The workspace has everything submitted to the server.";
            _incomingEmpty.Show(!hasItems);
            _list.Show(hasItems);
            _list.style.height = Mathf.Min(_items.Count, MaxVisibleRows) * RowHeight + 2;

            var index = selected == null ? -1 : _items.FindIndex(change => change.Number == selected);
            if (index >= 0) _list.SetSelectionWithoutNotify(new[] { index });
            else _list.ClearSelection();
            UpdateDetails();
        }

        private void UpdateStatus()
        {
            if (_statusCard == null) return;

            var connected = P4Client.TryGetConnection(out var connection, out var problem);
            string title;
            string state;
            string? actionText = null;
            Action? action = null;

            if (!PerforceStatus.IsEnabled)
            {
                title = "Perforce status is available only in the main Editor.";
                state = "p4-status--busy";
            }
            else if (!connected)
            {
                title = "Perforce is not configured";
                state = "p4-status--error";
                actionText = "Settings..."; action = PerforceActions.OpenVersionControlSettings;
            }
            else if (PerforceGetLatest.IsSyncing)
            {
                title = PerforceGetLatest.Progress;
                state = "p4-status--busy";
            }
            else if (PerforceStatus.IsChecking && !PerforceStatus.HasResult)
            {
                title = "Checking the server...";
                state = "p4-status--busy";
            }
            else if (!PerforceStatus.HasResult)
            {
                title = "Not checked yet";
                state = "p4-status--busy";
                actionText = "Check Now"; action = PerforceStatus.CheckNow;
            }
            else if (PerforceStatus.Failure != P4FailureKind.None)
            {
                title = PerforceStatus.FailureMessage;
                state = "p4-status--error";
                switch (PerforceStatus.Failure)
                {
                    case P4FailureKind.NotConfigured:
                        actionText = "Settings...";
                        action = PerforceActions.OpenVersionControlSettings;
                        break;
                    case P4FailureKind.NeedsLogin:
                        actionText = "Open P4V";
                        action = PerforceActions.OpenP4V;
                        break;
                    default:
                        actionText = "Retry";
                        action = PerforceStatus.CheckNow;
                        break;
                }
            }
            else if (PerforceStatus.IsBehind)
            {
                var changes = PerforceStatus.Incoming.Count;
                title = changes > 0
                    ? $"{changes} incoming changelist{(changes == 1 ? "" : "s")} · {PerforceStatus.FilesBehind} file{(PerforceStatus.FilesBehind == 1 ? "" : "s")}"
                    : $"{PerforceStatus.FilesBehind} file{(PerforceStatus.FilesBehind == 1 ? "" : "s")} to update";
                state = "p4-status--behind";
                actionText = "Get Latest..."; action = PerforceGetLatest.Run;
            }
            else
            {
                title = "Up to date";
                state = "p4-status--ok";
            }

            _statusTitle.text = title;
            var subtitle = connected ? connection.ToString() : problem;
            if (PerforceStatus.IsChecking && PerforceStatus.HasResult)
                subtitle += " · checking...";
            else if (PerforceStatus.LastCheckLocal is { } checkedAt && connected)
                subtitle += " · checked " + FormatAge(checkedAt);
            _statusSubtitle.text = subtitle;

            foreach (var name in new[] { "p4-status--ok", "p4-status--behind", "p4-status--error", "p4-status--busy" })
                _statusCard.EnableInClassList(name, name == state);

            _statusActionCallback = action;
            _statusAction.text = actionText ?? string.Empty;
            _statusAction.Show(action != null);
            _statusAction.SetEnabled(!PerforceStatus.IsChecking && !PerforceGetLatest.IsSyncing);

            // Ages in the list also go stale.
            if (_list is { } list && _items.Count > 0) list.RefreshItems();
        }

        private void UpdateDetails()
        {
            var change = _list.selectedItem as P4Change;
            _details.Show(change != null);
            if (change == null) return;

            _detailsTitle.text = $"Change {change.Number} · {change.User}@{change.Client} · {change.LocalTime:yyyy-MM-dd HH:mm}";
            _detailsText.text = change.Description.Trim();
        }

        private async void RefreshSelectedAsset()
        {
            if (_assetCard == null) return;

            var request = ++_assetRequest;
            var fullPath = PerforceActions.SelectedAssetFullPath();
            _assetHint.Show(fullPath == null);
            _assetCard.Show(fullPath != null);
            if (fullPath == null) return;

            var assetPath = AssetDatabase.GetAssetPath(Selection.activeObject);
            _assetName.text = Path.GetFileName(assetPath);
            _assetPath.text = assetPath;
            _assetLines.Clear();

            if (Directory.Exists(fullPath)) return;
            if (!P4Client.TryGetConnection(out var connection, out _)) return;

            AddAssetLine("Checking...", false);
            P4Result result;
            try
            {
                result = await Task.Run(() => P4Client.Run(connection, P4Client.DefaultTimeoutMs, new[] { "fstat", fullPath }));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return;
            }

            // A newer selection or a closed window wins.
            if (request != _assetRequest || _assetCard == null) return;
            _assetLines.Clear();
            foreach (var (text, warning) in DescribeAsset(result))
                AddAssetLine(text, warning);
        }

        private void AddAssetLine(string text, bool warning)
        {
            var line = new Label(text).WithClass("p4-line");
            line.EnableInClassList("p4-line--warning", warning);
            _assetLines.Add(line);
        }

        private static IEnumerable<(string Text, bool Warning)> DescribeAsset(P4Result result)
        {
            if (!result.Succeeded)
            {
                yield return (P4Client.Describe(result.Failure, result.FailureMessage), true);
                yield break;
            }

            var record = result.Data.FirstOrDefault();
            if (record == null)
            {
                yield return ("Not in the depot yet.", false);
                yield break;
            }

            var have = record["haveRev"];
            var head = record["headRev"];
            if (head != null)
                yield return have == head
                    ? ($"Revision #{have}, latest.", false)
                    : ($"Revision #{have ?? "none"} of #{head}: out of date.", true);

            if (record["action"] is { } action)
                yield return ($"Opened here for {action} in change {record["change"]}.", false);

            var others = PerforceCheckoutGuard.DescribeOtherHolders(record);
            yield return others.Count == 0
                ? ("Not opened in other workspaces.", false)
                : ("Opened by others: " + string.Join(", ", others), true);
        }

        private static VisualElement MakeRow()
        {
            var row = new VisualElement().WithClass("p4-row");
            row.Add(new Label { name = "number" }.WithClass("p4-row-number"));
            row.Add(new Label { name = "summary" }.WithClass("p4-row-summary"));
            row.Add(new Label { name = "meta" }.WithClass("p4-row-meta"));
            return row;
        }

        private void BindRow(VisualElement row, int index)
        {
            var change = _items[index];
            row.Q<Label>("number").text = change.Number.ToString();
            row.Q<Label>("summary").text = change.Summary;
            row.Q<Label>("meta").text = $"{change.User} · {FormatAge(change.LocalTime)}";
            row.tooltip = $"{change.LocalTime:yyyy-MM-dd HH:mm}\n\n{change.Description.Trim()}\n\nDouble-click to open in P4V.";
        }

        private static string FormatAge(DateTime localTime)
        {
            var age = DateTime.Now - localTime;
            if (age.TotalMinutes < 1) return "just now";
            if (age.TotalHours < 1) return $"{(int)age.TotalMinutes} min ago";
            if (age.TotalDays < 1) return $"{(int)age.TotalHours} h ago";
            if (age.TotalDays < 2) return "yesterday";
            if (age.TotalDays < 7) return $"{(int)age.TotalDays} days ago";
            return localTime.ToString("yyyy-MM-dd");
        }
    }

    internal static class PerforceWindowElementExtensions
    {
        public static T WithClass<T>(this T element, params string[] classes) where T : VisualElement
        {
            foreach (var name in classes) element.AddToClassList(name);
            return element;
        }

        public static void Show(this VisualElement element, bool visible) =>
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
