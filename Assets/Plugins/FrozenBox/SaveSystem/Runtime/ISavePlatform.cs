namespace FrozenBox.SaveSystem
{
    /// <summary>
    /// What the save system needs from the platform: who the user is, a trustworthy clock and the cloud.
    /// Created once per launch by the backend of the active <see cref="PlatformProfile"/>. Main thread only.
    /// </summary>
    public interface ISavePlatform
    {
        /// <summary>Folder name of the user, e.g. "steam_7656..." or <see cref="StoragePaths.OfflineUserId"/>.</summary>
        string UserId { get; }

        /// <summary>UTC Unix seconds; the platform's server time when it has one.</summary>
        long GetTimestamp();

        /// <summary>Cloud of the user, or null when there is none this launch.</summary>
        ICloudStorage? Cloud { get; }
    }

    /// <summary>
    /// Cloud files of the user, addressed by storage id. Implementations prefix the names themselves.
    /// Calls are synchronous and on the main thread; a failure returns false or null and is logged.
    /// </summary>
    public interface ICloudStorage
    {
        /// <summary>False when the player or the platform turned the cloud off.</summary>
        bool IsEnabled { get; }

        byte[]? Read(string storageId);

        /// <summary>False when the cloud is off or has no room; the local copy then stays the only one.</summary>
        bool Write(string storageId, byte[] bytes);
    }
}
