using UnityEditor;
using UnityEditor.Toolbars;

namespace FrozenBox.Perforce.Editor
{
    /// <summary>Main toolbar button with the Perforce state ("P4 ↓3"); click opens the Perforce window.</summary>
    [InitializeOnLoad]
    internal static class PerforceToolbar
    {
        private const string ElementPath = "FrozenBox/Perforce";

        static PerforceToolbar()
        {
            PerforceStatus.Changed += () => MainToolbar.Refresh(ElementPath);
        }

        [MainToolbarElement(ElementPath, defaultDockPosition = MainToolbarDockPosition.Right)]
        public static MainToolbarElement CreateElement() => new MainToolbarButton(CreateContent(), PerforceWindow.Open);

        private static MainToolbarContent CreateContent()
        {
            if (!PerforceStatus.IsEnabled)
                return new MainToolbarContent("P4", "Perforce status is available only in the main Editor.");

            var tooltip = "Perforce: " + PerforceStatus.StatusText;
            if (PerforceStatus.LastCheckLocal is { } checkedAt)
                tooltip += $"\nLast check: {checkedAt:HH:mm}";
            tooltip += "\nClick to open the Perforce window.";

            string text;
            if (PerforceGetLatest.IsSyncing || PerforceStatus.IsChecking)
                text = "P4 …";
            else if (!PerforceStatus.HasResult)
                text = "P4";
            else if (PerforceStatus.Failure != P4FailureKind.None)
                text = "P4 !";
            else if (PerforceStatus.IsBehind)
                text = PerforceStatus.Incoming.Count > 0 ? $"P4 ↓{PerforceStatus.Incoming.Count}" : "P4 ↓";
            else
                text = "P4 ✓";

            return new MainToolbarContent(text, tooltip);
        }
    }
}
