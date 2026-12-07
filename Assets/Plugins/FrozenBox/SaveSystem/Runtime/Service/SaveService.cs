using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace FrozenBox.SaveSystem
{
    /// <summary>
    /// Owns the runtime data of every storage in <see cref="SaveSystemSettings"/>. Local copies are read
    /// synchronously on construction, so values are available at once; cloud storages are then synced in
    /// <see cref="StartAsync"/>, which may replace their data (each storage reports <c>Reloaded</c>) and may ask
    /// the player about conflicts. Nothing is written before <see cref="IsReady"/>. Changes are saved after the
    /// storage's autosave delay, when the game loses focus and when it quits. Main thread only.
    /// </summary>
    public sealed class SaveService : IAsyncStartable, ITickable, IDisposable
    {
        private const int QuitWriteTimeoutMilliseconds = 3000;

        private readonly Dictionary<StorageAsset, Entry> _entries = new();
        private readonly List<Entry> _order = new();
        private readonly ISavePlatform _platform;
        private readonly PlatformProfile? _profile;
        private readonly IStorageConflictResolver? _resolver;
        private readonly JsonSerializer _serializer = StorageJson.CreateSerializer();
        private readonly UniTaskCompletionSource _readySource = new();
        private readonly string _root;
        private bool _disposed;

        public SaveService(SaveSystemSettings settings, IObjectResolver resolver)
        {
            if (resolver.TryResolve<IStorageConflictResolver>(out var conflictResolver)) _resolver = conflictResolver;
            var profile = _profile = settings.Profile;
            if (profile == null)
                Debug.LogError("Save system settings have no platform profile; saving locally without a cloud.", settings);
            _platform = profile != null
                ? profile.CreatePlatform(resolver, !SaveEnvironment.IsVirtualPlayer)
                : new OfflineSavePlatform();
            _root = SaveEnvironment.ResolveRoot();

            foreach (var asset in settings.Storages) Register(asset);
            Application.quitting += Flush;
            Application.focusChanged += OnFocusChanged;
        }

        /// <summary>Cloud sync has finished; storages hold their final data and saving is enabled.</summary>
        public bool IsReady { get; private set; }

        public string UserId => _platform.UserId;
        public bool IsCloudAvailable => _platform.Cloud is { IsEnabled: true };

        /// <summary>Folder of this process's saves (differs for builds, the Editor and Multiplayer Play Mode players).</summary>
        public string Root => _root;

        public UniTask WaitUntilReadyAsync(CancellationToken cancellationToken) =>
            _readySource.Task.AttachExternalCancellation(cancellationToken);

        public KeyValueStorage Get(StorageAsset asset) =>
            _entries.TryGetValue(asset, out var entry)
                ? entry.Storage
                : throw new ArgumentException($"Storage '{(asset != null ? asset.Id : "null")}' is not listed in the save system settings or is invalid.", nameof(asset));

        public bool TryGet(StorageAsset asset, out KeyValueStorage storage)
        {
            var found = _entries.TryGetValue(asset, out var entry);
            storage = found ? entry!.Storage : null!;
            return found;
        }

        /// <summary>Starts writing the storage now instead of after its autosave delay.</summary>
        public void Save(StorageAsset asset)
        {
            if (_entries.TryGetValue(asset, out var entry)) BeginSave(entry, false);
        }

        public void SaveAll()
        {
            foreach (var entry in _order) BeginSave(entry, false);
        }

        public async UniTask StartAsync(CancellationToken cancellation)
        {
            try
            {
                await SyncCloudAsync(cancellation);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception exception)
            {
                // A failed sync must not lock the player out of the game; local copies stay in use.
                Debug.LogException(exception);
            }

            if (_disposed) return;
            IsReady = true;
            _readySource.TrySetResult();
        }

        public void Tick()
        {
            var now = Time.unscaledTime;
            foreach (var entry in _order)
            {
                CompletePending(entry);
                if (!IsReady || entry.Storage.IsReadOnly || !entry.Storage.IsDirty) continue;
                if (entry.DirtySince < 0) entry.DirtySince = now;
                else if (now - entry.DirtySince >= entry.Asset.AutosaveDelay) BeginSave(entry, false);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            Flush();
            _disposed = true;
            Application.quitting -= Flush;
            Application.focusChanged -= OnFocusChanged;
            foreach (var entry in _order) entry.Storage.Dispose();
            _readySource.TrySetCanceled();
        }

        private void Register(StorageAsset? asset)
        {
            if (asset == null)
            {
                Debug.LogError("Save system settings list an empty storage.");
                return;
            }

            var problems = asset.Validate();
            if (problems.Count > 0)
            {
                Debug.LogError($"Storage '{asset.name}' is invalid and not loaded:\n{string.Join("\n", problems)}", asset);
                return;
            }

            if (_entries.ContainsKey(asset)) return;
            foreach (var other in _order)
            {
                if (other.Asset.Id != asset.Id) continue;
                Debug.LogError($"Storage id '{asset.Id}' of '{asset.name}' is already used by '{other.Asset.name}'.", asset);
                return;
            }

            var entry = new Entry(asset, StoragePaths.GetPath(_root, asset, _platform.UserId), CreateCodec(asset, _platform.UserId));
            StorageLoadResult result;
            try
            {
                result = StorageLoader.LoadFile(entry.Path, entry.Codec, asset.Version, asset.Migrations, _serializer);
                if (result.Envelope != null && asset.Kind == StorageKind.Temporary && IsExpired(asset, result.Envelope))
                {
                    StorageFiles.Delete(entry.Path);
                    result = new StorageLoadResult(StorageLoadStatus.Missing, null, false, null);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A locked or inaccessible file must not stop the game: the storage runs on defaults, read-only,
                // and the file stays untouched until the next launch.
                result = new StorageLoadResult(StorageLoadStatus.MigrationFailed, null, false,
                    $"The file could not be accessed: {exception.Message}");
            }

            Report(asset, result);
            var local = result.Envelope;

            entry.Header = local;
            entry.Storage = new KeyValueStorage(asset.Id, asset.ForProfile(_profile), _serializer, local?.Data)
            {
                IsReadOnly = result.IsReadOnly
            };
            if (result.Migrated && !result.IsReadOnly) entry.Storage.MarkDirty();
            if (result.Status == StorageLoadStatus.Missing) FindOfflineImport(entry);

            // Cloud storages decide about the offline copy during the sync, once the cloud copy is known.
            if (entry.Import != null && (asset.Kind != StorageKind.Cloud || !IsCloudAvailable)) ApplyImport(entry);

            _entries.Add(asset, entry);
            _order.Add(entry);
        }

        private async UniTask SyncCloudAsync(CancellationToken cancellation)
        {
            var cloud = _platform.Cloud;
            if (cloud is not { IsEnabled: true }) return;

            var conflicts = new List<Conflict>();
            foreach (var entry in _order)
            {
                if (entry.Asset.Kind != StorageKind.Cloud || entry.Storage.IsReadOnly) continue;
                var asset = entry.Asset;
                byte[]? bytes;
                try
                {
                    bytes = cloud.Read(asset.Id);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"Cloud copy of storage '{asset.Id}' could not be read; the local copy is used. {exception.Message}");
                    continue;
                }

                StorageEnvelope? remote = null;
                if (bytes != null)
                {
                    var loaded = StorageLoader.LoadBytes(bytes, entry.Codec, asset.Version, asset.Migrations, _serializer);
                    if (loaded.Status == StorageLoadStatus.Corrupt)
                    {
                        Debug.LogWarning($"Cloud copy of storage '{asset.Id}' is unreadable ({loaded.Message}); it is kept locally and replaced.");
                        KeepRejected(entry, "cloud", bytes);
                    }
                    else if (loaded.IsReadOnly)
                    {
                        Debug.LogError($"Cloud copy of storage '{asset.Id}' is from a newer game version; the storage is read-only. {loaded.Message}");
                        entry.Storage.IsReadOnly = true;
                        continue;
                    }
                    else
                    {
                        remote = loaded.Envelope;
                    }
                }

                var local = entry.Header;
                if (local == null && remote == null && entry.Import != null)
                {
                    ApplyImport(entry);
                    continue;
                }

                switch (StorageSync.Decide(local, remote))
                {
                    case StorageSyncAction.UploadLocal:
                        entry.Storage.MarkDirty();
                        break;
                    case StorageSyncAction.TakeCloud:
                        Adopt(entry, remote!);
                        break;
                    case StorageSyncAction.Conflict:
                        conflicts.Add(new Conflict(entry, local!, remote!, bytes!));
                        break;
                }
            }

            if (conflicts.Count == 0) return;

            var choice = StorageConflictChoice.KeepLocal;
            if (_resolver != null && !SaveEnvironment.IsAutomatedRun)
            {
                var descriptions = conflicts.ConvertAll(c =>
                    new StorageConflict(c.Entry.Asset, c.Local.Timestamp, c.Remote.Timestamp));
                choice = await _resolver.ResolveAsync(descriptions, cancellation);
            }
            else
            {
                Debug.LogWarning($"{conflicts.Count} cloud storage conflict(s) resolved without asking: local copies kept.");
            }

            foreach (var conflict in conflicts)
            {
                var entry = conflict.Entry;
                if (choice == StorageConflictChoice.KeepLocal)
                {
                    KeepRejected(entry, "cloud", conflict.RemoteBytes);
                    entry.Header = StorageSync.KeepLocalOver(conflict.Local, conflict.Remote);
                    entry.Storage.MarkDirty();
                }
                else
                {
                    var localBytes = StorageFiles.TryRead(entry.Path);
                    if (localBytes != null) KeepRejected(entry, "local", localBytes);
                    Adopt(entry, conflict.Remote);
                }
            }
        }

        private void Adopt(Entry entry, StorageEnvelope remote)
        {
            var adopted = StorageSync.AdoptCloud(remote);
            entry.Header = adopted;
            entry.Storage.Replace((JObject)adopted.Data.DeepClone());
            try
            {
                StorageFiles.Write(entry.Path, entry.Codec.Encode(adopted));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogError($"Could not write the cloud copy of storage '{entry.Asset.Id}' locally: {exception.Message}");
                entry.Storage.MarkDirty();
            }
        }

        private void FindOfflineImport(Entry entry)
        {
            if (entry.Asset.Scope != StorageScope.User || _platform.UserId == StoragePaths.OfflineUserId) return;
            var path = StoragePaths.GetPath(_root, entry.Asset, StoragePaths.OfflineUserId);
            var codec = CreateCodec(entry.Asset, StoragePaths.OfflineUserId);
            try
            {
                var result = StorageLoader.LoadFile(path, codec, entry.Asset.Version, entry.Asset.Migrations, _serializer);
                if (result.Envelope != null && !result.IsReadOnly) entry.Import = result.Envelope;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Offline copy of storage '{entry.Asset.Id}' could not be read: {exception.Message}");
            }
        }

        // The first launch with Steam starts from what the player set up without it; it is a new line of saves.
        private static void ApplyImport(Entry entry)
        {
            var import = entry.Import!;
            entry.Import = null;
            entry.Header = null;
            entry.Storage.Replace(import.Data);
            entry.Storage.MarkDirty();
            Debug.Log($"Storage '{entry.Asset.Id}' starts from the offline profile.");
        }

        private void BeginSave(Entry entry, bool synchronous)
        {
            CompletePending(entry);
            if (!IsReady || _disposed || entry.Storage.IsReadOnly || !entry.Storage.IsDirty) return;
            if (entry.Pending != null && (!synchronous || !WaitPending(entry))) return;

            var asset = entry.Asset;
            var changeVersion = entry.Storage.ChangeVersion;
            var previous = entry.Header;
            var next = new StorageEnvelope
            {
                Guid = previous?.Guid ?? Guid.NewGuid(),
                Revision = (previous?.Revision ?? 0) + 1,
                BaseRevision = previous?.BaseRevision ?? 0,
                Timestamp = _platform.GetTimestamp(),
                Version = asset.Version,
                Data = entry.Storage.CreateSnapshot()
            };

            if (asset.Kind == StorageKind.Cloud && _platform.Cloud is { IsEnabled: true } cloud)
            {
                var baseRevision = next.BaseRevision;
                next.BaseRevision = next.Revision;
                if (!cloud.Write(asset.Id, entry.Codec.Encode(next))) next.BaseRevision = baseRevision;
            }

            var bytes = entry.Codec.Encode(next);
            next.Data = new JObject();
            entry.Header = next;
            entry.DirtySince = -1;
            if (synchronous)
            {
                try
                {
                    StorageFiles.Write(entry.Path, bytes);
                    entry.Storage.MarkSaved(changeVersion);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    Debug.LogError($"Could not save storage '{asset.Id}': {exception.Message}");
                }

                return;
            }

            var path = entry.Path;
            entry.PendingVersion = changeVersion;
            entry.Pending = Task.Run(() => StorageFiles.Write(path, bytes));
        }

        private void CompletePending(Entry entry)
        {
            if (entry.Pending is not { IsCompleted: true } pending) return;
            entry.Pending = null;
            if (pending.IsFaulted)
                Debug.LogError($"Could not save storage '{entry.Asset.Id}': {pending.Exception!.GetBaseException().Message}");
            else
                entry.Storage.MarkSaved(entry.PendingVersion);
        }

        /// <summary>Waits for the background write; false when it is still running and must not be raced.</summary>
        private bool WaitPending(Entry entry)
        {
            try
            {
                entry.Pending!.Wait(QuitWriteTimeoutMilliseconds);
            }
            catch (AggregateException)
            {
                // Reported by CompletePending.
            }

            CompletePending(entry);
            if (entry.Pending == null) return true;
            Debug.LogError($"Saving storage '{entry.Asset.Id}' did not finish in time; its latest changes are not saved.");
            return false;
        }

        private void Flush()
        {
            if (_disposed || !IsReady) return;
            foreach (var entry in _order) BeginSave(entry, true);
        }

        private void OnFocusChanged(bool focused)
        {
            if (!focused) SaveAll();
        }

        private static StorageCodec CreateCodec(StorageAsset asset, string userId) =>
            new(asset.Scope == StorageScope.Platform ? null : userId, StorageCodec.EncryptionEnabled && asset.Encrypt);

        private bool IsExpired(StorageAsset asset, StorageEnvelope envelope) =>
            asset.LifetimeHours > 0 && _platform.GetTimestamp() - envelope.Timestamp > asset.LifetimeHours * 3600.0;

        private static void KeepRejected(Entry entry, string side, byte[] bytes)
        {
            var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var path = $"{entry.Path}.rejected-{side}-{stamp}";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, bytes);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogError($"Could not keep the rejected {side} copy of storage '{entry.Asset.Id}': {exception.Message}");
            }
        }

        private static void Report(StorageAsset asset, StorageLoadResult result)
        {
            switch (result.Status)
            {
                case StorageLoadStatus.RestoredFromBackup:
                    Debug.LogWarning($"Storage '{asset.Id}' was restored from its backup.", asset);
                    break;
                case StorageLoadStatus.Corrupt:
                    Debug.LogError($"Storage '{asset.Id}' could not be read and starts from defaults. {result.Message}", asset);
                    break;
                case StorageLoadStatus.FutureVersion:
                case StorageLoadStatus.MigrationFailed:
                    Debug.LogError($"Storage '{asset.Id}' is read-only this launch. {result.Message}", asset);
                    break;
            }
        }

        private sealed class Entry
        {
            public Entry(StorageAsset asset, string path, StorageCodec codec)
            {
                Asset = asset;
                Path = path;
                Codec = codec;
            }

            public StorageAsset Asset { get; }
            public string Path { get; }
            public StorageCodec Codec { get; }
            public KeyValueStorage Storage { get; set; } = null!;

            /// <summary>Identity and revisions of the last copy read or written; its data is not kept.</summary>
            public StorageEnvelope? Header { get; set; }

            /// <summary>Copy of the offline profile for a user storage that has none yet.</summary>
            public StorageEnvelope? Import { get; set; }

            public Task? Pending { get; set; }
            public long PendingVersion { get; set; }
            public float DirtySince { get; set; } = -1;
        }

        private readonly struct Conflict
        {
            public Conflict(Entry entry, StorageEnvelope local, StorageEnvelope remote, byte[] remoteBytes)
            {
                Entry = entry;
                Local = local;
                Remote = remote;
                RemoteBytes = remoteBytes;
            }

            public Entry Entry { get; }
            public StorageEnvelope Local { get; }
            public StorageEnvelope Remote { get; }
            public byte[] RemoteBytes { get; }
        }
    }
}
