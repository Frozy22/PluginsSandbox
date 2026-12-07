using TagHandle = FrozenBox.TagsSystem.TagHandle;

namespace FrozenBox.Scanning
{
    /// <summary>Evaluated on the main thread before target snapshots are passed to Jobs.</summary>
    public interface IScanTargetModifier
    {
        /// <summary>Higher priorities run first. Equal priorities preserve inspector order.</summary>
        float Priority { get; }

        /// <summary>
        /// False skips this modifier. True multiplies the accumulated range and, when
        /// canBreakSequence is true, stops the sequence. A nonpositive or nonfinite result disables the channel.
        /// </summary>
        bool TryGetRangeModifier(TagHandle category, out float multiplier, out bool canBreakSequence);
    }
}