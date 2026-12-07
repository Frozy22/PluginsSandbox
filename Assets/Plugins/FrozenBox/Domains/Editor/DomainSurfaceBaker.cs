using System.IO;
using UnityEditor;
using UnityEngine;

namespace FrozenBox.Domains.Editor
{
    /// <summary>Bakes a <see cref="DomainSurface"/> into its data asset, created next to the scene when missing.</summary>
    public static class DomainSurfaceBaker
    {
        public static DomainSurfaceData Bake(DomainSurface surface)
        {
            var baked = surface.BakeData();
            var existing = surface.Data;
            if (existing != null && AssetDatabase.Contains(existing))
            {
                // Keep the asset (and its GUID) so references from other scenes or prefabs stay valid.
                baked.name = existing.name;
                EditorUtility.CopySerialized(baked, existing);
                Object.DestroyImmediate(baked);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssetIfDirty(existing);
                surface.Editor_SetData(existing);
                return existing;
            }

            var path = AssetDatabase.GenerateUniqueAssetPath(DefaultAssetPath(surface));
            AssetDatabase.CreateAsset(baked, path);
            Undo.RecordObject(surface, "Bake Domain Surface");
            surface.Editor_SetData(baked);
            EditorUtility.SetDirty(surface);
            return baked;
        }

        /// <summary><c>&lt;scene folder&gt;/&lt;scene name&gt;/&lt;object&gt;Surface.asset</c>; Assets for an unsaved scene.</summary>
        public static string DefaultAssetPath(DomainSurface surface)
        {
            var scenePath = surface.gameObject.scene.path;
            var folder = "Assets";
            if (!string.IsNullOrEmpty(scenePath))
            {
                var sceneFolder = Path.GetDirectoryName(scenePath)!.Replace('\\', '/');
                var sceneName = Path.GetFileNameWithoutExtension(scenePath);
                folder = $"{sceneFolder}/{sceneName}";
                if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(sceneFolder, sceneName);
            }

            return $"{folder}/{surface.name}Surface.asset";
        }
    }
}
