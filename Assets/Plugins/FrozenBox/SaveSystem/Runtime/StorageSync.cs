using System;

namespace FrozenBox.SaveSystem
{
    public enum StorageSyncAction
    {
        /// <summary>Neither copy exists: defaults apply and nothing is written until the first change.</summary>
        UseDefaults,

        /// <summary>The local copy is current and the cloud already has it (or there is no cloud).</summary>
        KeepLocal,

        /// <summary>Only the local copy changed since the last sync, or the cloud has none: upload it.</summary>
        UploadLocal,

        /// <summary>Only the cloud copy changed since the last sync, or there is no local one: take it.</summary>
        TakeCloud,

        /// <summary>Both copies changed since the last sync, or they belong to different lines: ask the player.</summary>
        Conflict
    }

    public enum StorageConflictChoice
    {
        KeepLocal,
        KeepCloud
    }

    /// <summary>
    /// Compares the local and cloud copies of a storage by guid and revisions. Time never decides: clocks of
    /// different machines disagree, and two offline sessions are a conflict whatever their order.
    /// </summary>
    public static class StorageSync
    {
        public static StorageSyncAction Decide(StorageEnvelope? local, StorageEnvelope? cloud)
        {
            if (local == null) return cloud == null ? StorageSyncAction.UseDefaults : StorageSyncAction.TakeCloud;
            if (cloud == null) return StorageSyncAction.UploadLocal;
            if (local.Guid != cloud.Guid) return StorageSyncAction.Conflict;

            var localChanged = local.Revision != local.BaseRevision;
            var cloudChanged = cloud.Revision != local.BaseRevision;
            if (localChanged && cloudChanged) return StorageSyncAction.Conflict;
            if (localChanged) return StorageSyncAction.UploadLocal;
            return cloudChanged ? StorageSyncAction.TakeCloud : StorageSyncAction.KeepLocal;
        }

        /// <summary>The cloud copy taken as the new local one: both sides are now at its revision.</summary>
        public static StorageEnvelope AdoptCloud(StorageEnvelope cloud)
        {
            var adopted = cloud.Clone();
            adopted.BaseRevision = adopted.Revision;
            return adopted;
        }

        /// <summary>
        /// The local copy kept over a conflicting cloud one: it joins the cloud's line of saves, its revision moves
        /// past both and it counts the cloud copy as seen. The upload then wins, other machines take it without a
        /// conflict, and a failed upload is retried later without asking again.
        /// </summary>
        public static StorageEnvelope KeepLocalOver(StorageEnvelope local, StorageEnvelope cloud)
        {
            var kept = local.Clone();
            kept.Guid = cloud.Guid;
            kept.Revision = Math.Max(local.Revision, cloud.Revision) + 1;
            kept.BaseRevision = cloud.Revision;
            return kept;
        }
    }
}
