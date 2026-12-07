# SaveSystem

Local and cloud storage of settings and other player data. Every storage is a `StorageAsset`
(ScriptableObject) that declares where it lives, its data version with migrations, and defaults.
Data is JSON key-value. Purely local: nothing here is synchronised over the network.

## Assemblies

- `FrozenBox.SaveSystem` (`Runtime/`) — storages, file format, sync rule, cipher; `Runtime/Service/`
  holds the Unity glue (`SaveService`, settings, Multiplayer Play Mode paths).
  Multiplayer Play Mode (`com.unity.multiplayer.playmode`) is optional (`HAS_MULTIPLAYER_PLAYMODE`):
  without it there are no virtual-player folders and only batch mode counts as an automated run.
- `FrozenBox.SaveSystem.Steam` (`Steam/`) — `SteamSavePlatformBackend` for Steam builds.
- `FrozenBox.SaveSystem.Editor` (`Editor/`) — `StorageAsset` inspector and `SaveSystemBuildCheck`.

## Model

- `StorageAsset`: `Id` (file name; changing it abandons old data), `Scope` (`Platform` = this
  device, `User` = the signed-in account), `Kind` for user storages (`Local`, `Temporary`,
  `Cloud`), `Encrypt`, `Version` + `Migrations`, Common `Defaults`, platform `Overrides`,
  autosave delay, lifetime of temporary data. `Validate()` lists problems; invalid storages are
  not loaded.
- `KeyValueStorage` (runtime data): `Get<T>`, `TryGet<T>`, `Set<T>` (null removes), `Has`, `Remove`,
  `Clear`, `Keys`, `Changed` (key), `Reloaded` (all data replaced), `IsDirty`, `IsReadOnly`.
  Values are Newtonsoft JSON: enums by name, `Vector2`/`Vector3`/`Color` as components, any other
  serialisable type as a nested object.
- Lookup order of `Get`: stored value → override of the active `PlatformProfile` → overrides of its
  parents → Common default → `default(T)` with one warning. A stored value of the wrong type (or a
  fractional number read as an integer, an unknown enum name, an overflow) falls back the same way
  and never throws. Get of a reference type returns a copy; Set it back to keep a change.
- Defaults: `StorageValue` subclasses through `[SerializeReference]` (bool, int, float, string,
  Vector2/3, Color, raw JSON). An enum needs a one-line sealed `EnumStorageValue<TEnum>` subclass.
- Overrides contain only keys that differ and must exist in Common. Changing a default never
  changes a value the player already saved.
- `PlatformProfile`: save backend (`ISavePlatformBackend`), the define of its builds, an optional
  parent. `SaveSystemSettings` lists every storage and selects the profile used by the Editor and
  builds; `SaveSystemBuildCheck` fails a build unless that profile's define is set for it, no other
  profile's define is, and every storage is valid.

## Files

- Root: builds `persistentDataPath/Save`; the Editor `…/Save/Editor`; every Multiplayer Play Mode
  virtual player `…/Save/Editor/<player>`. Layout: `Platform/<id>.json`,
  `Users/<user>/<id>.json`, `Users/<user>/Temp/<id>.json`. The user is `steam_<SteamID>` or `offline`.
- Content: `{format, container, guid, revision, baseRevision, timestamp, version, data}` as UTF-8
  JSON, or the same JSON encrypted (`StorageCipher`: `FBSE` header, key version, AES-CBC,
  HMAC-SHA256; keys derived from a built-in secret and the user id).
- Writes go to `.tmp` and replace the file, keeping the previous copy as `.bak`. A file that cannot be
  read (damaged, or encrypted for another account) is renamed to `.corrupt-<time>` and never written;
  the backup is loaded, otherwise defaults. A rejected copy of a sync conflict is kept as
  `.rejected-<local|cloud>-<time>`. A file from a newer data version, container or key version is
  readable where possible but read-only: it is never overwritten.
- Migrations run on load from the stored version to the asset version (`IStorageMigration` steps per
  `StorageMigrationSet.FromVersion`); a failing step makes the storage read-only with defaults.
- Encryption: writes are encrypted only for storages with `Encrypt` in builds with the
  `FROZENBOX_SAVE_ENCRYPTION` define. Reads accept plain and encrypted copies in every build. Never
  change a released secret in `StorageSecrets`; add a key version instead.

## Lifecycle (`SaveService`)

- Root singleton entry point, resolved first in `RootLifetimeScope.HandleBuildCompleted`. The
  constructor creates the platform (Steam: `FacepunchTransport.EnsureSteamInitialized`; the transport
  keeps owning Steam), reads every local copy synchronously and applies migrations, so values are
  available to other constructors.
- `StartAsync` syncs cloud storages, then sets `IsReady`. `GameModeTransitionInitialize` keeps the
  game in INITIALIZE until then. Nothing is written before `IsReady`.
- Sync (`StorageSync.Decide`): only one copy → it; same guid → the side whose revision changed since
  the last sync (`baseRevision`); both changed or different guids → conflict. Time never decides.
  Conflicts go to `IStorageConflictResolver` (`SaveConflictDialog`, one answer for all); without one,
  in batch mode and with an `AUTO_*` Multiplayer Play Mode tag the local copy is kept. Taking a cloud
  copy reports `Reloaded`; consumers must re-read their values.
- A user storage without any copy starts from the `offline` profile's copy, if there is one
  (first launch with Steam after playing without it). This happens once and starts a new guid.
- Saving: a change is written after the asset's autosave delay, on `Save`/`SaveAll`, when the game
  loses focus and on quit/dispose (synchronously). Cloud storages upload first and record
  `baseRevision = revision` only when the upload succeeded. Steam uploads written files on exit.
- Temporary storages expire on load after their lifetime since the last save; `Clear()` + save empties
  them earlier. They are never uploaded.

## Pitfalls

- Keep `SaveService` the only writer of these files: two processes writing the same root lose data.
  This is why the Editor and every virtual player have their own root and virtual players have no cloud.
- Steam Auto-Cloud must stay off for the save folder; the Remote Storage API is the only cloud path.
  Cloud file names are prefixed by the Steam backend because test App ID 480 is shared.
- `KeyValueStorage` is main-thread only; writes run on the thread pool from a snapshot.
- `Get` converts JSON on every call (and walks the profile chain for keys without a stored value), so
  it is not for per-frame use: read on load and on `Changed`/`Reloaded` and cache, as `UserSettings` does.
- A locked or inaccessible file at startup leaves its storage on defaults and read-only for the launch.
  A background write still running at quit is not raced; its last changes are then lost with an error.
- Unity's `[SerializeReference]` cannot hold primitives or open generics, hence the value classes.

## Verification

- `Tests~/README.md`: standalone checks of the key-value core, defaults and overrides, file format,
  backups and quarantine, migrations, the sync rule and encryption.
- Play Mode by a valid launch path (`AGENTS.md`): menu reached through the gate, settings persist
  after restarting Play Mode, the cloud copy matches the local one, a cloud copy with another guid
  opens the conflict dialog and the choice is applied; `SoloScenario`/`DuoScenario` still connect.
- Build check: `SaveSystemBuildCheck.Check(defines)` from the Editor for a define set.
