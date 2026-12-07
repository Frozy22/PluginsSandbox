using System;
using UnityEngine;
using TagHandle = FrozenBox.TagsSystem.TagHandle;
using TagReference = FrozenBox.TagsSystem.TagReference;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Scanning
{
    /// <summary>A configurable modifier for one scanning category.</summary>
    [MovedFrom(false, sourceNamespace: "FrozenBox.Scanning", sourceAssembly: "Assembly-CSharp")]
    [Serializable]
    public abstract class ScanTargetModifier : IScanTargetModifier
    {
        [SerializeField] private TagReference _category = new();
        [SerializeField] private float _priority;

        [Tooltip("Stop after applying this modifier, skipping all remaining modifiers.")] [SerializeField]
        private bool _canBreakSequence;

        protected TagHandle Category => _category.Tag;
        public float Priority => _priority;

        public bool TryGetRangeModifier(TagHandle category, out float multiplier, out bool canBreakSequence)
        {
            multiplier = 1f;
            canBreakSequence = false;
            if (!_category.TryGetTag(out var own) || category != own) return false;
            multiplier = GetRangeMultiplier();
            canBreakSequence = _canBreakSequence;
            return true;
        }

        protected abstract float GetRangeMultiplier();
    }
}