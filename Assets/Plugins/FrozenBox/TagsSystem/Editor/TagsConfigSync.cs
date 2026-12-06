using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FrozenBox.TagsSystem.Editor
{
    /// <summary>
    /// Keeps <see cref="TagsConfig"/> listing every tags source of the project (sorted by path) and reports
    /// sources that share an id. Runs after sources are imported or assets are deleted.
    /// </summary>
    internal static class TagsConfigSync
    {
        // Editor-only debounce flag; a domain reload resets it, Play Mode does not use it.
        private static bool _scheduled;

        public static void Schedule()
        {
            if (_scheduled) return;
            _scheduled = true;
            EditorApplication.delayCall += () =>
            {
                _scheduled = false;
                Sync();
            };
        }

        [MenuItem("Tools/FrozenBox/Tags/Update Tags Config")]
        public static void Sync()
        {
            var sources = AssetDatabase.FindAssets("t:" + nameof(TagsSource))
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path)
                .Select(AssetDatabase.LoadAssetAtPath<TagsSource>)
                .Where(source => source != null).ToArray();

            foreach (var group in sources.Where(source => source.SourceId.IsValid).GroupBy(source => source.SourceId).Where(group => group.Count() > 1))
            {
                Debug.LogError($"Tags sources share the id {group.Key}: " +
                               string.Join(", ", group.Select(AssetDatabase.GetAssetPath)) +
                               ". Network and generated code cannot tell them apart; duplicate the asset again or recreate one of them.",
                    group.First());
            }

            var config = TagsConfig.Active;
            if (config == null || config._sources.SequenceEqual(sources)) return;
            // Derived data: no Undo step, so Ctrl+Z after saving a source reverts the user's own edit.
            config._sources = sources;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
        }
    }
}
