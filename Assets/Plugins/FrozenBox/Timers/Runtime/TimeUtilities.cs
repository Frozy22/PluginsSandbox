using UnityEngine;

namespace FrozenBox.Timers
{
    public static class TimeUtilities
    {
        public static bool IsInCooldown(float startTime, float cooldownDuration)
        {
            return Time.time - startTime < cooldownDuration;
        }

        public static bool IsInCooldownFixed(float startTime, float cooldownDuration)
        {
            return Time.fixedTime - startTime < cooldownDuration;
        }

        public static bool IsInCooldownFixed(double startTime, float cooldownDuration)
        {
            return Time.fixedTimeAsDouble - startTime < cooldownDuration;
        }

        public static bool IsInCooldownFixed(double startTime, double cooldownDuration)
        {
            return Time.fixedTimeAsDouble - startTime < cooldownDuration;
        }
    }
}