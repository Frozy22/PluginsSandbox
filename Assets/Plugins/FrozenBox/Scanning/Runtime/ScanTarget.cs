using System.Collections.Generic;
using FrozenBox.Trackers;
using FrozenBox.TagsSystem;
#if HAS_NETCODE_GO
using Unity.Netcode;
#endif
using UnityEngine;
using TagHandle = FrozenBox.TagsSystem.TagHandle;

namespace FrozenBox.Scanning
{
    [DisallowMultipleComponent]
    public sealed class ScanTarget : MonoBehaviour
    {
        [Tooltip("Scanning category tags accepted by this target. Empty flags accept no categories.")] [SerializeField]
        private FlagsReference _categories = new();

        [Tooltip("Range multipliers run from highest priority to lowest. Equal priorities preserve this order.")]
        [SerializeReference, SerializeReferenceDropdown]
        private IScanTargetModifier[] _modifiers = System.Array.Empty<IScanTargetModifier>();

        [SerializeReference, SerializeReferenceDropdown]
        private ITrackerWrapper? _anchorTracker;

        [SerializeReference, SerializeReferenceDropdown]
        private ITrackerWrapper[] _trackers = System.Array.Empty<ITrackerWrapper>();

        [SerializeField, Min(1)] private int _requiredVisibleTrackers = 1;

        [Tooltip("Defaults to this transform. Colliders below this root do not obstruct this target's trackers.")]
        [SerializeField]
        private Transform _colliderRoot = null!;

        [Header("Gizmos")] [SerializeField] private bool _showTrackers = true;
        [SerializeField] private Color _trackerColor = new(1f, 0.8f, 0.2f);

        private readonly List<ITracker> _runtimeTrackers = new();

#if HAS_NETCODE_GO
        private NetworkObject _networkObject = null!;
#endif

        // Sorted modifier chain, cached while the authored entries and their priorities stay the same.
        private readonly List<IScanTargetModifier> _orderedModifiers = new();
        private readonly List<float> _orderedPriorities = new();
        private readonly List<IScanTargetModifier> _sourceModifiers = new();
        private readonly List<float> _sourcePriorities = new();

        private IScanTargetModifier[]? _orderSource;

        // Boxed once: the fallback reads this transform live, so caching it changes no tracker data.
        private ITracker? _defaultAnchor;

        public ITracker AnchorTracker => _anchorTracker != null
            ? _anchorTracker.Tracker
            : _defaultAnchor ??= new TransformTracker { Transform = transform };

        public Vector3 Anchor => TryGetAnchor(out var pose) ? pose.Position : transform.position;
        /// <summary>Captures the anchor; false while its tracker is invalid.</summary>
        public bool TryGetAnchor(out ValueTracker pose) => ScanTrackerUtility.TryCapture(AnchorTracker, out pose);
        public FlagsHandle Categories => _categories.Flags;
        public bool HasConfiguredTrackers => ConfiguredTrackerCount > 0;

        /// <summary>Assigned serialized wrappers plus runtime trackers, whether or not they are currently valid.</summary>
        public int ConfiguredTrackerCount
        {
            get
            {
                var count = _runtimeTrackers.Count;
                foreach (var wrapper in _trackers)
                    if (wrapper != null)
                        count++;
                return count;
            }
        }

        public int RequiredVisibleTrackers => Mathf.Max(1, _requiredVisibleTrackers);

        public Transform ColliderRoot => _colliderRoot != null ? _colliderRoot
#if HAS_NETCODE_GO
            : _networkObject != null ? _networkObject.transform
#endif
            : transform;

        /// <summary>Enabled and, for network entities, spawned. Unlike <see cref="Available"/> it does not capture the anchor.</summary>
#if HAS_NETCODE_GO
        internal bool IsScannable => isActiveAndEnabled && (_networkObject == null || _networkObject.IsSpawned);
#else
        internal bool IsScannable => isActiveAndEnabled;
#endif

        /// <summary>Scannable and its anchor tracker is valid.</summary>
        public bool Available => IsScannable && TryGetAnchor(out _);

        /// <summary>Allows arbitrary existing ITracker implementations without a serialized wrapper.</summary>
        public void SetTrackers(IEnumerable<ITracker> trackers)
        {
            _runtimeTrackers.Clear();
            if (trackers != null) _runtimeTrackers.AddRange(trackers);
        }

        public bool TryGetRangeMultiplier(ScanCategory category, out float multiplier)
            => TryGetRangeMultiplier(category.Tag, out multiplier);

        public bool TryGetRangeMultiplier(TagHandle category, out float multiplier)
        {
            multiplier = 1f;
            if (!UpdateModifierOrder()) return false;
            foreach (var modifier in _orderedModifiers)
            {
                if (!modifier.TryGetRangeModifier(category, out var factor, out var canBreakSequence)) continue;
                multiplier *= factor;
                if (!float.IsFinite(factor) || factor <= 0f || !float.IsFinite(multiplier) || multiplier <= 0f)
                    return false;
                if (canBreakSequence) break;
            }

            return true;
        }

