using Unity.Properties;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Trackers
{
    public interface ITrackerWrapper
    {
        public ITracker Tracker { get; }
    }

    public interface ITrackerWrapper<out T> : ITrackerWrapper where T : ITracker
    {
        public T ExactTracker { get; }
        ITracker ITrackerWrapper.Tracker => ExactTracker;
    }

    [MovedFrom(false, sourceNamespace: "FrozenBox.Trackers", sourceAssembly: "Assembly-CSharp")]
    [System.Serializable, GeneratePropertyBag]
    public class TrackerWrapperData
    {
        [SerializeReference, SerializeReferenceDropdown]
        public ITrackerWrapper TrackerWrapper = null!;

        public ITracker Tracker => TrackerWrapper.Tracker;
    }
}