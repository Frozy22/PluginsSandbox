using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Timers
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.TimePackage", sourceAssembly: "Assembly-CSharp")]
    [System.Serializable]
    public class FixedCooldownTimer : ICooldownTimer
    {
        [field: SerializeField]
        [field: Tooltip("Cooldown in Seconds")]
        public float CooldownTime { get; private set; }

        public float CurrentTime => (float)(Time.fixedTimeAsDouble - _timeSinceTrigger);
        public float CurrentDelta => math.clamp(CurrentTime / CooldownTime, 0f, 1f);
        public double CurrentTimeAsDouble => Time.fixedTimeAsDouble - _timeSinceTrigger;

        private double _timeSinceTrigger;

        public bool IsInCooldown() => CurrentTimeAsDouble < CooldownTime;

        public void Trigger()
        {
            _timeSinceTrigger = Time.fixedTimeAsDouble;
        }

        public void Reset()
        {
            _timeSinceTrigger = -CooldownTime;
        }
    }
}