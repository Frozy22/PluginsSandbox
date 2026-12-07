using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Timers
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.TimePackage", sourceAssembly: "Assembly-CSharp")]
    [System.Serializable]
    public class CooldownTimer : ICooldownTimer
    {
        [field: SerializeField]
        [field: Tooltip("Cooldown in Seconds")]
        public float CooldownTime { get; private set; }

        public float CurrentTime => Time.time - _timeSinceTrigger;
        public float CurrentDelta => math.clamp(0f, 1f, CurrentTime / CooldownTime);

        private float _timeSinceTrigger;

        public CooldownTimer() => CooldownTime = 0f;
        public CooldownTimer(float cooldownTime) => CooldownTime = cooldownTime;

        public bool IsInCooldown() => CurrentTime < CooldownTime;

        public void Trigger()
        {
            _timeSinceTrigger = Time.time;
        }

        public void Reset()
        {
            _timeSinceTrigger = -CooldownTime;
        }
    }
}