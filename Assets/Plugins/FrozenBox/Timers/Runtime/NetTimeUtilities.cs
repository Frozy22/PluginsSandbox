#if HAS_NETCODE_GO
#if HAS_NETCODE_GO_3
using Unity.Netcode.GameObjects.Timing;
#else
using Unity.Netcode;
#endif

namespace FrozenBox.Timers
{
    public static class NetTimeUtilities
    {
        private static readonly NetworkTimeSystem NetworkTimeSystem = NetworkTimeSystem.ServerTimeSystem();

        public static double ServerTime => NetworkTimeSystem.ServerTime;
        public static double LocalTime => NetworkTimeSystem.LocalTime;
    }
}
#endif
