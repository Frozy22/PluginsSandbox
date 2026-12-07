using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace FrozenBox.SaveSystem
{
    public enum StorageLoadStatus
    {
        /// <summary>No file yet: use defaults; the first save creates it.</summary>
        Missing,

        Loaded,

        /// <summary>The file was unreadable and moved aside; its backup was loaded.</summary>
        RestoredFromBackup,

        /// <summary>Neither the file nor its backup could be read; both were moved aside and defaults apply.</summary>
        Corrupt,

        /// <summary>Written by a newer game version: readable keys are used, nothing is written back.</summary>
        FutureVersion,

        /// <summary>A migration step failed: defaults apply and nothing is written back.</summary>
        MigrationFailed
    }

    public readonly struct StorageLoadResult
    {
        public StorageLoadResult(StorageLoadStatus status, StorageEnvelope? envelope, bool migrated, string? message)
        {
            Status = status;
            Envelope = envelope;
            Migrated = migrated;
            Message = message;
        }

        public StorageLoadStatus Status { get; }

        /// <summary>Loaded copy, already at the asset version unless the status says otherwise.</summary>
        public StorageEnvelope? Envelope { get; }

        /// <summary>Data was upgraded and should be saved, so the file is at the current version.</summary>
        public bool Migrated { get; }

        public string? Message { get; }

        /// <summary>The save system must not write this storage back.</summary>
        public bool IsReadOnly => Status is StorageLoadStatus.FutureVersion or StorageLoadStatus.MigrationFailed;
    }

    /// <summary>Reads storage files and cloud copies and brings their data to the version of the asset.</summary>
    public static class StorageLoader
    {
        public static StorageLoadResult LoadFile(string path, StorageCodec codec, int version, IReadOnlyList<StorageMigrationSet> migrations,
            JsonSerializer serializer)
        {
            var backup = StorageFiles.BackupPath(path);
            var bytes = StorageFiles.TryRead(path);
            if (bytes != null)
            {
                var decoded = codec.Decode(bytes);
                if (decoded.Status != StorageDecodeStatus.Corrupt)
                    return Upgrade(decoded, StorageLoadStatus.Loaded, version, migrations, serializer);
                var moved = StorageFiles.Quarantine(path);
                var restored = LoadBackup(backup, codec, version, migrations, serializer);
                return restored ?? new StorageLoadResult(StorageLoadStatus.Corrupt, null, false,
                    $"'{path}' is unreadable ({decoded.Error}) and was moved to '{moved}'; no usable backup.");
            }

            // A crash between keeping the backup and moving the new copy in leaves only the backup.
            return LoadBackup(backup, codec, version, migrations, serializer) ??
                   new StorageLoadResult(StorageLoadStatus.Missing, null, false, null);
        }

        /// <summary>Decodes a copy that is not a file, such as one read from the cloud.</summary>
        public static StorageLoadResult LoadBytes(byte[] bytes, StorageCodec codec, int version, IReadOnlyList<StorageMigrationSet> migrations,
            JsonSerializer serializer)
        {
            var decoded = codec.Decode(bytes);
            return decoded.Status == StorageDecodeStatus.Corrupt
                ? new StorageLoadResult(StorageLoadStatus.Corrupt, null, false, decoded.Error)
                : Upgrade(decoded, StorageLoadStatus.Loaded, version, migrations, serializer);
        }

        /// <summary>Applies the migration sets from <paramref name="fromVersion"/> up to <paramref name="toVersion"/>.</summary>
        public static void Migrate(StorageEnvelope envelope, int toVersion, IReadOnlyList<StorageMigrationSet> migrations,
            JsonSerializer serializer)
        {
            for (var current = envelope.Version; current < toVersion; current++)
            {
                foreach (var set in migrations)
                {
                    if (set.FromVersion != current) continue;
                    foreach (var step in set.Steps)
                    {
                        if (step == null) throw new InvalidOperationException($"Migration from version {current} has an empty step.");
                        step.Apply(envelope.Data, serializer);
                    }
                }
            }

            envelope.Version = toVersion;
        }

        private static StorageLoadResult? LoadBackup(string backup, StorageCodec codec, int version, IReadOnlyList<StorageMigrationSet> migrations,
            JsonSerializer serializer)
        {
            var bytes = StorageFiles.TryRead(backup);
            if (bytes == null) return null;
            var decoded = codec.Decode(bytes);
            if (decoded.Status == StorageDecodeStatus.Corrupt)
            {
                StorageFiles.Quarantine(backup);
                return null;
            }

            return Upgrade(decoded, StorageLoadStatus.RestoredFromBackup, version, migrations, serializer);
        }

        private static StorageLoadResult Upgrade(StorageDecodeResult decoded, StorageLoadStatus status, int version,
            IReadOnlyList<StorageMigrationSet> migrations, JsonSerializer serializer)
        {
            if (decoded.Status == StorageDecodeStatus.UnsupportedContainer)
                return new StorageLoadResult(StorageLoadStatus.FutureVersion, null, false, decoded.Error);

            var envelope = decoded.Envelope!;
            if (envelope.Version > version)
                return new StorageLoadResult(StorageLoadStatus.FutureVersion, envelope, false,
                    $"Data version {envelope.Version} is newer than {version}.");
            if (envelope.Version == version) return new StorageLoadResult(status, envelope, false, null);

            var upgraded = envelope.Clone();
            try
            {
                Migrate(upgraded, version, migrations, serializer);
            }
            catch (Exception exception)
            {
                return new StorageLoadResult(StorageLoadStatus.MigrationFailed, null, false,
                    $"Migration from version {envelope.Version} to {version} failed: {exception.Message}");
            }

            return new StorageLoadResult(status, upgraded, true, null);
        }
    }
}
