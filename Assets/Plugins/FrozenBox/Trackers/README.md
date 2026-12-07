# Trackers

A tracker is a source of a world position and rotation (`ITracker`) that can stand for a
`Transform`, a fixed value or a networked object. Systems store trackers instead of transforms
to read a point without caring where it comes from (scanners, AI targets, item drops).

## Assembly

- `FrozenBox.Trackers` (`Runtime/`), namespace `FrozenBox.Trackers`.
- References: `FrozenBox.Utils`, SerializeReferenceDropdown (required).
- Netcode for GameObjects is optional (`HAS_NETCODE_GO`). Without it there are no network
  trackers and `ValueTracker` is a plain `ITracker`.

## API

- `ITracker`: `IsValid`, `Position`, `Rotation`, plus default `TransformPoint`,
  `InverseTransformPoint`, `TransformVector`, `InverseTransformVector`, `TransformRotation`,
  `InverseTransformRotation`. Implementations are structs and implement `IEquatable<ITracker?>`.
- `TransformTracker` (`Transform`, implicit from `Transform`), `ValueTracker` (`PositionValue`,
  `RotationValue`, implicit from `Vector3`).
- Network (`HAS_NETCODE_GO`): `INetworkTracker` (`ITracker` + `INetworkSerializable`,
  `ToNetVar()`), `NetworkTracker` (`NetworkTransform`), `NetworkTrackerWithLocalOffset`,
  `NetworkTrackerWithGlobalOffset`, `TrackerVariable` (polymorphic payload for RPCs and
  network variables).
- Serialized fields: each tracker has a nested `Wrapper : ITrackerWrapper<T>` for
  `[SerializeReference, SerializeReferenceDropdown] ITrackerWrapper` fields;
  `TrackerWrapperData` wraps such a field for Unity Properties.

## Invariants and pitfalls

- `TrackerVariable` writes a type id from a closed list. A new `INetworkTracker` type must be
  added to its `TrackerId` switch on both sides, or serialization throws `NotImplementedException`.
- `IsValid` is false for a destroyed or missing `Transform`/`NetworkTransform`; `Position` and
  `Rotation` of an invalid tracker throw. Check `IsValid` first.
- `NetworkTracker*` resolve `NetworkTransform` through `NetworkBehaviourReference`: the object
  must be spawned on both peers.
- The types came from `Assembly-CSharp` of IsleSurvival. Every serialized type carries
  `[MovedFrom]`; nested wrappers also need `sourceClassName: "<Tracker>/Wrapper"`. Do not remove
  these attributes while assets with old type records may exist.

## Verification

Compile with and without Netcode for GameObjects. In a project with assets that use trackers,
reimport them and check that `ITrackerWrapper` fields resolve
(`SerializationUtility.HasManagedReferencesWithMissingTypes` is false and values are not null).
