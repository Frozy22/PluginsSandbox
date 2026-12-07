using System;
using System.Collections;
using System.Collections.Generic;
using FrozenBox.Inspector;
using UnityEngine;
using UnityEngine.AI;

namespace FrozenBox.Domains
{
    /// <summary>
    /// Post-process of a sampled point at the call site: return false to reject the point (the sampler tries the
    /// next one) or move it, e.g. onto the physical ground. See <see cref="DomainPointFilters"/>.
    /// </summary>
    public delegate bool DomainPointFilter(ref Vector3 point);

    /// <summary>
    /// Walkable placement inside a <see cref="Domain"/>: a bake keeps one NavMesh point for every grid cell whose
    /// NavMesh lies in the domain, so a random cell gives points evenly spread over the reachable area instead of
    /// over the bounds. Samples are deterministic for a given <see cref="System.Random"/> state.
    /// <para>
    /// At run time the baked asset is copied into a working grid. <see cref="Rebake"/> and
    /// <see cref="StartRebake"/> update it after the NavMesh or the domain changes (the asset is never modified), and
    /// every returned point is checked against the current NavMesh and domain.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Domain))]
    public sealed class DomainSurface : MonoBehaviour
    {
        public const int DefaultAttempts = 32;

        // How far a baked point may be from the current NavMesh and still count as valid.
        private const float ValidationRadius = 0.5f;

        [SerializeField] private DomainSurfaceData? _data;

        [SerializeField, Min(0.25f)] [Tooltip("Grid cell size in metres: one baked point per cell.")]
        private float _cellSize = 2f;

        [SerializeField, NavMeshAreaMask] [Tooltip("NavMesh areas the bake keeps; queries can narrow them further.")]
        private int _areaMask = NavMesh.AllAreas;

        [SerializeField, NavMeshAgentId] private int _agentTypeId;

        [SerializeField, Min(0f)]
        [Tooltip("How far from the domain's middle height the NavMesh is searched. 0 uses half the bounds height.")]
        private float _snapDistance;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("Random offset of a sample inside its cell, as a share of the cell size. 0 returns baked points.")]
        private float _jitter = 1f;

        [SerializeField]
        [Tooltip("Rebake the whole surface over several frames when the Domain is rebuilt at run time.")]
        private bool _rebakeWhenDomainChanges = true;

        [SerializeField, Min(1)] [Tooltip("Cells sampled per frame by StartRebake.")]
        private int _rebakeCellsPerFrame = 2000;

        [NonSerialized] private DomainSurfaceData? _runtimeData;
        [NonSerialized] private SurfaceGrid? _grid;
        [NonSerialized] private DomainSurfaceData? _gridSource;
        private readonly Dictionary<int, (int Version, int[] Cells)> _cellsByMask = new();
        private readonly Queue<Bounds?> _rebakeQueue = new();
        private Coroutine? _rebakeRoutine;
        private bool _rebuildingDomain;
        private Domain? _domain;

        public Domain Domain => _domain != null ? _domain : _domain = GetComponent<Domain>();

        /// <summary>Data from <see cref="UseRuntimeData"/>, else the baked asset.</summary>
        public DomainSurfaceData? Data => _runtimeData != null ? _runtimeData : _data;

        /// <summary>Whether there is anything to sample: baked data or a run-time rebake.</summary>
        public bool IsBaked => Grid is { PointCount: > 0 };

        public bool IsRebaking => _rebakeRoutine != null;
        public float CellSize => _cellSize;
        public int AreaMask => _areaMask;
        public int AgentTypeId => _agentTypeId;

        /// <summary>Raised when a rebake has been applied to the working grid.</summary>
        public event Action<DomainSurface>? Rebaked;

        /// <summary>Whether the baked data was made from the domain's current colliders.</summary>
        public bool IsUpToDate()
        {
            var data = Data;
            return data != null && data.DomainHash ==
                DomainOctree.ComputeSourceHash(Domain.IncludeBoundsColliders, Domain.ExcludeBoundsColliders);
        }

