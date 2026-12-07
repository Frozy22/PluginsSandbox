using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FrozenBox.Perforce.Editor
{
    /// <summary>
    /// Get Latest for the whole workspace (<c>p4 sync //workspace/...</c>), including Packages and ProjectSettings.
    /// Refuses during Play Mode, compilation and import; shows a preview with files that will need resolve;
    /// saves modified scenes and assets; blocks auto refresh and assembly reload while p4 runs, then imports once.
    /// </summary>
    [InitializeOnLoad]
    internal static class PerforceGetLatest
    {
        private const string DialogTitle = "Get Latest";
        private const int PreviewTimeoutMs = 120_000;
        private const int SyncTimeoutMs = 60 * 60 * 1000;
        private const int MaxListedFiles = 12;

        private sealed class Preview
        {
            public P4Result? Failure;
            public int Files;
            public readonly List<string> Conflicts = new();
        }

        private sealed class Outcome
        {
            public P4Result Sync = null!;
            public int Updated;
            public readonly List<string> NeedResolve = new();
        }

        public static bool IsSyncing { get; private set; }
        public static string Progress { get; private set; } = string.Empty;

        static PerforceGetLatest()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change != PlayModeStateChange.ExitingEditMode || !IsSyncing) return;
                EditorApplication.isPlaying = false;
                Debug.LogWarning("[Perforce] Play Mode was cancelled: Get Latest is still running.");
            };
        }

        public static async void Run()
        {
            if (IsSyncing) return;
            if (P4Client.IsVirtualPlayer)
            {
                EditorUtility.DisplayDialog(DialogTitle, "Get Latest is available only in the main Editor.", "OK");
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog(DialogTitle, "Exit Play Mode before Get Latest.", "OK");
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorUtility.DisplayDialog(DialogTitle, "Wait until Unity finishes compiling and importing, then try again.", "OK");
                return;
            }

            if (!P4Client.TryGetConnection(out var connection, out var problem))
            {
                PerforceActions.ShowSetupProblem(problem);
                return;
            }

            var blocked = false;
            SetProgress("Preparing Get Latest...");
            try
            {
                var preview = await Task.Run(() => BuildPreview(connection));
                if (preview.Failure != null)
                {
                    EditorUtility.DisplayDialog(DialogTitle,
                        P4Client.Describe(preview.Failure.Failure, preview.Failure.FailureMessage), "OK");
                    return;
                }

                if (preview.Files == 0)
                {
                    EditorUtility.DisplayDialog(DialogTitle, "The workspace is up to date.", "OK");
                    return;
                }

                if (!EditorUtility.DisplayDialog(DialogTitle, BuildConfirmation(preview), "Get Latest", "Cancel"))
                    return;

                // The state may have changed while the dialog or the preview was open.
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                {
                    EditorUtility.DisplayDialog(DialogTitle, "Unity entered Play Mode or started compiling. Try again later.", "OK");
                    return;
                }

                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return;
                AssetDatabase.SaveAssets();

                AssetDatabase.DisallowAutoRefresh();
                EditorApplication.LockReloadAssemblies();
                blocked = true;
                SetProgress($"Get Latest: syncing {preview.Files} file(s)...");

                var outcome = await Task.Run(() => Sync(connection));
                Report(outcome);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(DialogTitle, "Get Latest failed: " + exception.Message, "OK");
            }
            finally
            {
                if (blocked)
                {
                    EditorApplication.UnlockReloadAssemblies();
                    AssetDatabase.AllowAutoRefresh();
                }

                IsSyncing = false;
                Progress = string.Empty;
                PerforceStatus.RequestCheck();
                PerforceStatus.NotifyChanged();
                if (blocked)
                    AssetDatabase.Refresh();
            }
        }

        private static void SetProgress(string text)
        {
            IsSyncing = true;
            Progress = text;
            PerforceStatus.NotifyChanged();
        }

        private static Preview BuildPreview(P4Connection connection)
        {
            var preview = new Preview();
            var files = P4Client.Run(connection, PreviewTimeoutMs, new[] { "sync", "-n", connection.WorkspaceRoot });
            if (!files.Succeeded)
            {
                preview.Failure = files;
                return preview;
            }

            preview.Files = files.Data.Count(record => record["depotFile"] != null);
            if (preview.Files == 0) return preview;

            // Files opened in any pending changelist of this workspace (including other tools and agents)
            // that have newer revisions: sync keeps the local file and schedules a resolve.
            var opened = P4Client.Run(connection, PreviewTimeoutMs, new[]
            {
                "fstat", "-Ro", "-T", "depotFile,clientFile,haveRev,headRev,change,action", connection.WorkspaceRoot,
            });
            if (!opened.Succeeded) return preview;

            foreach (var record in opened.Data)
            {
                var haveRev = record["haveRev"];
                var headRev = record["headRev"];
                if (haveRev == null || headRev == null || haveRev == headRev) continue;
                preview.Conflicts.Add($"{ToProjectPath(record["clientFile"] ?? record["depotFile"])} ({record["action"]}, change {record["change"]})");
            }

            return preview;
        }

        private static Outcome Sync(P4Connection connection)
        {
            var outcome = new Outcome { Sync = P4Client.Run(connection, SyncTimeoutMs, new[] { "sync", connection.WorkspaceRoot }) };
            outcome.Updated = outcome.Sync.Data.Count(record => record["depotFile"] != null);

            var resolve = P4Client.Run(connection, PreviewTimeoutMs, new[] { "resolve", "-n", connection.WorkspaceRoot });
            if (resolve.Succeeded)
            {
                outcome.NeedResolve.AddRange(resolve.Data
                    .Select(record => ToProjectPath(record["clientFile"] ?? record["fromFile"]))
                    .Distinct());
            }

            return outcome;
        }

        private static string BuildConfirmation(Preview preview)
        {
            var text = new StringBuilder();
            text.AppendLine($"Update {preview.Files} file(s) in the whole workspace (Assets, Packages, ProjectSettings).");
            if (preview.Conflicts.Count > 0)
            {
                text.AppendLine();
                text.AppendLine($"{preview.Conflicts.Count} opened file(s) have newer revisions. They will not be overwritten, " +
                                "but will need resolve (P4V or Assets > Version Control > Resolve Conflicts):");
                AppendList(text, preview.Conflicts);
            }

            text.AppendLine();
            text.AppendLine("Modified scenes and assets will be saved first. Unity will then import the changes and may " +
                            "recompile scripts, which interrupts other work running in this Editor (validations, tools, agents).");
            return text.ToString();
        }

        private static void Report(Outcome outcome)
        {
            var errors = outcome.Sync.Records.Where(record => record.IsError).Select(record => record.Message).ToList();
            if (outcome.Sync.Failure is P4FailureKind.TimedOut or P4FailureKind.NotStarted or P4FailureKind.NotConnected
                or P4FailureKind.NeedsLogin)
                errors.Insert(0, P4Client.Describe(outcome.Sync.Failure, outcome.Sync.FailureMessage));

            var summary = $"[Perforce] Get Latest: {outcome.Updated} file(s) updated, {outcome.NeedResolve.Count} need resolve, {errors.Count} error(s).";
            if (errors.Count > 0)
                Debug.LogWarning(summary + "\n" + string.Join("\n", errors));
            else
                Debug.Log(summary);

            if (errors.Count == 0 && outcome.NeedResolve.Count == 0) return;

            var text = new StringBuilder();
            text.AppendLine($"{outcome.Updated} file(s) updated.");
            if (outcome.NeedResolve.Count > 0)
            {
                text.AppendLine();
                text.AppendLine($"{outcome.NeedResolve.Count} file(s) need resolve:");
                AppendList(text, outcome.NeedResolve);
            }

            if (errors.Count > 0)
            {
                text.AppendLine();
                text.AppendLine($"{errors.Count} error(s), see the Console. For example:");
                AppendList(text, errors);
            }

            if (EditorUtility.DisplayDialog(DialogTitle, text.ToString(), "Open Pending Changes in P4V", "Close"))
                PerforceActions.OpenPendingChanges();
        }

        private static void AppendList(StringBuilder text, IReadOnlyList<string> items)
        {
            foreach (var item in items.Take(MaxListedFiles))
                text.AppendLine("  • " + item);
            if (items.Count > MaxListedFiles)
                text.AppendLine($"  ... and {items.Count - MaxListedFiles} more");
        }

        private static string ToProjectPath(string? path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            if (!Path.IsPathRooted(path) || path!.StartsWith("//", StringComparison.Ordinal)) return path!;
            var root = P4Client.ProjectRoot.TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            return path.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                ? path.Substring(root.Length).Replace('\\', '/')
                : path;
        }
    }
}
