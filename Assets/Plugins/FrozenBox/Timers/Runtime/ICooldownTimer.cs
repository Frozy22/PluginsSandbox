namespace FrozenBox.Timers
{
    public interface ICooldownTimer : ICooldownTimerReadOnly
    {
        public void Trigger();
        public void Reset();
    }

    public interface ICooldownTimerReadOnly
    {
        public float CooldownTime { get; }
        public float CurrentTime { get; }
        public float CurrentDelta { get; }
        public bool IsInCooldown();
    }
}