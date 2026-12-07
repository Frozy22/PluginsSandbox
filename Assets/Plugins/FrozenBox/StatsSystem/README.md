# StatsSystem

Numeric stats with GUID-keyed modifiers (`FrozenBox.StatsSystem`) and their
replication over Netcode for GameObjects (`FrozenBox.StatsSystem.Network`).

## Model

- `StatAsset` — ScriptableObject: value range and default value.
- `Stat` — one runtime stat. `BaseValue` is clamped to the asset range.
  `CurrentValue` is recalculated lazily: modifiers sorted by `StatModifier.Order`
  (equal orders keep no guaranteed order), `Flat` adds, consecutive `PercentAdd`
  values are summed and applied as `× (1 + sum)`, `PercentMultiply` multiplies;
  the result is clamped to the range.
- Modifiers are keyed by `UnityEngine.GUID`. `AddModifier` throws if the ID is
  already applied; use `HasModifier` or `TryRemoveModifier` first.
  `OnChanged` fires on any base or modifier change, `OnModifierChanged` on
  additions and removals.
- `Stat.IReadonly` / `Stats.IReadOnly` are read-only views for consumers.
- `StatsDescAsset` → `StatsDesc` → `Stats`: a descriptor list (one entry per
  `StatAsset`, duplicates are an error) creates a dictionary of `Stat`.
- `StatAttribute` — a current value capped by a max `Stat`; it is lowered when the
  max drops below it and never raised automatically.

## Networking: `NetworkStatsController`

- Creates `Stats` from `StatsDescAsset` in `Awake`. The `Stat` instances live for
  the whole object lifetime, so consumers may keep references across snapshots,
  ownership changes and respawns.
- Only the authority (the owner in Distributed Authority) mutates stats through
  `GetStats()`. `CanWrite` = spawned and has authority. Other peers read
  `GetReadonlyStats()`; a non-authority peer needing a change sends a gameplay
  RPC to the owner.
- Every local change on the authority immediately publishes a new
  `NetworkStatsSnapshot` (revision + base values + modifiers) into a
  `NetworkVariable` written by the owner. NGO sends deltas between snapshots
  (custom `WriteDelta`/`ReadDelta`), late joiners receive the full snapshot.
- Non-authority peers apply received snapshots by reconciling modifiers by
  `(stat, GUID)`: matching ones are kept, missing or changed ones are re-added,
  others are removed. Applying does not echo back.
- Despawn restores descriptor defaults (pooled objects start clean).
- `_isRequireSync = false` disables replication: only the authority may read the stats.
- `StatAsset` crosses the network as a hash of its name (`StatsLibrary`, an
  `AssetsLibrary<StatAsset>`): asset names must be unique and the asset must be
  loaded on every peer (referenced or under `Resources`).
- The state is written by the owner, so in client-server mode (server authority)
  it works only for server-owned objects. The project uses DA.

### Modifier IDs

Use a serialized GUID for persistent effects (e.g. `[SerializeField, GuidGen]`),
scoped to one stats controller, and check `HasModifier` before adding. After an
ownership change the new owner already has the effect from the snapshot and must
not add it a second time. Example: `SaturationAffectorModule`
(`Assets/Scripts/Saturation`) applies the jump debuff on the authority only and
re-binds in `OnGainedOwnership`.

## Validation

`Tests~` holds a standalone .NET project that compiles the production stat,
snapshot, controller and saturation-affector sources with minimal adapters;
how to run it and what it does not cover is in `Tests~/README.md`. Unity
compilation, real NGO serialization/transport and host/client behaviour still
need Play Mode checks.
