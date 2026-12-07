using System;

namespace FrozenBox.Fsm.States
{
    public interface IState<TStateKey> : IDisposable where TStateKey : struct
    {
        public TStateKey Key { get; }

        public void Initialize(Fsm<TStateKey> fsm);
        public void Enter();
        public void Update(float deltaTime);
        public void Exit();
        public bool CanExit();
    }
}