        /// <summary>
        /// A random point spread evenly over the surface, on one of the <paramref name="areaMask"/> NavMesh areas.
        /// <paramref name="random"/> null uses <see cref="UnityEngine.Random"/>.
        /// </summary>
        public bool TrySample(System.Random? random, int attempts, int areaMask, out Vector3 point,
            DomainPointFilter? filter = null)
        {
            var grid = Grid;
            var cells = grid != null ? CellsFor(grid, areaMask) : Array.Empty<int>();
            for (var attempt = 0; attempt < attempts && cells.Length > 0; attempt++)
                if (TryResolve(grid!, cells[Next(random, cells.Length)], random, areaMask, filter, out point))
                    return true;

            point = default;
            return false;
        }

        /// <inheritdoc cref="TrySample(System.Random, int, int, out Vector3, DomainPointFilter)"/>
        public bool TrySample(out Vector3 point, int areaMask = NavMesh.AllAreas, DomainPointFilter? filter = null)
            => TrySample(null, DefaultAttempts, areaMask, out point, filter);

        /// <summary>A random point of the surface within <paramref name="radius"/> (XZ) of a position.</summary>
        public bool TrySampleNear(Vector3 center, float radius, System.Random? random, int attempts, int areaMask,
            out Vector3 point, DomainPointFilter? filter = null)
        {
            var grid = Grid;
            if (grid != null)
            {
                for (var attempt = 0; attempt < attempts; attempt++)
                {
                    // Uniform over the disc: radius from the square root of a uniform value.
                    var angle = Next01(random) * Mathf.PI * 2f;
                    var distance = Mathf.Sqrt(Next01(random)) * radius;
                    var cell = grid.CellAt(center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance);
                    if (cell < 0 || !grid.HasPoint(cell) || (areaMask & (1 << grid.Areas[cell])) == 0) continue;
                    if (TryResolve(grid, cell, random, areaMask, filter, out point)) return true;
                }
            }

            point = default;
            return false;
        }

        /// <summary>Uses <paramref name="data"/> instead of the asset, e.g. one baked at run time for a test scene.</summary>
        public void UseRuntimeData(DomainSurfaceData? data)
        {
            _runtimeData = data;
            SetGrid(null, null);
        }

        /// <summary>
        /// Resamples the cells inside <paramref name="area"/> (XZ) against the current NavMesh and domain, e.g.
        /// after a NavMesh update; null resamples the whole domain and refits the grid to the domain bounds.
        /// Synchronous: a whole island takes about a second, see <see cref="StartRebake"/>.
        /// </summary>
        public void Rebake(Bounds? area = null)
        {
            var enumerator = RebakeSteps(area, int.MaxValue);
            while (enumerator.MoveNext())
            {
            }
        }

        /// <summary>
        /// <see cref="Rebake"/> spread over frames (<c>Rebake Cells Per Frame</c>). Sampling keeps working on the
        /// previous points meanwhile. Requests made during a rebake run after it; a whole-domain request replaces
        /// the pending area requests.
        /// </summary>
        public void StartRebake(Bounds? area = null)
        {
            if (area == null) _rebakeQueue.Clear();
            _rebakeQueue.Enqueue(area);
            if (_rebakeRoutine == null && isActiveAndEnabled) _rebakeRoutine = StartCoroutine(RunRebakeQueue());
        }

        /// <summary>
        /// Bakes a new data object from the domain's colliders and the current NavMesh. The Editor saves it as the
        /// asset; at run time pass it to <see cref="UseRuntimeData"/>.
        /// </summary>
        public DomainSurfaceData BakeData()
        {
            var grid = CreateGrid();
            var snap = SnapDistance();
            for (var cell = 0; cell < grid.CellCount; cell++) BakeCell(grid, cell, snap);
            var data = ScriptableObject.CreateInstance<DomainSurfaceData>();
            data.name = $"{name}Surface";
            WriteData(data, grid);
            return data;
        }

        private SurfaceGrid? Grid
        {
            get
            {
                var data = Data;
                if (_grid != null && _gridSource == data) return _grid;
                if (data == null) return _grid;
                SetGrid(SurfaceGrid.From(data), data);
                return _grid;
            }
        }

