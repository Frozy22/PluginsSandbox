using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace FrozenBox.SaveSystem
{
    /// <summary>A cloud storage whose local and cloud copies both changed since the last sync.</summary>
    public sealed class StorageConflict
    {
        public StorageConflict(StorageAsset asset, long localTimestamp, long cloudTimestamp)
        {
            Asset = asset;
            LocalTimestamp = localTimestamp;
            CloudTimestamp = cloudTimestamp;
        }

        public StorageAsset Asset { get; }

        /// <summary>UTC Unix seconds of the last save of each copy, for showing to the player.</summary>
        public long LocalTimestamp { get; }

        public long CloudTimestamp { get; }
    }

    /// <summary>
    /// Asks the player which copy to keep. One answer applies to every conflict of the launch. Without a
    /// registered resolver, in batch mode and in automated Multiplayer Play Mode runs the local copy is kept.
    /// </summary>
    public interface IStorageConflictResolver
    {
        UniTask<StorageConflictChoice> ResolveAsync(IReadOnlyList<StorageConflict> conflicts,
            CancellationToken cancellationToken);
    }
}
