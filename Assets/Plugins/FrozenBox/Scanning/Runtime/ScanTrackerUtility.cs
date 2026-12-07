using FrozenBox.Trackers;
using FrozenBox.Utils;

namespace FrozenBox.Scanning
{
    internal static class ScanTrackerUtility
    {
        public static bool TryCapture(ITracker? tracker, out ValueTracker pose)
        {
            pose = default;
            if (tracker == null || !tracker.IsValid) return false;
            var position = tracker.Position;
            var rotation = tracker.Rotation;
            if (!position.IsFinite() || !rotation.IsFinite()) return false;
            pose = new ValueTracker { PositionValue = position, RotationValue = rotation };
            return true;
        }
    }
}