        private void OnEnable()
        {
            Domain.Rebuilt += OnDomainRebuilt;
            // Domains rebuilt while the level loads (before this component listened) need a fresh surface too.
            if (Application.isPlaying && _rebakeWhenDomainChanges && Data != null && !IsUpToDate()) StartRebake();
            if (_rebakeQueue.Count > 0 && _rebakeRoutine == null) _rebakeRoutine = StartCoroutine(RunRebakeQueue());
        }

        private void OnDisable()
        {
            Domain.Rebuilt -= OnDomainRebuilt;
            // Unity stops the coroutine with the component; pending requests resume in OnEnable.
            _rebakeRoutine = null;
        }

        private void OnDomainRebuilt(Domain domain)
        {
            if (Application.isPlaying && _rebakeWhenDomainChanges && !_rebuildingDomain) StartRebake();
        }

        private IEnumerator RunRebakeQueue()
        {
            while (_rebakeQueue.Count > 0)
            {
                var steps = RebakeSteps(_rebakeQueue.Peek(), Mathf.Max(1, _rebakeCellsPerFrame));
                while (steps.MoveNext()) yield return null;
                _rebakeQueue.Dequeue();
            }

            _rebakeRoutine = null;
        }

        // Yields after every `budget` cells. A whole-domain rebake fills a new grid and swaps it in at the end;
        // an area rebake updates the current grid in place.
        private IEnumerator RebakeSteps(Bounds? area, int budget)
        {
            var current = Grid;
            var target = area == null || current == null ? CreateGrid() : current;
            var (minX, minZ, maxX, maxZ) = area is { } bounds && target == current
                ? target.CellRange(bounds)
                : (0, 0, target.SizeX - 1, target.SizeZ - 1);

            var snap = SnapDistance();
            var done = 0;
            for (var z = minZ; z <= maxZ; z++)
            for (var x = minX; x <= maxX; x++)
            {
                BakeCell(target, z * target.SizeX + x, snap);
                if (++done % budget == 0) yield return null;
            }

            if (target != current) SetGrid(target, _grid != null ? _gridSource : Data);
            Rebaked?.Invoke(this);
        }

