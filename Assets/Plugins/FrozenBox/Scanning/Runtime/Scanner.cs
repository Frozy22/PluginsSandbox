using System;
using System.Collections.Generic;
#if HAS_NETCODE_GO
using Unity.Netcode;
#endif
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using FrozenBox.Trackers;

namespace FrozenBox.Scanning
{
    /// <summary>Which peer runs a scanner while a NetworkManager is listening. New values go last: the enum is serialized.</summary>
    public enum ScanAuthority
    {
        /// <summary>The server or host only.</summary>
        Server,

        /// <summary>The owner of the parent NetworkObject only.</summary>
        Owner,

        /// <summary>Every connected peer.</summary>
        EveryPeer,

        /// <summary>The peer with authority over the parent NetworkObject (server in client-server, owner in distributed authority).</summary>
        Authority,
    }

    /// <summary>Add several components for independent categories, e.g. sight and scent.</summary>
    // Behavior Graph blackboards store BlackboardVariable<Scanner> with the assembly-qualified name.
    [MovedFrom(false, sourceNamespace: "FrozenBox.Scanning", sourceAssembly: "Assembly-CSharp")]
    public sealed class Scanner : MonoBehaviour
    {
        [SerializeField] private ScanCategory _category = null!;

        [SerializeReference, SerializeReferenceDropdown]
        private ScanShape[] _shapes = { new SphereScanShape() };

        [SerializeReference, SerializeReferenceDropdown]
        private ITrackerWrapper? _originTracker;

        [SerializeReference, SerializeReferenceDropdown]
        private ITrackerWrapper? _rayOriginTracker;

        [SerializeField] private LayerMask _targetLayers = ~0;
        [SerializeField] private ScanAuthority _authority = ScanAuthority.Server;

        [Tooltip("Defaults to this transform. Used to ignore this entity and its own colliders.")] [SerializeField]
        private Transform _entityRoot = null!;

        [Header("Gizmos")] [SerializeField] private bool _showScanShapes = true;

        [Tooltip(
            "Also draw the effective scan area for targets selected together with this scanner, using their current range multipliers.")]
        [SerializeField]
        private bool _showSelectedTargetRanges = true;

        [SerializeField] private bool _showVisibleTargets = true;
        [SerializeField] private bool _showTargetLabels = true;
        [SerializeField] private bool _showRangeLabels = true;
        [SerializeField] private bool _showTrackers = true;

        [Tooltip(
            "Show the last scan's rays. Category color indicates visibility; red indicates rejection and orange an obstruction.")]
        [SerializeField]
        private bool _showRaycasts;

#if UNITY_EDITOR
        private readonly List<RayGizmo> _rayGizmos = new();
        private struct RayGizmo
        {
            public ScanTarget Target;
            public Vector3 From, To, HitPoint;
            public bool Blocked, TargetVisible;
        }
#endif

#if HAS_NETCODE_GO
        private NetworkObject _networkObject = null!;
        private NetworkManager? _rangeSourceManager;
        private IScanRangeModifierSource? _rangeSource;
#endif
        private readonly HashSet<ScanTarget> _visible = new();
        private readonly List<ScanTarget> _removed = new();
        private readonly List<ScanTarget> _added = new();
        private readonly List<ScanTarget> _clearing = new();
        private bool _clearingBusy;
        public ScanCategory Category => _category;

        /// <summary>
        /// The <see cref="IScanRangeModifierSource"/> component on the NetworkManager of this scanner's spawned
        /// NetworkObject, or null. Always null without Netcode for GameObjects.
        /// </summary>
        internal IScanRangeModifierSource? RangeSource
        {
            get
            {
#if HAS_NETCODE_GO
                if (_networkObject == null || !_networkObject.IsSpawned) return null;
                var manager = _networkObject.NetworkManager;
                if (manager == null) return null;
                // A missing source is cached as well; it is looked up again only for another manager.
                if (_rangeSourceManager != manager)
                {
                    _rangeSourceManager = manager;
                    _rangeSource = manager.GetComponent<IScanRangeModifierSource>();
                }

                return _rangeSource is UnityEngine.Object source && source == null ? null : _rangeSource;
#else
                return null;
#endif
            }
        }

        /// <summary>Range multiplier of the environment (<see cref="RangeSource"/>) for this scanner's category; 1 without a source.</summary>
        public float EnvironmentRangeMultiplier
        {
            get
            {
                var source = RangeSource;
                return source != null ? source.ScannerMultiplier(_category) : 1f;
            }
        }

        // Boxed once: the fallback reads this transform live, so caching it changes no tracker data.
        private ITracker? _defaultOrigin;

        public ITracker Origin => _originTracker != null
            ? _originTracker.Tracker
            : _defaultOrigin ??= new TransformTracker { Transform = transform };

