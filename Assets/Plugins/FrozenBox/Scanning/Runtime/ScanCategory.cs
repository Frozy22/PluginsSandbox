using UnityEngine;
using TagHandle = FrozenBox.TagsSystem.TagHandle;
using TagReference = FrozenBox.TagsSystem.TagReference;

namespace FrozenBox.Scanning
{
    [CreateAssetMenu(menuName = "FrozenBox/Scanning/Category")]
    public sealed class ScanCategory : ScriptableObject
    {
        [SerializeField] private TagReference _tag = new();
        [SerializeField, Min(0f)] private float _interval = 0.2f;
        [SerializeField] private bool _requireRaycasts = true;
        [SerializeField] private LayerMask _obstacles = Physics.DefaultRaycastLayers;
        [SerializeField] private QueryTriggerInteraction _hitTriggers = QueryTriggerInteraction.Ignore;
        [Header("Debug")] [SerializeField] private Color _debugColor = Color.cyan;

        public TagHandle Tag => _tag.Tag;
        public Color DebugColor => _debugColor;
        public bool IsValid => _tag.IsValid;

        /// <summary>Scaled game time. Zero scans every frame.</summary>
        public float Interval => float.IsFinite(_interval) ? Mathf.Max(0f, _interval) : 0.2f;

        public bool RequireRaycasts => _requireRaycasts;
        public LayerMask Obstacles => _obstacles;
        public QueryTriggerInteraction HitTriggers => _hitTriggers;
    }
}