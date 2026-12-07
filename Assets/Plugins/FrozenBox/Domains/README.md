# FrozenBox.Domains

A domain is a volume built from convex trigger colliders: a point is inside when it lies in any
include collider and in no exclude collider. On top of it, `DomainSurface` gives random walkable
points spread evenly over the NavMesh inside the volume.

## Components

- `Domain` collects the colliders under its `Include` and `Exclude` children when you press
  **Bake**. It then makes them triggers, applies the layer settings and bakes the octree.
  - `Contains(point)` answers from the octree when **Use Octree** is on. Without the octree it
    tests the colliders directly.
  - `IncludeBounds` and `ExcludeBounds` are recomputed in `Awake`.
- `DomainOctree` is a cube octree over the include bounds. Every leaf is stored as inside,
  outside or mixed. A query walks down to its leaf; only a mixed leaf tests the colliders that
  cross it. For any point, the result matches `DomainOctree.ContainsExact`.
- `DomainSurface` sits on the same GameObject and holds a `DomainSurfaceData` asset.
  - **Bake Surface** fills a horizontal grid over the domain with up to one NavMesh point per cell.
    A point is kept only if it lies inside the domain, is in **Area Mask** and is reachable by
    **Agent Type**.
  - **Bake** on the `Domain` re-bakes the surface too.
  - The asset is created at `<scene folder>/<scene name>/<object>Surface.asset`. Later bakes
    overwrite it in place, so its GUID stays the same.

## Sampling

- `TrySample(random, attempts, areaMask, out point, filter)` picks a random baked cell, so points
  spread evenly over the reachable area. **Jitter** then moves the point inside its cell and snaps
  it back onto the NavMesh.
- `TrySampleNear(center, radius, ...)` does the same within a horizontal disc.
- With a `System.Random`, the result is deterministic for a given seed. Pass `null` to use
  `UnityEngine.Random`.
- `areaMask` narrows the baked areas per query. Every point stores its NavMesh area, so one bake
  can serve, for example, both "anywhere" and "not on water" queries.
- Every returned point is checked against the current NavMesh and the domain. A baked point that
  is no longer valid is rejected, and the sampler tries another cell.
- `DomainPointFilter(ref Vector3 point)` is the call site's post-process. Return `false` to reject
  the point and try the next one, or move the point first, for example onto the physical ground.
- `DomainPointFilters` has ready-made filters for objects that stand on the surface at run time,
  such as players or props:
  - `Clearance(radius, height, layers)` rejects a point where a capsule standing on it overlaps
    colliders on `layers`.
  - `AwayFrom(positions, minDistance)` rejects a point too close to any of the positions.
  - `All(...)` combines filters.

## Run-time changes

- **Domain colliders generated or moved while the level loads.** Either call
  `Domain.SetBoundsColliders(include, exclude)`, or move the colliders and call `Domain.Rebuild()`.
  Both rebuild the octree, which takes tens of milliseconds for an island-sized domain. If the
  colliders change before the Domain's `Awake`, turn on **Colliders Change At Load**: `Awake` then
  rebuilds the octree without the stale-bake warning.
- `Domain.Rebuilt` fires after every rebuild. A `DomainSurface` with
  **Rebake When Domain Changes** then rebakes the whole surface over several frames. Sampling keeps
  using the previous points until the new grid is complete.
- **NavMesh changes during play** (`NavMeshSurface.UpdateNavMesh`, carving, ...) are not detected.
  Call `DomainSurface.StartRebake(changedBounds)`, or the synchronous `Rebake(bounds)`, for the area
  that changed. Only the cells inside it are resampled, at **Rebake Cells Per Frame**.
  - `null` rebakes the whole domain and refits the grid to its current bounds.
  - Requests made during a rebake run after it. A whole-domain request replaces the pending area
    requests.
  - `Rebaked` fires when a request is applied.
- The asset is never modified at run time: rebakes change only the component's working copy.

## Invariants and pitfalls

- **Colliders must be convex** (box, sphere, capsule or convex mesh) and static. The octree
  classifies a cube as fully inside when the collider holds all eight corners, which is only valid
  for convex shapes.
- **The baked octree and surface remember a hash of the colliders.** A hash records their bounds,
  type and order, rounded to a centimetre. It is stable across sessions. After a collider is
  moved, `Domain.Awake` rebuilds the octree and logs a warning, unless
  **Colliders Change At Load** is on. `DomainSurface.IsUpToDate()` turns false, and the inspectors
  show the warning.
- **NavMesh changes are not detected.**
  - In the Editor, bake the surface again after baking the NavMesh.
  - At run time, call `StartRebake` for the changed area. Until then, invalid points are only
    rejected, and newly walkable cells are not sampled.
- **Rebakes run on every peer that calls them.** Only the peer that samples, the authority, needs
  them.
- **Each grid cell keeps one point.** Where NavMesh is layered (a bridge over a path), only the
  floor nearest to the domain's middle height is kept.
- **Bake data is packed** into byte arrays so that scenes and assets stay small. Do not edit them
  by hand.

## Verifying

- Compare `Domain.Contains` with `DomainOctree.ContainsExact` on random points around a test domain
  made of mixed collider types. The results must match on every point.
- Sample a baked surface with the same seed twice: the points must be identical, inside the domain
  and on the NavMesh.
- A full `Rebake()` of an unchanged scene must give the baked point count.
- After shrinking the domain, samples must stay inside the new volume. An area `Rebake` must then
  drop the cells left outside.
