namespace FrozenBox.SaveSystem
{
    /// <summary>Who a storage belongs to.</summary>
    public enum StorageScope
    {
        /// <summary>This device, shared by every user of it.</summary>
        Platform,

        /// <summary>The signed-in user (Steam account, or the offline profile without Steam).</summary>
        User
    }

    /// <summary>How a user storage lives. Platform storages are always <see cref="Local"/>.</summary>
    public enum StorageKind
    {
        /// <summary>Kept on this device only.</summary>
        Local,

        /// <summary>Kept on this device until cleared explicitly or its lifetime runs out; never uploaded.</summary>
        Temporary,

        /// <summary>Kept on this device and synchronised with the cloud of the active platform profile.</summary>
        Cloud
    }
}
