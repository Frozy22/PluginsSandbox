using System;
using System.IO;
#if HAS_MULTIPLAYER_PLAYMODE
using Unity.Multiplayer.PlayMode;
#endif
using UnityEngine;

namespace FrozenBox.SaveSystem
{
    /// <summary>
    /// Where this process keeps its saves. Builds use <c>persistentDataPath/Save</c>; the Editor uses its own
    /// subfolder so Play Mode never touches the saves of a build, and every Multiplayer Play Mode player gets one
    /// more subfolder because all instances share <c>persistentDataPath</c>.
    /// Multiplayer Play Mode is optional: without the package there are no virtual players or scenario tags.
    /// </summary>
    internal static class SaveEnvironment
    {
#if HAS_MULTIPLAYER_PLAYMODE
        private const string AutomatedTagPrefix = "AUTO_";

        public static bool IsVirtualPlayer => Application.isEditor && !CurrentPlayer.IsMainEditor;
#else
        public static bool IsVirtualPlayer => false;
#endif

        /// <summary>No player to answer a dialog: batch mode or an automated Multiplayer Play Mode scenario.</summary>
        public static bool IsAutomatedRun
        {
            get
            {
                if (Application.isBatchMode) return true;
#if HAS_MULTIPLAYER_PLAYMODE
                foreach (var tag in CurrentPlayer.Tags)
                    if (tag.StartsWith(AutomatedTagPrefix, StringComparison.Ordinal))
                        return true;
#endif
                return false;
            }
        }

        public static string ResolveRoot()
        {
            var root = Path.Combine(Application.persistentDataPath, "Save");
            if (!Application.isEditor) return root;
            root = Path.Combine(root, "Editor");
            return IsVirtualPlayer ? Path.Combine(root, VirtualPlayerFolder()) : root;
        }

        // Virtual players get "-name <player>" on their command line and a project copy of their own.
        private static string VirtualPlayerFolder()
        {
            var arguments = Environment.GetCommandLineArgs();
            for (var index = 0; index < arguments.Length - 1; index++)
            {
                if (arguments[index] != "-name") continue;
                var name = Sanitize(arguments[index + 1]);
                if (name.Length > 0) return name;
            }

            return "Player-" + StableHash(Application.dataPath).ToString("x8");
        }

        private static string Sanitize(string value)
        {
            var characters = value.ToCharArray();
            for (var index = 0; index < characters.Length; index++)
                if (!char.IsLetterOrDigit(characters[index]) && characters[index] is not ('-' or '_'))
                    characters[index] = '_';
            return new string(characters);
        }

        private static uint StableHash(string value)
        {
            var hash = 2166136261u;
            foreach (var character in value) hash = (hash ^ character) * 16777619u;
            return hash;
        }
    }
}
