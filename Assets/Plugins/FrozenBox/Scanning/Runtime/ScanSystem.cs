using System;
using System.Collections.Generic;
using FrozenBox.Trackers;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace FrozenBox.Scanning
{
    /// <summary>
    /// One scheduler for all entities. Each scanner scans once per category Interval with its own phase, so work is
    /// spread across frames. Jobs own only snapshots; Unity objects stay on the main thread.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class ScanSystem : MonoBehaviour
    {
        // Targets are bucketed by range multiplier: bucket b holds multipliers up to 2^b and gets its own grid query.
        // The last bucket is unbounded and is tested against every scanner without spatial culling.
        private const int UnboundedBucket = 15;
        private const float MinCellSize = 2f;
        private const float MaxCellSize = 256f;
        private const int MaxQueryCells = 512;
        private const int CellCoordinateOffset = 1 << 19;

        private static readonly HashSet<Scanner> Scanners = new();
        private static readonly HashSet<ScanTarget> Targets = new();
        private static readonly Stack<List<Scanner>> ScannerBuffers = new();
        private static ScanSystem _instance = null!;
        private static bool _quitting;
        private static int _phaseSerial;

        private readonly List<Scanner> _scanners = new();
        private readonly List<ScanTarget> _targets = new();
        private readonly Dictionary<ScanCategory, List<Scanner>> _dueScanners = new();
        private readonly List<ScanCategory> _dueCategories = new();
        private readonly Stack<List<Scanner>> _dueListPool = new();
        private readonly List<Scanner> _singleScanner = new(1);
        private readonly Dictionary<ScanCategory, Dictionary<ScanTarget, CachedMultiplier>> _multipliers = new();
        private readonly HashSet<(ScanTarget, ScanCategory)> _trackerWarnings = new();

        private readonly List<Scanner> _categoryScanners = new();
        private readonly List<Vector3> _rayOrigins = new();
        private readonly List<PhysicsScene> _scannerPhysics = new();
        private readonly List<ScanTarget> _categoryTargets = new();
        private readonly List<int> _targetBuckets = new();

        private readonly Dictionary<IScanRangeModifierSource, float> _environmentMultipliers = new();

        // Tracker positions are captured lazily, once per category target and batch: [start, start + count).
        private readonly List<Vector3> _trackerPositions = new();
        private readonly List<int> _trackerStarts = new();
        private readonly List<int> _trackerCounts = new();
        private readonly List<Pair> _pairs = new();
        private readonly List<int> _rayPairs = new();
        private readonly List<HashSet<ScanTarget>> _visible = new();

        // Spatial hash of category targets, rebuilt per batch.
        private readonly Dictionary<long, CellRange> _cells = new();
        private readonly List<int>[] _bucketTargets = CreateBuckets();
        private long[] _cellKeys = Array.Empty<long>();
        private int[] _cellItems = Array.Empty<int>();
        private int[] _targetStamps = Array.Empty<int>();
        private float _inverseCellSize = 1f;

        // Ray resolution, indexed like _commands.
        private readonly List<bool> _rayBlocked = new();
        private readonly List<Vector3> _rayHitPoints = new();
        private readonly List<int> _pendingRays = new();
        private readonly List<int> _nextPendingRays = new();

        private bool _processing;
        private bool _updating;

        // Persistent capacity is reused between categories and ticks. Nothing outlives RunBatch's Complete calls.
        private NativeList<ScanShapeSnapshot> _shapes;
        private NativeList<ScannerSnapshot> _scannerData;
        private NativeList<TargetSnapshot> _targetData;
        private NativeList<Candidate> _candidates;
        private NativeList<byte> _inside;
        private NativeList<RaycastCommand> _commands;
        private NativeList<RaycastCommand> _retryCommands;
        private NativeList<RaycastHit> _hits;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterLoadedEntities()
        {
            // The single static reset point, which also covers entering Play Mode with domain reload disabled.
            Scanners.Clear();
            Targets.Clear();
            _phaseSerial = 0;
            _quitting = false;
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
            _instance = FindAnyObjectByType<ScanSystem>();
            if (_instance != null) _instance.ResetCaches();
            foreach (var scanner in FindObjectsByType<Scanner>())
            {
                if (!scanner.isActiveAndEnabled) continue;
                scanner.ClearResults();
                scanner.HasScanSchedule = false;
                Register(scanner);
            }

            foreach (var target in FindObjectsByType<ScanTarget>())
                if (target.isActiveAndEnabled)
                    Register(target);
        }

        private static void EnsureInstance(ScanSystem? excluded = null)
        {
            if (_instance != null || !Application.isPlaying) return;
            // A system being destroyed is still discoverable inside its own OnDestroy.
            foreach (var existing in FindObjectsByType<ScanSystem>())
                if (existing != excluded)
                {
                    _instance = existing;
                    return;
                }

            var host = new GameObject("Scan System");
            _instance = host.AddComponent<ScanSystem>();
            DontDestroyOnLoad(host);
        }

        internal static void Register(Scanner scanner)
        {
            if (!Application.isPlaying) return;
            Scanners.Add(scanner);
            EnsureInstance();
        }

        internal static void Register(ScanTarget target)
        {
            if (!Application.isPlaying) return;
            Targets.Add(target);
            EnsureInstance();
        }

        internal static void Unregister(Scanner scanner)
        {
            Scanners.Remove(scanner);
            // A re-enabled scanner gets a fresh phase instead of an immediate catch-up scan.
            scanner.HasScanSchedule = false;
        }

        internal static void Unregister(ScanTarget target)
        {
            Targets.Remove(target);
            if (_instance != null) _instance.ForgetTarget(target);
            // Callbacks may disable other scanners or targets; iterate a stable snapshot.
            // Nested calls from those callbacks take their own pooled buffer.
            var scanners = ScannerBuffers.Count > 0 ? ScannerBuffers.Pop() : new List<Scanner>();
            try
            {
                scanners.AddRange(Scanners);
                foreach (var scanner in scanners)
                    if (scanner != null)
                        scanner.Forget(target);
            }
            finally
            {
                scanners.Clear();
                ScannerBuffers.Push(scanners);
            }
        }

        /// <summary>
        /// Rescans every scanner of the category right away, with fresh target multipliers. Ignored when called from
        /// scan callbacks, while the system is disabled, or before any scanner or target was registered.
        /// </summary>
        public static void ScanNow(ScanCategory category)
        {
            var system = _instance;
            if (system == null || !system.CanRunNow || category == null || !category.IsValid) return;
            var scanners = system.RentDueList();
            try
            {
                foreach (var scanner in Scanners)
                    if (scanner != null && scanner.Category == category)
                        scanners.Add(scanner);
                if (scanners.Count == 0) return;
                system._targets.Clear();
                system._targets.AddRange(Targets);
                system.RunBatch(category, scanners, system._targets);
            }
            finally
            {
                system.ReturnDueList(scanners);
            }
        }

        /// <summary>Rescans one scanner right away, with fresh target multipliers. Same guards as <see cref="ScanNow(ScanCategory)"/>.</summary>
        internal static void ScanNow(Scanner scanner)
        {
            var system = _instance;
            if (system == null || !system.CanRunNow || scanner == null || scanner.Category == null
                || !scanner.Category.IsValid || !Scanners.Contains(scanner)) return;
            system._singleScanner.Clear();
            system._singleScanner.Add(scanner);
            system._targets.Clear();
            system._targets.AddRange(Targets);
            try
            {
                system.RunBatch(scanner.Category, system._singleScanner, system._targets);
            }
            finally
            {
                system._singleScanner.Clear();
            }
        }

        private bool CanRunNow => isActiveAndEnabled && !_processing && !_updating;

        private static void OnQuitting() => _quitting = true;

        private static List<int>[] CreateBuckets()
        {
            var buckets = new List<int>[UnboundedBucket + 1];
            for (var i = 0; i < buckets.Length; i++) buckets[i] = new List<int>();
            return buckets;
        }

        private void Awake()
        {
            if (_instance != null) return;
            _instance = this;
            if (!Application.isPlaying) return;
            // Persistent scanners outlive scene loads, so the scheduler must as well.
            if (transform.parent == null) DontDestroyOnLoad(gameObject);
            else
                Debug.LogWarning("ScanSystem is not a root object and will be destroyed with its scene. "
                                 + "A replacement is created automatically while scanners or targets remain.", this);
        }

        private void LateUpdate()
        {
            if (_instance != this || _processing) return;
            _updating = true;
            try
            {
                Tick();
            }
            finally
            {
                _updating = false;
            }
        }

        private void Tick()
        {
            _scanners.Clear();
            _scanners.AddRange(Scanners);
            _targets.Clear();
            _targets.AddRange(Targets);
            // Paused game time freezes every category, including those with a zero interval.
            var paused = Time.timeScale <= 0f;
            var now = Time.timeAsDouble;
            foreach (var scanner in _scanners)
            {
                if (scanner == null) continue;
                if (!scanner.HasScanPermission)
                {
                    scanner.ClearResults();
                    scanner.HasScanSchedule = false;
                    continue;
                }

                scanner.PruneResults();
                // Lost trackers clear existing results at once; idle scanners are checked when they are due.
                if (scanner.VisibleTargets.Count > 0 && !scanner.CanScan)
                {
                    scanner.ClearResults();
                    continue;
                }

                if (paused) continue;
                var category = scanner.Category;
                var interval = category.Interval;
                if (!scanner.HasScanSchedule)
                {
                    scanner.HasScanSchedule = true;
                    scanner.NextScanTime = now + NextPhase() * interval;
                }

                if (now < scanner.NextScanTime) continue;
                // After a long hitch skip the missed slots but keep the phase, so scanners do not realign into one frame.
                scanner.NextScanTime += interval;
                if (scanner.NextScanTime <= now)
                    scanner.NextScanTime = interval > 0f
                        ? scanner.NextScanTime + (Math.Floor((now - scanner.NextScanTime) / interval) + 1d) * interval
                        : now;
                if (!_dueScanners.TryGetValue(category, out var due))
                {
                    due = RentDueList();
                    _dueScanners.Add(category, due);
                    _dueCategories.Add(category);
                }

                due.Add(scanner);
            }

            try
            {
                foreach (var category in _dueCategories)
                    RunBatchCore(category, _dueScanners[category], _targets, false);
            }
            finally
            {
                foreach (var category in _dueCategories) ReturnDueList(_dueScanners[category]);
                _dueScanners.Clear();
                _dueCategories.Clear();
            }
        }

        // Golden-ratio sequence: consecutive scanners get well-spread phases in [0, 1).
        private static double NextPhase() => _phaseSerial++ * 0.6180339887498949 % 1.0;

        private List<Scanner> RentDueList() => _dueListPool.Count > 0 ? _dueListPool.Pop() : new List<Scanner>();

        private void ReturnDueList(List<Scanner> list)
        {
            list.Clear();
            _dueListPool.Push(list);
        }

        /// <summary>Scans the given scanners now with freshly evaluated target multipliers.</summary>
        internal void RunBatch(ScanCategory category, IReadOnlyList<Scanner> scanners,
            IReadOnlyList<ScanTarget> targets)
            => RunBatchCore(category, scanners, targets, true);

        private void RunBatchCore(ScanCategory category, IReadOnlyList<Scanner> scanners,
            IReadOnlyList<ScanTarget> targets,
            bool refreshMultipliers)
        {
            if (_processing) return;
            _processing = true;
            try
            {
                Process(category, scanners, targets, refreshMultipliers);
            }
            finally
            {
                _processing = false;
            }
        }

        private void ResetCaches()
        {
            _multipliers.Clear();
            _trackerWarnings.Clear();
        }

        private void ForgetTarget(ScanTarget target)
        {
            foreach (var cache in _multipliers.Values) cache.Remove(target);
            if (_trackerWarnings.Count > 0) _trackerWarnings.RemoveWhere(entry => entry.Item1 == target);
        }

        private void InitializeBuffers()
        {
            if (_shapes.IsCreated) return;
            _shapes = new NativeList<ScanShapeSnapshot>(16, Allocator.Persistent);
            _scannerData = new NativeList<ScannerSnapshot>(16, Allocator.Persistent);
            _targetData = new NativeList<TargetSnapshot>(64, Allocator.Persistent);
            _candidates = new NativeList<Candidate>(256, Allocator.Persistent);
            _inside = new NativeList<byte>(256, Allocator.Persistent);
            _commands = new NativeList<RaycastCommand>(64, Allocator.Persistent);
            _retryCommands = new NativeList<RaycastCommand>(16, Allocator.Persistent);
            _hits = new NativeList<RaycastHit>(256, Allocator.Persistent);
        }

        private void Process(ScanCategory category, IReadOnlyList<Scanner> scanners, IReadOnlyList<ScanTarget> targets,
            bool refreshMultipliers)
        {
            InitializeBuffers();
            _categoryScanners.Clear();
            _rayOrigins.Clear();
            _scannerPhysics.Clear();
            _categoryTargets.Clear();
            _targetBuckets.Clear();
            // Process handles one category; keep each network world's environment independent.
            _environmentMultipliers.Clear();
            _shapes.Clear();
            _scannerData.Clear();
            _targetData.Clear();
            _candidates.Clear();
            _commands.Clear();
            _pairs.Clear();
            _rayPairs.Clear();
            _trackerPositions.Clear();
            _trackerStarts.Clear();
            _trackerCounts.Clear();

            // Each tracker is captured once per scanner and batch.
            foreach (var scanner in scanners)
            {
                if (scanner == null || scanner.Category != category) continue;
                scanner.BeginRayGizmos();
                var rayOrigin = default(ValueTracker);
                if (!scanner.HasScanPermission || !scanner.TryGetOrigin(out var origin)
                                               || (category.RequireRaycasts && !scanner.TryGetRayOrigin(out rayOrigin)))
                {
                    scanner.ClearResults();
                    continue;
                }

                var start = _shapes.Length;
                foreach (var shape in scanner.Shapes)
                    if (shape != null && shape.TrySnapshot(origin, out var snapshot))
                        _shapes.Add(snapshot);
                var rangeMultiplier = 1f;
                var environment = scanner.RangeSource;
                if (environment != null && !_environmentMultipliers.TryGetValue(environment, out rangeMultiplier))
                {
                    rangeMultiplier = environment.ScannerMultiplier(category);
                    _environmentMultipliers.Add(environment, rangeMultiplier);
                }

                _scannerData.Add(new ScannerSnapshot
                {
                    Start = start, Count = _shapes.Length - start,
                    Layers = scanner.TargetLayers, RangeMultiplier = rangeMultiplier
                });
                _categoryScanners.Add(scanner);
                _rayOrigins.Add(rayOrigin.PositionValue);
                _scannerPhysics.Add(scanner.gameObject.scene.GetPhysicsScene());
                if (_visible.Count < _categoryScanners.Count) _visible.Add(new HashSet<ScanTarget>());
                _visible[_categoryScanners.Count - 1].Clear();
            }

            if (_categoryScanners.Count > 0)
            {
                var now = Time.timeAsDouble;
                foreach (var target in targets)
                {
                    if (target == null || !target.IsScannable || !target.Accepts(category)
                        || !target.TryGetAnchor(out var anchor)
                        || !TryGetMultiplier(category, target, now, refreshMultipliers, out var multiplier)) continue;
                    _categoryTargets.Add(target);
                    _targetBuckets.Add(BucketOf(multiplier));
                    _trackerStarts.Add(-1);
                    _trackerCounts.Add(0);
                    _targetData.Add(new TargetSnapshot
                    {
                        Position = anchor.PositionValue, Layer = target.gameObject.layer,
                        RangeMultiplier = multiplier
                    });
                }
            }

            if (_categoryTargets.Count > 0)
            {
                BuildGrid();
                CollectCandidates();
            }

            _inside.ResizeUninitialized(_candidates.Length);
            if (_candidates.Length > 0)
            {
                new ShapeJob
                {
                    Shapes = _shapes.AsArray(), Scanners = _scannerData.AsArray(), Targets = _targetData.AsArray(),
                    Candidates = _candidates.AsArray(), Inside = _inside.AsArray()
                }.Schedule(_candidates.Length, 64).Complete();
            }

            for (var c = 0; c < _candidates.Length; c++)
            {
                if (_inside[c] == 0) continue;
                var candidate = _candidates[c];
                var s = candidate.Scanner;
                var t = candidate.Target;
                var scanner = _categoryScanners[s];
                var target = _categoryTargets[t];
                if (target.transform.IsChildOf(scanner.EntityRoot)
                    || target.gameObject.scene.GetPhysicsScene() != _scannerPhysics[s]) continue;
                if (!category.RequireRaycasts)
                {
                    _visible[s].Add(target);
                    continue;
                }

                GetTrackerPositions(t, target, out var trackerStart, out var trackerCount);
                if (trackerCount < target.RequiredVisibleTrackers)
                {
                    WarnMissingTrackers(target, category);
                    continue;
                }

                var origin = _rayOrigins[s];
                var physics = _scannerPhysics[s];
                var pairIndex = _pairs.Count;
                var pair = new Pair { Scanner = s, Target = t, Required = target.RequiredVisibleTrackers };
                for (var i = trackerStart; i < trackerStart + trackerCount; i++)
                {
                    var position = _trackerPositions[i];
                    var delta = position - origin;
                    var distance = delta.magnitude;
                    if (distance <= 1e-5f)
                    {
                        pair.Visible++;
                        scanner.RecordRayGizmo(target, origin, position, false, position);
                        continue;
                    }

                    _commands.Add(new RaycastCommand(physics, origin, delta / distance,
                        new QueryParameters(category.Obstacles, false, category.HitTriggers, false), distance));
                    _rayPairs.Add(pairIndex);
                }

                _pairs.Add(pair);
            }

            RunRays();
            foreach (var pair in _pairs)
                if (pair.Visible >= pair.Required)
                    _visible[pair.Scanner].Add(_categoryTargets[pair.Target]);

            // Callbacks run only from here on; an earlier ClearResults may have run callbacks of rejected scanners.
            for (var s = 0; s < _categoryScanners.Count; s++)
            {
                var scanner = _categoryScanners[s];
                if (scanner == null || !scanner.HasScanPermission || scanner.Category != category) continue;
                _visible[s].RemoveWhere(target => target == null || !target.Available);
                scanner.CompleteRayGizmos(_visible[s]);
                scanner.Publish(_visible[s]);
            }
        }

        /// <summary>Evaluates the target's modifier chain at most once per category interval, unless a fresh value is forced.</summary>
        private bool TryGetMultiplier(ScanCategory category, ScanTarget target, double now, bool refresh,
            out float multiplier)
        {
            if (!_multipliers.TryGetValue(category, out var cache))
            {
                cache = new Dictionary<ScanTarget, CachedMultiplier>();
                _multipliers.Add(category, cache);
            }

            var interval = category.Interval;
            var hasValue = cache.TryGetValue(target, out var cached);
            if (refresh || interval <= 0f || !hasValue || now >= cached.NextRefresh)
            {
                cached.Valid = target.TryGetRangeMultiplier(category, out cached.Value);
                // New targets get a spread first refresh; later refreshes keep that phase.
                cached.NextRefresh =
                    hasValue ? Math.Max(cached.NextRefresh + interval, now) : now + NextPhase() * interval;
                cache[target] = cached;
            }

            multiplier = cached.Value;
            return cached.Valid;
        }

        private static int BucketOf(float multiplier)
        {
            var bucket = 0;
            var bound = 1f;
            while (multiplier > bound && bucket < UnboundedBucket)
            {
                bucket++;
                bound *= 2f;
            }

            return bucket;
        }

        private void BuildGrid()
        {
            var cellSize = MinCellSize;
            for (var s = 0; s < _scannerData.Length; s++)
            {
                var scanner = _scannerData[s];
                for (var i = scanner.Start; i < scanner.Start + scanner.Count; i++)
                {
                    _shapes[i].GetBounds(scanner.RangeMultiplier, out var min, out var max);
                    var size = max - min;
                    var extent = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * 0.5f;
                    if (float.IsFinite(extent)) cellSize = Mathf.Max(cellSize, extent);
                }
            }

            _inverseCellSize = 1f / Mathf.Min(cellSize, MaxCellSize);

            var count = _categoryTargets.Count;
            if (_cellKeys.Length < count)
            {
                var capacity = Mathf.NextPowerOfTwo(count);
                _cellKeys = new long[capacity];
                _cellItems = new int[capacity];
                _targetStamps = new int[capacity];
            }

            foreach (var bucket in _bucketTargets) bucket.Clear();
            var cells = 0;
            for (var t = 0; t < count; t++)
            {
                var bucket = _targetBuckets[t];
                _bucketTargets[bucket].Add(t);
                if (bucket == UnboundedBucket) continue;
                var position = _targetData[t].Position;
                _cellKeys[cells] = CellKey(bucket, Cell(position.x), Cell(position.y), Cell(position.z));
                _cellItems[cells] = t;
                cells++;
            }

            Array.Sort(_cellKeys, _cellItems, 0, cells);
            _cells.Clear();
            for (var i = 0; i < cells;)
            {
                var key = _cellKeys[i];
                var start = i;
                while (i < cells && _cellKeys[i] == key) i++;
                _cells.Add(key, new CellRange { Start = start, Count = i - start });
            }

            Array.Clear(_targetStamps, 0, count);
        }

        private void CollectCandidates()
        {
            for (var s = 0; s < _scannerData.Length; s++)
            {
                var scanner = _scannerData[s];
                if (scanner.Count == 0) continue;
                for (var bucket = 0; bucket < UnboundedBucket; bucket++)
                {
                    var bucketTargets = _bucketTargets[bucket];
                    if (bucketTargets.Count == 0) continue;
                    // A conservative query: every target of this bucket has a multiplier of at most 2^bucket.
                    var bound = (1 << bucket) * scanner.RangeMultiplier;
                    for (var i = scanner.Start; i < scanner.Start + scanner.Count; i++)
                    {
                        _shapes[i].GetBounds(bound, out var min, out var max);
                        int x0 = Cell(min.x), y0 = Cell(min.y), z0 = Cell(min.z);
                        int x1 = Cell(max.x), y1 = Cell(max.y), z1 = Cell(max.z);
                        var queryCells = (long)(x1 - x0 + 1) * (y1 - y0 + 1) * (z1 - z0 + 1);
                        if (queryCells > Math.Min(MaxQueryCells, bucketTargets.Count))
                        {
                            // Walking the cells would cost more than testing the whole bucket.
                            foreach (var t in bucketTargets) AddCandidate(s, t, scanner.Layers);
                            break;
                        }

                        for (var x = x0; x <= x1; x++)
                        for (var y = y0; y <= y1; y++)
                        for (var z = z0; z <= z1; z++)
                        {
                            if (!_cells.TryGetValue(CellKey(bucket, x, y, z), out var range)) continue;
                            for (var k = range.Start; k < range.Start + range.Count; k++)
                                AddCandidate(s, _cellItems[k], scanner.Layers);
                        }
                    }
                }

                foreach (var t in _bucketTargets[UnboundedBucket]) AddCandidate(s, t, scanner.Layers);
            }
        }

        private void AddCandidate(int scanner, int target, int layers)
        {
            // Stamps deduplicate targets reached through several shapes or cells of one scanner.
            if (_targetStamps[target] == scanner + 1) return;
            _targetStamps[target] = scanner + 1;
            if ((layers & (1 << _targetData[target].Layer)) == 0) return;
            _candidates.Add(new Candidate { Scanner = scanner, Target = target });
        }

        private int Cell(float coordinate)
        {
            var cell = Mathf.FloorToInt(coordinate * _inverseCellSize);
            return Mathf.Clamp(cell, 1 - CellCoordinateOffset, CellCoordinateOffset - 1);
        }

        private static long CellKey(int bucket, int x, int y, int z)
            => ((long)bucket << 60) | ((long)(x + CellCoordinateOffset) << 40)
                                    | ((long)(y + CellCoordinateOffset) << 20) | (long)(z + CellCoordinateOffset);

        private void GetTrackerPositions(int targetIndex, ScanTarget target, out int start, out int count)
        {
            start = _trackerStarts[targetIndex];
            if (start < 0)
            {
                start = _trackerPositions.Count;
                _trackerStarts[targetIndex] = start;
                _trackerCounts[targetIndex] = target.AppendTrackerPositions(_trackerPositions);
            }

            count = _trackerCounts[targetIndex];
        }

        private void WarnMissingTrackers(ScanTarget target, ScanCategory category)
        {
            // Only a configuration that can never pass is reported, not trackers that are briefly invalid.
            if (target.ConfiguredTrackerCount >= target.RequiredVisibleTrackers ||
                !_trackerWarnings.Add((target, category))) return;
            Debug.LogWarning($"ScanTarget '{target.name}' is inside a '{category.name}' scan area but has "
                             + $"{target.ConfiguredTrackerCount} trackers while {target.RequiredVisibleTrackers} must be visible, "
                             + "so this category never detects it. Add trackers or lower Required Visible Trackers.",
                target);
        }

        private void RunRays()
        {
            var count = _commands.Length;
            if (count == 0) return;
            _rayBlocked.Clear();
            _rayHitPoints.Clear();
            _pendingRays.Clear();
            for (var i = 0; i < count; i++)
            {
                _rayBlocked.Add(false);
                _rayHitPoints.Add(Vector3.zero);
                _pendingRays.Add(i);
            }

            var maxHits = 4;
            var firstPass = true;
            while (_pendingRays.Count > 0)
            {
                var commands = _commands;
                if (!firstPass)
                {
                    // Only rays whose hit buffer filled up are cast again, with a larger buffer.
                    _retryCommands.Clear();
                    foreach (var index in _pendingRays) _retryCommands.Add(_commands[index]);
                    commands = _retryCommands;
                }

                _hits.ResizeUninitialized(checked(commands.Length * maxHits));
                RaycastCommand.ScheduleBatch(commands.AsArray(), _hits.AsArray(), 32, maxHits).Complete();

                _nextPendingRays.Clear();
                for (var slot = 0; slot < _pendingRays.Count; slot++)
                {
                    var index = _pendingRays[slot];
                    var pair = _pairs[_rayPairs[index]];
                    var scanner = _categoryScanners[pair.Scanner];
                    var target = _categoryTargets[pair.Target];
                    var capture = scanner.CaptureRayGizmos;
                    var blocked = false;
                    var full = true;
                    var nearestDistance = float.PositiveInfinity;
                    var hitPoint = Vector3.zero;
                    for (var h = 0; h < maxHits; h++)
                    {
                        var hit = _hits[slot * maxHits + h];
                        var collider = hit.collider;
                        if (collider == null)
                        {
                            full = false;
                            break;
                        }

                        if (collider.transform.IsChildOf(scanner.EntityRoot)
                            || collider.transform.IsChildOf(target.ColliderRoot)) continue;
                        blocked = true;
                        // Hits are unordered: without diagnostics the first obstacle settles the ray.
                        if (!capture) break;
                        if (hit.distance < nearestDistance)
                        {
                            nearestDistance = hit.distance;
                            hitPoint = hit.point;
                        }
                    }

                    // Never silently drop occluders in dense scenes: a full buffer may hide one.
                    if (full && (!blocked || capture))
                    {
                        _nextPendingRays.Add(index);
                        continue;
                    }

                    _rayBlocked[index] = blocked;
                    _rayHitPoints[index] = hitPoint;
                }

                _pendingRays.Clear();
                _pendingRays.AddRange(_nextPendingRays);
                maxHits = checked(maxHits * 2);
                firstPass = false;
            }

            for (var i = 0; i < count; i++)
            {
                var pairIndex = _rayPairs[i];
                var pair = _pairs[pairIndex];
                if (!_rayBlocked[i]) pair.Visible++;
                var command = _commands[i];
                _categoryScanners[pair.Scanner].RecordRayGizmo(_categoryTargets[pair.Target], command.from,
                    command.from + command.direction * command.distance, _rayBlocked[i], _rayHitPoints[i]);
                _pairs[pairIndex] = pair;
            }
        }

        private void OnDisable() => DisposeBuffers();

        private void OnDestroy()
        {
            // A disabled system skips OnDisable here; release anything RunBatch allocated since.
            DisposeBuffers();
            if (_instance != this) return;
            _instance = null!;
            // Keep scanning alive when the scheduler is destroyed under registered entities.
            if (!_quitting && Application.isPlaying && (Scanners.Count > 0 || Targets.Count > 0)) EnsureInstance(this);
        }

        private void DisposeBuffers()
        {
            // Every job is completed in Process, so buffers are safe to release here.
            if (!_shapes.IsCreated) return;
            _shapes.Dispose();
            _scannerData.Dispose();
            _targetData.Dispose();
            _candidates.Dispose();
            _inside.Dispose();
            _commands.Dispose();
            _retryCommands.Dispose();
            _hits.Dispose();
        }

        private struct Pair
        {
            public int Scanner, Target, Required, Visible;
        }

        private struct CellRange
        {
            public int Start, Count;
        }

        private struct CachedMultiplier
        {
            public bool Valid;
            public float Value;
            public double NextRefresh;
        }

        private struct Candidate
        {
            public int Scanner, Target;
        }

        private struct ScannerSnapshot
        {
            public int Start, Count, Layers;
            public float RangeMultiplier;
        }

        private struct TargetSnapshot
        {
            public Vector3 Position;
            public int Layer;
            public float RangeMultiplier;
        }

        [BurstCompile]
        private struct ShapeJob : IJobParallelFor
        {
            // Qualify the Jobs attribute to avoid FrozenBox.ReadOnlyAttribute (Inspector only).
            [Unity.Collections.ReadOnly] public NativeArray<ScanShapeSnapshot> Shapes;
            [Unity.Collections.ReadOnly] public NativeArray<ScannerSnapshot> Scanners;
            [Unity.Collections.ReadOnly] public NativeArray<TargetSnapshot> Targets;
            [Unity.Collections.ReadOnly] public NativeArray<Candidate> Candidates;
            [WriteOnly] public NativeArray<byte> Inside;

            public void Execute(int index)
            {
                var candidate = Candidates[index];
                var scanner = Scanners[candidate.Scanner];
                var target = Targets[candidate.Target];
                Inside[index] = 0;
                var multiplier = target.RangeMultiplier * scanner.RangeMultiplier;
                for (var i = scanner.Start; i < scanner.Start + scanner.Count; i++)
                {
                    if (!Shapes[i].ContainsScaled(target.Position, multiplier)) continue;
                    Inside[index] = 1;
                    return;
                }
            }
        }
    }
}