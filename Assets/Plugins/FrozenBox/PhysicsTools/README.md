# PhysicsTools

Physics queries described as data: shapes, casters that run casts for a shape, cast and
collision filters, cast parameters and collision data that can be sent over the network.

## Assembly

- `FrozenBox.PhysicsTools` (`Runtime/`), namespaces `FrozenBox.PhysicsTools`,
  `FrozenBox.PhysicsTools.CastFilters`, `FrozenBox.PhysicsTools.CollisionFilters`.
- The namespace is not `FrozenBox.Physics`: inside any `namespace FrozenBox...` that name would
  hide `UnityEngine.Physics` and break calls such as `Physics.Raycast`.
- References: `FrozenBox.Utils`, UGizmo (`com.harumaro.ugizmo`, gizmo drawing), Unity.Mathematics,
  SerializeReferenceDropdown (all required).
- Netcode for GameObjects is optional (`HAS_NETCODE_GO`): `NetCollisionData`,
  `NetExpandedCollisionData` and the `ToCollisionData` / `ToExpandedCollisionData` extensions.
  `NetExpandedCollisionData` uses `NetColliderHolder` from `FrozenBox.Networking`.

## API

- Shapes: `IShape` with `IPointShape`, `ISphereShape`, `ICapsuleShape`; value shapes
  `PointShape`, `SphereShape`, `CapsuleShape` and `*ShapeWrapper` variants; `ShapeExtensions`.
- Casters (`Casters/`): `ICaster`, `Caster<TCaster, TShape>` with `Origin`, `Cast`, `CastAll`,
  `CastNonAlloc`; `PointCaster`, `SphereCaster`, `CapsuleCaster`; `ICasterGizmos` for drawing.
- `CastData`: `Direction`, `GlobalOffset`, `Skin` (added to a finite `MaxDistance`), `MaxDistance`,
  `QueryParameters`; `WithLocalDirection(origin)` turns the direction into the origin's space.
- `CastQueryParameters` (layer mask, hit multiple faces, trigger interaction, backfaces),
  `ColliderType`, `CapsuleAttach` (anchor of a capsule: `Center`, `Top`, `Down`).
- Filters: `ICastHitFilter` / `CastHitFilterBase` with `CastHitFilterAnd` / `CastHitFilterOr`,
  `ICollisionFilter` / `CollisionFilterBase` with `CollisionFilterAnd` / `CollisionFilterOr`.
  Composite filters hold `[SerializeReference]` children.
- `Utilities`: `GetNearestContact`, `ExcludeBodies`, `IncludeBodies` and conversions to collision data.

## Invariants and pitfalls

- Shapes are structs and are stored by `[SerializeReference]` in existing assets; changing a
  shape's fields changes serialized data.
- The types came from `Assembly-CSharp` of IsleSurvival (`FrozenBox.Packages.PhysicPackage`).
  Every serialized type carries `[MovedFrom]` with the old namespace; do not remove it while assets
  with old type records may exist.
- Gizmo drawing goes through UGizmo; the module does not compile without it.
- `CastQueryParameters.Default` is `new()`, i.e. all fields zero (layer mask 0 hits nothing), not
  the defaults of its constructor (`layerMask = -5`). `CastData`'s constructor uses this `Default`
  when no query parameters are given.
- `GetNearestContact` starts from a nearest distance of 0, so it never picks a contact and returns
  `default(ContactPoint)` with distance 0.

## Verification

Compile with and without Netcode for GameObjects. Reimport prefabs with `[SerializeReference]`
shapes or filters and check that values resolve to `FrozenBox.PhysicsTools` types.
