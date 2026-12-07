using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FrozenBox.Timers
{
    [MovedFrom(false, sourceNamespace: "FrozenBox.Packages.TimePackage", sourceAssembly: "Assembly-CSharp")]
    [System.Serializable]
    public class RealtimeCooldownTimer : ICooldownTimer
    {
        [field: SerializeField]
        [field: Tooltip("Cooldown in Seconds")]
        public float CooldownTime { get; private set; }

        public float CurrentTime => Time.realtimeSinceStartup - _timeSinceTrigger;
        public float CurrentDelta => math.clamp(CurrentTime / CooldownTime, 0f, 1f);

        private float _timeSinceTrigger;

        public bool IsInCooldown() => CurrentTime < CooldownTime;

        public void Trigger()
        {
            _timeSinceTrigger = Time.realtimeSinceStartup;
        }

        public void Reset()
        {
            _timeSinceTrigger = -CooldownTime;
        }
    }
}