        private SurfaceGrid CreateGrid()
        {
            var domain = Domain;
            if (!domain.IsOctreeUpToDate())
            {
                // Our own rebuild must not queue another rebake through Domain.Rebuilt.
                _rebuildingDomain = true;
                try
                {
                    domain.Rebuild();
                }
                finally
                {
                    _rebuildingDomain = false;
                }
            }

            var bounds = domain.IncludeBounds;
            var cellSize = Mathf.Max(0.25f, _cellSize);
            var sizeX = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / cellSize));
            var sizeZ = Mathf.Max(1, Mathf.CeilToInt(bounds.size.z / cellSize));
            var origin = new Vector3(bounds.min.x, bounds.center.y, bounds.min.z);
            return new SurfaceGrid(origin, cellSize, sizeX, sizeZ, _agentTypeId, _areaMask,
                DomainOctree.ComputeSourceHash(domain.IncludeBoundsColliders, domain.ExcludeBoundsColliders));
        }

        private float SnapDistance()
            => _snapDistance > 0f ? _snapDistance : Mathf.Max(Domain.IncludeBounds.extents.y, _cellSize);

        private void BakeCell(SurfaceGrid grid, int cell, float snap)
        {
            var filter = new NavMeshQueryFilter { areaMask = grid.AreaMask, agentTypeID = grid.AgentTypeId };
            var center = grid.CellCenter(cell);
            // Searched from the domain's middle height, not the baked grid's: the domain may have moved since.
            center.y = Domain.IncludeBounds.center.y;
            if (NavMesh.SamplePosition(center, out var hit, snap, filter))
            {
                // The nearest NavMesh can lie beside the cell on slopes: search again right above the cell at that
                // height before giving the cell up.
                if (grid.CellAt(hit.position) != cell &&
                    !NavMesh.SamplePosition(new Vector3(center.x, hit.position.y, center.z), out hit, grid.CellSize,
                        filter))
                {
                    grid.Clear(cell);
                    return;
                }

                if (grid.CellAt(hit.position) == cell && Domain.Contains(hit.position))
                {
                    grid.Set(cell, hit.position, AreaIndex(hit.mask));
                    return;
                }
            }

            grid.Clear(cell);
        }

        private bool TryResolve(SurfaceGrid grid, int cell, System.Random? random, int areaMask,
            DomainPointFilter? filter, out Vector3 point)
        {
            var baked = grid.Points[cell];
            var query = new NavMeshQueryFilter { areaMask = areaMask & grid.AreaMask, agentTypeID = grid.AgentTypeId };
            var found = false;
            point = baked;
            if (_jitter > 0f)
            {
                // Both values are drawn even when the jittered point is rejected: a seed gives one sequence.
                var spread = grid.CellSize * _jitter;
                var candidate = baked + new Vector3((Next01(random) - 0.5f) * spread, 0f,
                    (Next01(random) - 0.5f) * spread);
                if (NavMesh.SamplePosition(candidate, out var hit, grid.CellSize, query) &&
                    HorizontalDistanceSqr(hit.position, candidate) <= spread * spread && Domain.Contains(hit.position))
                {
                    point = hit.position;
                    found = true;
                }
            }

            // The NavMesh may have changed since the bake: the baked point must still be on it and in the domain.
            if (!found)
            {
                if (!NavMesh.SamplePosition(baked, out var hit, ValidationRadius, query) ||
                    !Domain.Contains(hit.position)) return false;
                point = hit.position;
            }

            return filter == null || filter(ref point);
        }

        private int[] CellsFor(SurfaceGrid grid, int areaMask)
        {
            areaMask &= grid.AreaMask;
            if (_cellsByMask.TryGetValue(areaMask, out var cached) && cached.Version == grid.Version)
                return cached.Cells;

            var cells = new List<int>(grid.PointCount);
            foreach (var cell in grid.OccupiedCells)
                if ((areaMask & (1 << grid.Areas[cell])) != 0)
                    cells.Add(cell);
            // Sorted: the order, and so the samples for a seed, must not depend on the order cells were rebaked in.
            cells.Sort();
            var result = cells.ToArray();
            _cellsByMask[areaMask] = (grid.Version, result);
            return result;
        }

        private void SetGrid(SurfaceGrid? grid, DomainSurfaceData? source)
        {
            _grid = grid;
            _gridSource = source;
            _cellsByMask.Clear();
        }

        private static void WriteData(DomainSurfaceData data, SurfaceGrid grid)
        {
            var points = new List<(int, Vector3, int)>(grid.PointCount);
            for (var cell = 0; cell < grid.CellCount; cell++)
                if (grid.HasPoint(cell))
                    points.Add((cell, grid.Points[cell], grid.Areas[cell]));
            data.Write(grid.Origin, grid.CellSize, grid.SizeX, grid.SizeZ, grid.AgentTypeId, grid.AreaMask,
                grid.DomainHash, points);
        }

        private static int AreaIndex(int mask)
        {
            for (var i = 0; i < 32; i++)
                if ((mask & (1 << i)) != 0)
                    return i;
            return 0;
        }

        private static float HorizontalDistanceSqr(Vector3 a, Vector3 b)
        {
            var dx = a.x - b.x;
            var dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        private static int Next(System.Random? random, int count)
            => random?.Next(count) ?? UnityEngine.Random.Range(0, count);

        private static float Next01(System.Random? random)
            => random != null ? (float)random.NextDouble() : UnityEngine.Random.value;

        /// <summary>Working copy of the baked points: one optional point per cell.</summary>
        private sealed class SurfaceGrid
        {
            public readonly Vector3 Origin;
            public readonly float CellSize;
            public readonly int SizeX;
            public readonly int SizeZ;
            public readonly int AgentTypeId;
            public readonly int AreaMask;
            public readonly int DomainHash;
            public readonly Vector3[] Points;

            /// <summary>NavMesh area index of the cell's point; -1 without a point.</summary>
            public readonly sbyte[] Areas;

            private readonly HashSet<int> _occupied = new();

            public SurfaceGrid(Vector3 origin, float cellSize, int sizeX, int sizeZ, int agentTypeId, int areaMask,
                int domainHash)
            {
                Origin = origin;
                CellSize = cellSize;
                SizeX = sizeX;
                SizeZ = sizeZ;
                AgentTypeId = agentTypeId;
                AreaMask = areaMask;
                DomainHash = domainHash;
                Points = new Vector3[sizeX * sizeZ];
                Areas = new sbyte[sizeX * sizeZ];
                Array.Fill(Areas, (sbyte)-1);
            }

            public int CellCount => Points.Length;
            public int PointCount => _occupied.Count;
            public IEnumerable<int> OccupiedCells => _occupied;

            /// <summary>Changes whenever a point is added, moved or removed.</summary>
            public int Version { get; private set; }

            public static SurfaceGrid From(DomainSurfaceData data)
            {
                var grid = new SurfaceGrid(data.Origin, data.CellSize, Mathf.Max(1, data.SizeX),
                    Mathf.Max(1, data.SizeZ), data.AgentTypeId, data.AreaMask, data.DomainHash);
                for (var i = 0; i < data.PointCount; i++)
                    grid.Set(data.GetCell(i), data.GetPoint(i), data.GetArea(i));
                return grid;
            }

            public bool HasPoint(int cell) => Areas[cell] >= 0;

            public void Set(int cell, Vector3 point, int area)
            {
                Points[cell] = point;
                Areas[cell] = (sbyte)area;
                _occupied.Add(cell);
                Version++;
            }

            public void Clear(int cell)
            {
                if (!_occupied.Remove(cell)) return;
                Areas[cell] = -1;
                Version++;
            }

            public int CellAt(Vector3 position)
            {
                var x = Mathf.FloorToInt((position.x - Origin.x) / CellSize);
                var z = Mathf.FloorToInt((position.z - Origin.z) / CellSize);
                return x < 0 || z < 0 || x >= SizeX || z >= SizeZ ? -1 : z * SizeX + x;
            }

            public Vector3 CellCenter(int cell)
                => Origin + new Vector3((cell % SizeX + 0.5f) * CellSize, 0f, (cell / SizeX + 0.5f) * CellSize);

            public (int MinX, int MinZ, int MaxX, int MaxZ) CellRange(Bounds area)
            {
                var minX = Mathf.Clamp(Mathf.FloorToInt((area.min.x - Origin.x) / CellSize), 0, SizeX - 1);
                var minZ = Mathf.Clamp(Mathf.FloorToInt((area.min.z - Origin.z) / CellSize), 0, SizeZ - 1);
                var maxX = Mathf.Clamp(Mathf.FloorToInt((area.max.x - Origin.x) / CellSize), 0, SizeX - 1);
                var maxZ = Mathf.Clamp(Mathf.FloorToInt((area.max.z - Origin.z) / CellSize), 0, SizeZ - 1);
                return (minX, minZ, maxX, maxZ);
            }
        }

#if UNITY_EDITOR
        [SerializeField] private bool _drawPointsGizmos;

        private const int MaxGizmoPoints = 20000;

        /// <summary>Editor: replaces the data asset reference; the asset itself is written by the Editor tooling.</summary>
        public void Editor_SetData(DomainSurfaceData? data)
        {
            _data = data;
            SetGrid(null, null);
        }

        private void OnValidate() => SetGrid(null, null);

        private void OnDrawGizmosSelected()
        {
            var grid = Grid;
            if (!_drawPointsGizmos || grid == null) return;
            Gizmos.color = new Color(0.2f, 0.7f, 1f, 0.8f);
            var step = Mathf.Max(1, grid.PointCount / MaxGizmoPoints);
            var size = Vector3.one * (grid.CellSize * 0.25f);
            var index = 0;
            foreach (var cell in grid.OccupiedCells)
                if (index++ % step == 0)
                    Gizmos.DrawCube(grid.Points[cell], size);
        }
#endif
    }
}
