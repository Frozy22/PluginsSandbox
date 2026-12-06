using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FrozenBox.TagsSystem.Editor
{
    /// <summary>Writes generated tag code into one generated assembly and keeps it in sync with the sources.</summary>
    internal static class TagsCodeGenService
    {
        public enum State
        {
            Disabled,
            UpToDate,
            OutOfDate,
            Error,
        }

        public readonly struct Status
        {
            public readonly State State;
            public readonly IReadOnlyList<string> Errors;
            public readonly string? FilePath;

            public Status(State state, IReadOnlyList<string>? errors = null, string? filePath = null)
            {
                State = state;
                Errors = errors ?? System.Array.Empty<string>();
                FilePath = filePath;
            }
        }

        private static string Folder => TagsCodeGenSettings.instance.OutputFolder;
        private static string AsmdefPath => $"{Folder}/{TagsCodeGenSettings.instance.AssemblyName}.asmdef";
        private static string FilePathFor(string className) => $"{Folder}/{className}.g.cs";

        public static Status GetStatus(TagsSource source)
        {
            if (!source._generateCode) return new Status(State.Disabled);
            var result = Generate(source, out var guid);
            if (!result.Success) return new Status(State.Error, result.Errors);

            var path = FilePathFor(result.ClassName);
            var upToDate = File.Exists(path) && Normalize(File.ReadAllText(path)) == result.Code
                                             && FindFiles(guid).All(file => file == path)
                                             && File.Exists(AsmdefPath) && Normalize(File.ReadAllText(AsmdefPath)) == BuildAsmdef();
            return new Status(upToDate ? State.UpToDate : State.OutOfDate, filePath: path);
        }

        /// <summary>Writes the file when its content changed. Returns errors that prevented generation.</summary>
        public static IReadOnlyList<string> Regenerate(TagsSource source, bool refresh = true)
        {
            if (!source._generateCode)
            {
                RemoveGenerated(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source)), refresh);
                return System.Array.Empty<string>();
            }

            var result = Generate(source, out var guid);
            if (!result.Success)
            {
                Debug.LogError($"Tag code for '{AssetDatabase.GetAssetPath(source)}' was not generated:\n" +
                               string.Join("\n", result.Errors), source);
                return result.Errors;
            }

            Directory.CreateDirectory(Folder);
            var changed = WriteIfChanged(AsmdefPath, BuildAsmdef());
            changed |= DeleteStaleAsmdefs();
            var path = FilePathFor(result.ClassName);
            changed |= WriteIfChanged(path, result.Code!);

            // A renamed class leaves its previous file behind: delete files of this source with another name.
            foreach (var stale in FindFiles(guid).Where(file => file != path))
                changed |= AssetDatabase.DeleteAsset(stale);

            if (changed && refresh) AssetDatabase.Refresh();
            return System.Array.Empty<string>();
        }

        [MenuItem("Tools/FrozenBox/Tags/Regenerate All Code")]
        public static void RegenerateAll()
        {
            var sources = FindSources().ToList();
            var errors = 0;
            foreach (var source in sources) errors += Regenerate(source, refresh: false).Count > 0 ? 1 : 0;

            // Files whose source was deleted or no longer generates code.
            RemoveOrphans(refresh: false);
            AssetDatabase.Refresh();
            Debug.Log(errors == 0
                ? "Tag code is up to date."
                : $"Tag code generation failed for {errors} source(s); see the errors above.");
        }

        /// <summary>Sources whose generated code does not match the asset; used by the build check.</summary>
        public static List<(TagsSource source, Status status)> FindProblems()
            => FindSources().Select(source => (source, status: GetStatus(source)))
                .Where(pair => pair.status.State is State.OutOfDate or State.Error).ToList();

        /// <summary>Generated files whose source was deleted or no longer generates code.</summary>
        public static List<string> FindOrphanFiles()
        {
            var generating = new HashSet<string>(FindSources().Where(source => source._generateCode)
                .Select(source => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source))));
            return ReadGeneratedFiles().Where(pair => !generating.Contains(pair.guid)).Select(pair => pair.file).ToList();
        }

        /// <summary>Deletes orphan generated files. Called after assets are deleted and by Regenerate All.</summary>
        public static void RemoveOrphans(bool refresh = true)
        {
            var removed = false;
            foreach (var file in FindOrphanFiles()) removed |= AssetDatabase.DeleteAsset(file);
            if (removed && refresh) AssetDatabase.Refresh();
        }

        public static void ScheduleRemoveOrphans() => EditorApplication.delayCall += () => RemoveOrphans();

        public static void ScheduleRegenerate(IEnumerable<string> sourcePaths)
        {
            var paths = sourcePaths.ToList();
            if (paths.Count == 0) return;
            // Writing scripts during an import is not allowed; do it after the import finishes.
            EditorApplication.delayCall += () =>
            {
                var changed = false;
                foreach (var path in paths)
                {
                    var source = AssetDatabase.LoadAssetAtPath<TagsSource>(path);
                    if (source == null) continue;
                    // Disabled sources still pass through Regenerate so their old files are removed;
                    // sources with errors log them on every save.
                    if (GetStatus(source).State == State.UpToDate) continue;
                    Regenerate(source, refresh: false);
                    changed = true;
                }

                if (changed) AssetDatabase.Refresh();
            };
        }

        /// <remarks>
        /// Netcode for Entities needs Collections, Burst, Mathematics and Transport in an assembly with [GhostField]
        /// types. Without Mathematics and Transport the assembly still compiles, but Burst silently falls back to
        /// managed code for every job that uses the generated types. Missing packages are ignored by Unity.
        /// </remarks>
        internal static string BuildAsmdef()
        {
            var name = TagsCodeGenSettings.instance.AssemblyName;
            return "{\n" +
                   $"    \"name\": \"{name}\",\n" +
                   "    \"rootNamespace\": \"\",\n" +
                   "    \"references\": [\n" +
                   "        \"FrozenBox.TagsSystem\",\n" +
                   "        \"Unity.Entities\",\n" +
                   "        \"Unity.Entities.Hybrid\",\n" +
                   "        \"Unity.NetCode\",\n" +
                   "        \"Unity.Burst\",\n" +
                   "        \"Unity.Collections\",\n" +
                   "        \"Unity.Mathematics\",\n" +
                   "        \"Unity.Transport\"\n" +
                   "    ],\n" +
                   "    \"autoReferenced\": true,\n" +
                   "    \"versionDefines\": [\n" +
                   "        { \"name\": \"com.unity.entities\", \"expression\": \"\", \"define\": \"HAS_ENTITIES\" },\n" +
                   "        { \"name\": \"com.unity.netcode\", \"expression\": \"\", \"define\": \"HAS_NETCODE_ENTITIES\" }\n" +
                   "    ]\n" +
                   "}\n";
        }

        private static TagsCodeGenerator.Result Generate(TagsSource source, out string guid)
        {
            var path = AssetDatabase.GetAssetPath(source);
            guid = AssetDatabase.AssetPathToGUID(path);
            var others = FindSources().Where(other => other != source && other._generateCode)
                .Select(other => other._className.Trim());
            return TagsCodeGenerator.Generate(source, guid, path, others);
        }

        private static void RemoveGenerated(string guid, bool refresh)
        {
            var removed = false;
            foreach (var file in FindFiles(guid)) removed |= AssetDatabase.DeleteAsset(file);
            if (removed && refresh) AssetDatabase.Refresh();
        }

        private static IEnumerable<TagsSource> FindSources()
            => AssetDatabase.FindAssets("t:" + nameof(TagsSource))
                .Select(guid => AssetDatabase.LoadAssetAtPath<TagsSource>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(source => source != null);

        private static IEnumerable<string> FindFiles(string guid)
            => ReadGeneratedFiles().Where(pair => pair.guid == guid).Select(pair => pair.file);

        private static IEnumerable<(string file, string guid)> ReadGeneratedFiles()
        {
            if (!Directory.Exists(Folder)) yield break;
            foreach (var file in Directory.GetFiles(Folder, "*.g.cs"))
            {
                var lines = File.ReadLines(file).Take(4).ToList();
                if (lines.Count == 0 || !lines[0].StartsWith(TagsCodeGenerator.HeaderMarker)) continue;
                var guidLine = lines.FirstOrDefault(line => line.StartsWith(TagsCodeGenerator.SourceGuidPrefix));
                if (guidLine == null) continue;
                yield return (file.Replace('\\', '/'), guidLine.Substring(TagsCodeGenerator.SourceGuidPrefix.Length).Trim());
            }
        }

        /// <summary>After a rename of the generated assembly, its previous asmdef (recognised by its content) is removed.</summary>
        private static bool DeleteStaleAsmdefs()
        {
            var deleted = false;
            foreach (var file in Directory.GetFiles(Folder, "*.asmdef").Select(file => file.Replace('\\', '/')))
            {
                if (file == AsmdefPath) continue;
                var text = File.ReadAllText(file);
                if (text.Contains("\"FrozenBox.TagsSystem\"") && text.Contains("\"HAS_ENTITIES\"")) deleted |= AssetDatabase.DeleteAsset(file);
            }

            return deleted;
        }

        private static bool WriteIfChanged(string path, string content)
        {
            if (File.Exists(path) && Normalize(File.ReadAllText(path)) == Normalize(content)) return false;
            File.WriteAllText(path, content);
            return true;
        }

        private static string Normalize(string text) => text.Replace("\r\n", "\n");
    }

    /// <summary>Fails the build when generated tag code is missing or out of date.</summary>
    internal sealed class TagsCodeGenBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var problems = TagsCodeGenService.FindProblems();
            var orphans = TagsCodeGenService.FindOrphanFiles();
            if (problems.Count == 0 && orphans.Count == 0) return;
            var lines = problems.Select(pair => $"{AssetDatabase.GetAssetPath(pair.source)}: {pair.status.State}" +
                                                (pair.status.Errors.Count > 0 ? " - " + pair.status.Errors[0] : string.Empty))
                .Concat(orphans.Select(file => $"{file}: its tags source was deleted or no longer generates code"));
            throw new BuildFailedException("Generated tag code is out of date. Run Tools/FrozenBox/Tags/Regenerate All Code.\n" +
                                           string.Join("\n", lines));
        }
    }
}
