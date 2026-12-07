#if HAS_NETCODE_GO
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Timers
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.TimePackage", sourceAssembly: "Assembly-CSharp")]
    [System.Serializable]
    public class ServerCooldownTimer : ICooldownTimer
    {
        [field: SerializeField]
        [field: Tooltip("Cooldown in Seconds")]
        public float CooldownTime { get; private set; }

        public float CurrentTime => (float)(NetTimeUtilities.ServerTime - _timeSinceTrigger);
        public float CurrentDelta => math.clamp(CurrentTime / CooldownTime, 0f, 1f);

        private double _timeSinceTrigger;

        public bool IsInCooldown() => CurrentTime < CooldownTime;

        public void Trigger()
        {
            _timeSinceTrigger = NetTimeUtilities.ServerTime;
        }

        public void Reset()
        {
            _timeSinceTrigger = -CooldownTime;
        }
    }
}
#endif
