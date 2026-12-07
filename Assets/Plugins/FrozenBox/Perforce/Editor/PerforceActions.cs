using System.Globalization;
using System.IO;
using UnityEditor;

namespace FrozenBox.Perforce.Editor
{
    /// <summary>Menu items and P4V shortcuts. P4V gets the connection from Project Settings > Version Control.</summary>
    internal static class PerforceActions
    {
        private const string MenuRoot = "Tools/FrozenBox/Perforce/";
        private const string AssetsMenuRoot = "Assets/P4V/";
        private const string VersionControlSettingsPath = "Project/Version Control";
        private const string DialogTitle = "Perforce";

        [MenuItem(MenuRoot + "Open P4V", priority = 0)]
        public static void OpenP4V() => OpenP4V(null);

        [MenuItem(MenuRoot + "Get Latest...", priority = 1)]
        private static void GetLatest() => PerforceGetLatest.Run();

        [MenuItem(MenuRoot + "Check for Incoming Changes", priority = 2)]
        private static void CheckNow() => PerforceStatus.CheckNow();

        [MenuItem(MenuRoot + "Perforce Window", priority = 3)]
        private static void OpenWindow() => PerforceWindow.Open();

        [MenuItem(MenuRoot + "Version Control Settings...", priority = 20)]
        public static void OpenVersionControlSettings() => SettingsService.OpenProjectSettings(VersionControlSettingsPath);

        [MenuItem(AssetsMenuRoot + "Show in P4V", priority = 2000)]
        private static void ShowSelectionInP4V() => OpenP4V(SelectedAssetFullPath());

        [MenuItem(AssetsMenuRoot + "History", priority = 2001)]
        private static void ShowSelectionHistory() => ShowHistory(SelectedAssetFullPath());

        [MenuItem(AssetsMenuRoot + "Timelapse View", priority = 2002)]
        private static void ShowSelectionTimelapse() => ShowTimelapse(SelectedAssetFullPath());

        [MenuItem(AssetsMenuRoot + "Show in P4V", true)]
        [MenuItem(AssetsMenuRoot + "History", true)]
        [MenuItem(AssetsMenuRoot + "Timelapse View", true)]
        private static bool HasSelectedAsset() => SelectedAssetFullPath() != null;

        public static void OpenP4V(string? selectPath)
        {
            if (TryGetConnection(out var connection))
                P4Client.LaunchP4V(connection, selectPath);
        }

        public static void OpenChange(int change)
        {
            if (TryGetConnection(out var connection))
                P4Client.LaunchP4Vc(connection, "change", change.ToString(CultureInfo.InvariantCulture));
        }

        public static void OpenPendingChanges()
        {
            if (TryGetConnection(out var connection))
                P4Client.LaunchP4Vc(connection, "pendingchanges");
        }

        public static void ShowHistory(string? fullPath)
        {
            if (fullPath != null && TryGetConnection(out var connection))
                P4Client.LaunchP4Vc(connection, "history", fullPath);
        }

        public static void ShowTimelapse(string? fullPath)
        {
            if (fullPath != null && TryGetConnection(out var connection))
                P4Client.LaunchP4Vc(connection, "timelapse", fullPath);
        }

        public static void ShowSetupProblem(string problem)
        {
            if (EditorUtility.DisplayDialog(DialogTitle, problem, "Open Version Control Settings", "Cancel"))
                OpenVersionControlSettings();
        }

        /// <summary>Full local path of the asset selected in the Project window, or null.</summary>
        public static string? SelectedAssetFullPath()
        {
            var assetPath = AssetDatabase.GetAssetPath(Selection.activeObject);
            return string.IsNullOrEmpty(assetPath) ? null : Path.GetFullPath(assetPath);
        }

        private static bool TryGetConnection(out P4Connection connection)
        {
            if (P4Client.TryGetConnection(out connection, out var problem))
                return true;
            ShowSetupProblem(problem);
            return false;
        }
    }
}