        public Transform EntityRoot => _entityRoot != null ? _entityRoot
#if HAS_NETCODE_GO
            : _networkObject != null ? _networkObject.transform
#endif
            : transform;

        private ITracker RayOrigin => _rayOriginTracker != null ? _rayOriginTracker.Tracker : Origin;

        /// <summary>Captures the scan origin; false while its tracker is invalid.</summary>
        public bool TryGetOrigin(out ValueTracker pose) => ScanTrackerUtility.TryCapture(Origin, out pose);
        internal bool TryGetRayOrigin(out ValueTracker pose) => ScanTrackerUtility.TryCapture(RayOrigin, out pose);
        public IReadOnlyCollection<ScanTarget> VisibleTargets => _visible;
        public event Action<ScanTarget>? TargetEntered;
        public event Action<ScanTarget>? TargetExited;
        public event Action? ScanCompleted;
        internal int TargetLayers => _targetLayers.value;
        public IReadOnlyList<ScanShape> Shapes => _shapes;

        internal bool CaptureRayGizmos
        {
            get
            {
#if UNITY_EDITOR
                return _showRaycasts;
#else
                return false;
#endif
            }
        }

        // Scheduling state owned by ScanSystem: each scanner scans once per category interval with its own phase.
        internal double NextScanTime;
        internal bool HasScanSchedule;

        /// <summary>Permission and trackers: everything a scan needs. Captures the origin trackers.</summary>
        public bool CanScan => HasScanPermission && TryGetOrigin(out _)
                                                 && (!_category.RequireRaycasts || TryGetRayOrigin(out _));

        /// <summary>
        /// Cheap part of <see cref="CanScan"/> without tracker captures: enabled, configured, spawned and authorized.
        /// Without Netcode for GameObjects only enabled and configured.
        /// </summary>
        internal bool HasScanPermission
        {
            get
            {
                if (!isActiveAndEnabled || _category == null || !_category.IsValid) return false;
#if !HAS_NETCODE_GO
                return true;
#else
                if (_networkObject != null && !_networkObject.IsSpawned) return false;
                var manager = _networkObject != null ? _networkObject.NetworkManager : NetworkManager.Singleton;
                if (manager == null || !manager.IsListening) return true;
                return _authority switch
                {
                    ScanAuthority.EveryPeer => true,
                    ScanAuthority.Server => _networkObject != null && manager.IsServer,
                    ScanAuthority.Owner => _networkObject != null && _networkObject.IsOwner,
                    ScanAuthority.Authority => _networkObject != null && _networkObject.HasAuthority,
                    _ => false,
                };
#endif
            }
        }

        public bool IsVisible(ScanTarget target) => target != null && _visible.Contains(target);

        /// <summary>
        /// Rescans only this scanner right away, with fresh target multipliers, instead of waiting for its next slot.
        /// Ignored when called from scan callbacks.
        /// </summary>
        public void ScanNow() => ScanSystem.ScanNow(this);

        internal void Publish(HashSet<ScanTarget> next)
        {
            _removed.Clear();
            foreach (var target in _visible)
                if (!next.Contains(target))
                    _removed.Add(target!);
            foreach (var target in _removed)
            {
                _visible.Remove(target);
            }

            // Publish is not reentrant: ScanSystem.RunBatch ignores calls made from these callbacks.
            _added.Clear();
            foreach (var target in next)
                if (target != null && target.Available && _visible.Add(target))
                    _added.Add(target);
            foreach (var target in _removed) Notify(TargetExited, target);
            // Callbacks can disable this scanner or change authority; trackers were checked once for this batch.
            foreach (var target in _added)
                if (HasScanPermission && target != null && target.Available && _visible.Contains(target))
                    Notify(TargetEntered, target);
            if (!HasScanPermission)
            {
                ClearResults();
                return;
            }

            if (ScanCompleted == null) return;
            foreach (Action callback in ScanCompleted.GetInvocationList())
                try
                {
                    callback();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                }
        }

        private void Notify(Action<ScanTarget>? callbacks, ScanTarget target)
        {
            if (callbacks == null) return;
            foreach (Action<ScanTarget> callback in callbacks.GetInvocationList())
                try
                {
                    callback(target);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                }
        }

        internal void Forget(ScanTarget target)
        {
#if UNITY_EDITOR
            _rayGizmos.RemoveAll(ray => ray.Target == target);
#endif
            if (_visible.Remove(target)) Notify(TargetExited, target);
        }

        internal void PruneResults()
        {
            _removed.Clear();
            foreach (var target in _visible)
                if (target == null || !target.Available)
                    _removed.Add(target!);
            foreach (var target in _removed) Forget(target);
        }

