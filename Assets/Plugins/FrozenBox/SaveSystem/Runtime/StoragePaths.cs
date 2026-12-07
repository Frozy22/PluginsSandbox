using System.IO;

namespace FrozenBox.SaveSystem
{
    /// <summary>
    /// Layout under the save root: <c>Platform/&lt;id&gt;.json</c>, <c>Users/&lt;user&gt;/&lt;id&gt;.json</c> and
    /// <c>Users/&lt;user&gt;/Temp/&lt;id&gt;.json</c>. The root itself differs for builds, the Editor and
    /// Multiplayer Play Mode players, so they never share files.
    /// </summary>
    public static class StoragePaths
    {
        public const string OfflineUserId = "offline";
        public const string FileExtension = ".json";

        public static string GetPath(string root, StorageScope scope, StorageKind kind, string storageId, string userId)
        {
            if (scope == StorageScope.Platform) return Path.Combine(root, "Platform", storageId + FileExtension);
            return kind == StorageKind.Temporary
                ? Path.Combine(root, "Users", userId, "Temp", storageId + FileExtension)
                : Path.Combine(root, "Users", userId, storageId + FileExtension);
        }

        public static string GetPath(string root, StorageAsset asset, string userId) =>
            GetPath(root, asset.Scope, asset.Kind, asset.Id, userId);
    }
}
