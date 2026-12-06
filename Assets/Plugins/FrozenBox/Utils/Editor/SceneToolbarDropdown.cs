using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Toolbars;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FrozenBox.Utils.Editor
{
    [InitializeOnLoad]
    internal static class SceneToolbarDropdown
    {
        private const string ToolbarPath = "FrozenBox/Scenes";

        static SceneToolbarDropdown()
        {
            EditorSceneManager.activeSceneChangedInEditMode += (_, _) => Refresh();
            EditorSceneManager.sceneOpened += (_, _) => Refresh();
            EditorSceneManager.sceneClosed += _ => Refresh();
            EditorSceneManager.sceneSaved += _ => Refresh();
            EditorSceneManager.newSceneCreated += (_, _, _) => Refresh();
            EditorApplication.playModeStateChanged += _ => Refresh();
            EditorApplication.delayCall += Refresh;
        }

        [MainToolbarElement(ToolbarPath, defaultDockPosition = MainToolbarDockPosition.Middle,
            defaultDockIndex = 0)]
        public static MainToolbarElement CreateDropdown()
        {
            var scene = SceneManager.GetActiveScene();
            var label = string.IsNullOrEmpty(scene.name) ? "Untitled" : scene.name;
            var tooltip = "Open a project scene";
            if (!string.IsNullOrEmpty(scene.path))
                tooltip += "\n" + scene.path;

            var content = new MainToolbarContent(label,
                EditorGUIUtility.IconContent("SceneAsset Icon").image as Texture2D, tooltip);
            return new MainToolbarDropdown(content, ShowScenes)
            {
                enabled = !EditorApplication.isPlayingOrWillChangePlaymode
            };
        }

        private static void Refresh()
        {
            MainToolbar.Refresh(ToolbarPath);
        }

        private static void ShowScenes(Rect buttonRect)
        {
            if (!CanOpenScene())
                return;

            // Query on every click so added, renamed and deleted scenes are reflected immediately.
            var paths = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                .OrderBy(path => Path.GetFileNameWithoutExtension(path), StringComparer.OrdinalIgnoreCase)
                .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var duplicateNames = paths.GroupBy(Path.GetFileNameWithoutExtension,
                    StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var menu = new GenericMenu();
            foreach (var path in paths)
            {
                var name = Path.GetFileNameWithoutExtension(path);
                // GenericMenu treats slashes as submenus; use a readable flat path for duplicates.
                var label = duplicateNames.Contains(name)
                    ? name + " (" + Path.GetDirectoryName(path)?.Replace('\\', '/').Replace("/", " › ") + ")"
                    : name;
                var active = SceneManager.GetActiveScene().path == path;
                menu.AddItem(new GUIContent(label), active, () => OpenScene(path));
            }

            if (paths.Length == 0)
                menu.AddDisabledItem(new GUIContent("No scenes in Assets"));

            menu.DropDown(buttonRect);
        }

        private static bool CanOpenScene()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode
                   && !EditorApplication.isCompiling && !EditorApplication.isUpdating;
        }

        private static void OpenScene(string path)
        {
            if (!CanOpenScene() || SceneManager.GetActiveScene().path == path)
                return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }
    }
}