        internal void ClearResults()
        {
            BeginRayGizmos();
            if (_visible.Count == 0) return;
            // A TargetExited callback may refill and clear this scanner again; only the outer call uses the shared buffer.
            var previous = _clearingBusy ? new List<ScanTarget>(_visible.Count) : _clearing;
            var ownsBuffer = !_clearingBusy;
            _clearingBusy = true;
            try
            {
                previous.Clear();
                previous.AddRange(_visible);
                _visible.Clear();
                foreach (var target in previous) Notify(TargetExited, target);
            }
            finally
            {
                if (ownsBuffer)
                {
                    _clearing.Clear();
                    _clearingBusy = false;
                }
            }
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal void BeginRayGizmos()
        {
#if UNITY_EDITOR
            _rayGizmos.Clear();
#endif
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal void RecordRayGizmo(ScanTarget target, Vector3 from, Vector3 to, bool blocked, Vector3 hitPoint)
        {
#if UNITY_EDITOR
            if (!_showRaycasts) return;
            _rayGizmos.Add(new RayGizmo
            {
                Target = target, From = from, To = to,
                Blocked = blocked, HitPoint = hitPoint
            });
#endif
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal void CompleteRayGizmos(HashSet<ScanTarget> visible)
        {
#if UNITY_EDITOR
            for (var i = 0; i < _rayGizmos.Count; i++)
            {
                var ray = _rayGizmos[i];
                ray.TargetVisible = visible.Contains(ray.Target);
                _rayGizmos[i] = ray;
            }
#endif
        }

#if HAS_NETCODE_GO
        private void Awake() => _networkObject = GetComponentInParent<NetworkObject>();
#endif
        private void OnEnable() => ScanSystem.Register(this);

        private void OnDisable()
        {
            ScanSystem.Unregister(this);
            ClearResults();
        }

        private void OnDrawGizmosSelected()
        {
            if (!isActiveAndEnabled) return;
            var previousColor = Gizmos.color;
            var previousMatrix = Gizmos.matrix;
            try
            {
                Gizmos.matrix = Matrix4x4.identity;
                var color = _category != null ? _category.DebugColor : Color.cyan;
                if (_showScanShapes)
                {
                    Gizmos.color = color;
                    foreach (var shape in _shapes) shape?.DrawGizmos(Origin);
                }
#if UNITY_EDITOR
                var categoryName = _category != null ? _category.name : "Scanner";
                var scannerIndex = Array.IndexOf(GetComponents<Scanner>(), this);
                if (_showSelectedTargetRanges)
                    ScanDebugGizmos.SelectedTargetRanges(this, scannerIndex, _showRangeLabels);
                if (_showTrackers)
                {
                    ScanDebugGizmos.Tracker(Origin, transform.position, color);
                    ScanDebugGizmos.Tracker(RayOrigin, transform.position, color);
                    for (var i = 0; i < _shapes.Length; i++)
                    {
                        var originTracker = _shapes[i]?.OriginTracker;
                        if (originTracker != null)
                            ScanDebugGizmos.Tracker(originTracker.Tracker, transform.position, color);
                    }
                }
#endif
                if (!Application.isPlaying || !CanScan) return;
                if (_showVisibleTargets)
                {
                    Gizmos.color = color;
                    foreach (var target in _visible)
                    {
                        if (target == null || !target.Available) continue;
#if UNITY_EDITOR
                        ScanDebugGizmos.Marker(target.Anchor, color,
                            _showTargetLabels ? target.name + " [" + categoryName + "]" : null, scannerIndex * 0.26f);
                        if (TryGetOrigin(out var origin))
                            using (new UnityEditor.Handles.DrawingScope(color, Matrix4x4.identity))
                                UnityEditor.Handles.DrawDottedLine(origin.Position, target.Anchor, 3f);
#else
                        Gizmos.DrawSphere(target.Anchor, 0.12f);
                        Gizmos.DrawWireSphere(target.Anchor, 0.25f);
#endif
                    }
                }
#if UNITY_EDITOR
                if (!_showRaycasts) return;
                foreach (var ray in _rayGizmos)
                {
                    if (ray.Target == null || !ray.Target.Available) continue;
                    Gizmos.color = ray.TargetVisible ? color : Color.red;
                    Gizmos.DrawLine(ray.From, ray.To);
                    Gizmos.DrawWireSphere(ray.To, 0.08f);
                    if (!ray.Blocked) continue;
                    Gizmos.color = new Color(1f, 0.55f, 0f);
                    Gizmos.DrawLine(ray.From, ray.HitPoint);
                    Gizmos.DrawWireSphere(ray.HitPoint, 0.12f);
                }
#endif
            }
            finally
            {
                Gizmos.color = previousColor;
                Gizmos.matrix = previousMatrix;
            }
        }
    }
}