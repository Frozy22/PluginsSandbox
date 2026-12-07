using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.VersionControl;
using UnityEditorInternal;
using UnityEngine;

namespace FrozenBox.Perforce.Editor
{
    /// <summary>
    /// Before Unity checks out files, asks whether to continue when other workspaces already have them opened
    /// or locked (Unity only shows a remote-checkout icon). Asks only while the Editor window is active;
    /// otherwise (checkouts from tools, agents, batch mode) logs a warning and lets the checkout continue.
    /// </summary>
    [InitializeOnLoad]
    internal static class PerforceCheckoutGuard
    {
        private const int TimeoutMs = 5_000;
        private const int MaxQueriedFiles = 50;

        private static readonly Provider.PreCheckoutCallback? Previous;

        static PerforceCheckoutGuard()
        {
            if (P4Client.IsVirtualPlayer) return;
            Previous = Provider.preCheckoutCallback;
            Provider.preCheckoutCallback = OnPreCheckout;
        }

        /// <summary>
        /// "user@workspace (edit)" for every other workspace that has the file opened, with lock owners marked.
        /// Empty when nobody else has it opened.
        /// </summary>
        public static List<string> DescribeOtherHolders(P4Record record)
        {
            var locks = new HashSet<string>(record.Indexed("otherLock"));
            var actions = record.Indexed("otherAction").ToList();
            return record.Indexed("otherOpen")
                .Select((holder, index) =>
                {
                    var action = index < actions.Count ? actions[index] : "open";
                    return locks.Contains(holder) ? $"{holder} ({action}, locked)" : $"{holder} ({action})";
                })
                .ToList();
        }

        private static bool OnPreCheckout(AssetList list, ref string changesetID, ref string changesetDescription)
        {
            if (Previous != null && !Previous(list, ref changesetID, ref changesetDescription))
                return false;

            if (!PerforceStatus.WarnOnCheckout || Application.isBatchMode)
                return true;
            if (!P4Client.TryGetConnection(out var connection, out _))
                return true;

            var paths = list
                .Where(asset => !string.IsNullOrEmpty(asset.path) && !asset.isFolder)
                .Select(asset => Path.GetFullPath(asset.path))
                .Distinct()
                .Take(MaxQueriedFiles)
                .ToArray();
            if (paths.Length == 0)
                return true;

            var result = P4Client.Run(connection, TimeoutMs, new[] { "fstat" }.Concat(paths).ToArray());
            if (!result.Succeeded)
                return true;

            var report = new StringBuilder();
            foreach (var record in result.Data)
            {
                var holders = DescribeOtherHolders(record);
                if (holders.Count == 0) continue;
                report.AppendLine($"{Path.GetFileName(record["clientFile"] ?? record["depotFile"])}: {string.Join(", ", holders)}");
            }

            if (report.Length == 0)
                return true;

            if (!InternalEditorUtility.isApplicationActive)
            {
                Debug.LogWarning("[Perforce] Checking out files that other workspaces have opened:\n" + report);
                return true;
            }

            return EditorUtility.DisplayDialog("Opened by others",
                "These files are already opened in other workspaces:\n\n" + report +
                "\nCheck them out anyway? The changes will have to be merged on submit; locked or exclusive (+l) files " +
                "cannot be checked out until the owner submits or reverts them.",
                "Check Out Anyway", "Cancel");
        }
    }
}
