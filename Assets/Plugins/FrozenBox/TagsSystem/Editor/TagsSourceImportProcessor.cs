using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FrozenBox.TagsSystem.Editor
{
    /// <summary>
    /// Keeps <see cref="TagsSource.SourceId"/> equal to the hash of the asset GUID (new, duplicated or
    /// re-GUIDed assets get a fresh id) and reports corrupt data after import, e.g. after a merge.
    /// </summary>
    internal sealed class TagsSourceImportProcessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            var sources = new System.Collections.Generic.List<string>();
            foreach (var path in imported)
            {
                if (!path.EndsWith(".asset") || AssetDatabase.GetMainAssetTypeAtPath(path) != typeof(TagsSource)) continue;
                var source = AssetDatabase.LoadAssetAtPath<TagsSource>(path);
                if (source == null) continue;

                sources.Add(path);
                EnsureSourceId(source);
                if (source.DataIssues.Count > 0)
                {
                    Debug.LogWarning($"Tags source '{path}' has {source.DataIssues.Count} data problem(s). " +
                                     $"Select it and press Repair. First: {source.DataIssues[0]}", source);
                }
            }

            // Saving a source imports it: keep its generated code in sync (written only when it changes).
            TagsCodeGenService.ScheduleRegenerate(sources);
            if (sources.Count > 0 || deleted.Length > 0 || moved.Length > 0) TagsConfigSync.Schedule();
            // A deleted source leaves its generated code behind: remove it (the code that uses it stops compiling).
            if (deleted.Any(path => path.EndsWith(".asset"))) TagsCodeGenService.ScheduleRemoveOrphans();
        }

        // Assets imported before this code existed, or whose import was skipped, are fixed once per domain load.
        [InitializeOnLoadMethod]
        private static void CheckAllSourcesOnLoad()
        {
            EditorApplication.delayCall += () =>
            {
                foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(TagsSource)))
                {
                    var source = AssetDatabase.LoadAssetAtPath<TagsSource>(AssetDatabase.GUIDToAssetPath(guid));
                    if (source != null) EnsureSourceId(source);
                }
            };
        }

        /// <summary>
        /// Sets the id from the asset GUID when it differs. Returns true when the asset was changed.
        /// Never touches an asset with data problems: saving would rewrite the file and drop data that this
        /// version cannot read (e.g. an older format). Such assets change only through an explicit Repair.
        /// </summary>
        internal static bool EnsureSourceId(TagsSource source)
        {
            var path = AssetDatabase.GetAssetPath(source);
            if (string.IsNullOrEmpty(path) || source.DataIssues.Count > 0) return false;
            var expected = TagsSourceId.FromAssetGuid(AssetDatabase.AssetPathToGUID(path));
            if (source.SourceId == expected) return false;

            source.SetSourceId(expected);
            EditorUtility.SetDirty(source);
            AssetDatabase.SaveAssetIfDirty(source);
            return true;
        }
    }
}