        /// <summary>
        /// Keeps <see cref="_orderedModifiers"/> sorted by priority, highest first, preserving inspector order on ties.
        /// Re-sorts only when the authored array, its entries or any priority changed. False for a nonfinite priority.
        /// </summary>
        private bool UpdateModifierOrder()
        {
            var unchanged = ReferenceEquals(_orderSource, _modifiers);
            var count = 0;
            foreach (var modifier in _modifiers)
            {
                if (modifier == null || modifier is Object modifierObject && modifierObject == null) continue;
                var priority = modifier.Priority;
                if (!float.IsFinite(priority)) return false;
                if (unchanged && (count >= _sourceModifiers.Count || !ReferenceEquals(_sourceModifiers[count], modifier)
                                                                  || _sourcePriorities[count] != priority))
                    unchanged = false;
                count++;
            }

            if (unchanged && count == _sourceModifiers.Count) return true;

            _orderSource = _modifiers;
            _sourceModifiers.Clear();
            _sourcePriorities.Clear();
            _orderedModifiers.Clear();
            _orderedPriorities.Clear();
            foreach (var modifier in _modifiers)
            {
                if (modifier == null || modifier is Object modifierObject && modifierObject == null) continue;
                var priority = modifier.Priority;
                _sourceModifiers.Add(modifier);
                _sourcePriorities.Add(priority);
                var index = _orderedModifiers.Count;
                while (index > 0 && _orderedPriorities[index - 1] < priority) index--;
                _orderedModifiers.Insert(index, modifier);
                _orderedPriorities.Insert(index, priority);
            }

            return true;
        }

        internal bool Accepts(ScanCategory category) => category != null && _categories.Flags.HasTag(category.Tag);

        /// <summary>Appends valid tracker positions without clearing the list and returns how many were added.</summary>
        internal int AppendTrackerPositions(List<Vector3> positions)
        {
            var start = positions.Count;
            foreach (var wrapper in _trackers)
            {
                var tracker = wrapper?.Tracker;
                if (ScanTrackerUtility.TryCapture(tracker, out var pose)) positions.Add(pose.Position);
            }

            foreach (var tracker in _runtimeTrackers)
                if (ScanTrackerUtility.TryCapture(tracker, out var pose))
                    positions.Add(pose.Position);
            return positions.Count - start;
        }

#if HAS_NETCODE_GO
        private void Awake() => _networkObject = GetComponentInParent<NetworkObject>();
#endif
        private void OnEnable() => ScanSystem.Register(this);
        private void OnDisable() => ScanSystem.Unregister(this);

#if UNITY_EDITOR
        [System.NonSerialized] private string? _lastTrackerWarning;

        private void OnValidate()
        {
            // AssetDatabase queries are not safe inside OnValidate itself.
            UnityEditor.EditorApplication.delayCall -= ValidateTrackers;
            UnityEditor.EditorApplication.delayCall += ValidateTrackers;
        }

        /// <summary>Warns once per configuration when a raycast category accepted by this target can never see it.</summary>
        private void ValidateTrackers()
        {
            if (this == null) return;
            var configured = ConfiguredTrackerCount;
            var required = RequiredVisibleTrackers;
            string? warning = null;
            if (configured < required)
            {
                foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:" + nameof(ScanCategory)))
                {
                    var category =
                        UnityEditor.AssetDatabase.LoadAssetAtPath<ScanCategory>(
                            UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                    if (category == null || !category.RequireRaycasts || !category.IsValid ||
                        !Accepts(category)) continue;
                    warning =
                        $"ScanTarget '{name}' accepts the raycast category '{category.name}' but has {configured} trackers "
                        + $"while {required} must be visible, so that category never detects it. "
                        + "Add trackers, lower Required Visible Trackers, or assign trackers at runtime with SetTrackers.";
                    break;
                }
            }

            if (warning == _lastTrackerWarning) return;
            _lastTrackerWarning = warning;
            if (warning != null) Debug.LogWarning(warning, this);
        }

        private void OnDrawGizmosSelected()
        {
            if (!_showTrackers) return;
            // Authoring remains visible before spawn and in prefab mode.
            ScanDebugGizmos.Tracker(AnchorTracker, transform.position, _trackerColor);
            for (var i = 0; i < _trackers.Length; i++)
                ScanDebugGizmos.Tracker(_trackers[i]?.Tracker, transform.position, _trackerColor);
            for (var i = 0; i < _runtimeTrackers.Count; i++)
                ScanDebugGizmos.Tracker(_runtimeTrackers[i], transform.position, _trackerColor);
        }
#endif
    }
}