using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;

namespace FrozenBox.SaveSystem.Editor
{
    /// <summary>
    /// Stops a build whose save setup would misbehave: the platform profile selected in the save system settings
    /// must have its define set for the build and be the only profile that does, and every storage must be valid.
    /// The Editor uses the same selected profile, so it never behaves differently from the build.
    /// </summary>
    public sealed class SaveSystemBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var problems = Check(CollectDefines(report.summary.platformGroup));
            if (problems.Count > 0)
                throw new BuildFailedException("Save system setup is invalid:\n" + string.Join("\n", problems));
        }

        /// <summary>Problems of the save setup for a build with <paramref name="defines"/>; empty when it is valid.</summary>
        public static List<string> Check(ICollection<string> defines)
        {
            var problems = new List<string>();
            var settingsGuids = AssetDatabase.FindAssets("t:" + nameof(SaveSystemSettings));
            if (settingsGuids.Length != 1)
            {
                problems.Add($"Expected one {nameof(SaveSystemSettings)} asset, found {settingsGuids.Length}.");
                return problems;
            }

            var settings = AssetDatabase.LoadAssetAtPath<SaveSystemSettings>(AssetDatabase.GUIDToAssetPath(settingsGuids[0]));
            var selected = settings.Profile;
            if (selected == null)
            {
                problems.Add($"'{settings.name}' has no platform profile selected.");
            }
            else if (string.IsNullOrEmpty(selected.Define))
            {
                problems.Add($"Platform profile '{selected.name}' has no define.");
            }
            else if (!defines.Contains(selected.Define))
            {
                problems.Add($"Platform profile '{selected.name}' is selected in '{settings.name}', but its define " +
                             $"'{selected.Define}' is not set for this build. Add the define or select the profile of this platform.");
            }

            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(PlatformProfile)))
            {
                var profile = AssetDatabase.LoadAssetAtPath<PlatformProfile>(AssetDatabase.GUIDToAssetPath(guid));
                if (profile == null || profile == selected || string.IsNullOrEmpty(profile.Define)) continue;
                if (defines.Contains(profile.Define))
                    problems.Add($"Define '{profile.Define}' of platform profile '{profile.name}' is also set; only the selected profile's define may be.");
            }

            foreach (var storage in settings.Storages)
            {
                if (storage == null)
                {
                    problems.Add($"'{settings.name}' lists an empty storage.");
                    continue;
                }

                problems.AddRange(storage.Validate().Select(problem => $"{storage.name}: {problem}"));
            }

            return problems;
        }

        public static HashSet<string> CollectDefines(BuildTargetGroup group)
        {
            var defines = new HashSet<string>(StringComparer.Ordinal);
            var target = NamedBuildTarget.FromBuildTargetGroup(group);
            foreach (var define in PlayerSettings.GetScriptingDefineSymbols(target).Split(';'))
                if (define.Length > 0) defines.Add(define.Trim());

            var profile = BuildProfile.GetActiveBuildProfile();
            if (profile != null)
                foreach (var define in profile.scriptingDefines)
                    if (!string.IsNullOrEmpty(define)) defines.Add(define.Trim());
            return defines;
        }
    }
}
