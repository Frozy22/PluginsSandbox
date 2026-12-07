#if HAS_NETCODE_GO
using System;
using Unity.Netcode;

namespace FrozenBox.Trackers
{
    public struct TrackerVariable : INetworkSerializable
    {
        public INetworkTracker? Tracker { get; private set; }

        private TrackerId _trackerId;

        public TrackerVariable(INetworkTracker tracker)
        {
            Tracker = tracker;
            _trackerId = 0;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsWriter)
            {
                _trackerId = Tracker switch
                {
                    null => TrackerId.NULL,
                    ValueTracker _ => TrackerId.VALUE,
                    NetworkTracker _ => TrackerId.NETWORK,
                    NetworkTrackerWithLocalOffset _ => TrackerId.NETWORK_WITH_LOCAL_OFFSET,
                    NetworkTrackerWithGlobalOffset _ => TrackerId.NETWORK_WITH_GLOBAL_OFFSET,
                    _ => throw new NotImplementedException("Tracker not registered")
                };
            }

            serializer.SerializeValue(ref _trackerId);

            if (serializer.IsReader)
            {
                Tracker = _trackerId switch
                {
                    TrackerId.NULL => null,
                    TrackerId.VALUE => new ValueTracker(),
                    TrackerId.NETWORK => new NetworkTracker(),
                    TrackerId.NETWORK_WITH_LOCAL_OFFSET => new NetworkTrackerWithLocalOffset(),
                    TrackerId.NETWORK_WITH_GLOBAL_OFFSET => new NetworkTrackerWithGlobalOffset(),
                    _ => throw new NotImplementedException("Tracker not registered")
                };
            }

            Tracker?.NetworkSerialize(serializer);
        }

        private enum TrackerId : byte
        {
            NULL,
            VALUE,
            NETWORK,
            NETWORK_WITH_LOCAL_OFFSET,
            NETWORK_WITH_GLOBAL_OFFSET
        }
    }
}
#endif
