#if HAS_NETCODE_GO
using Unity.Netcode;

namespace FrozenBox.Trackers
{
    public interface INetworkTracker : ITracker, INetworkSerializable
    {
        public TrackerVariable ToNetVar() => new(this);
    }
}
#endif
