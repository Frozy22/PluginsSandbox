using System;

namespace FrozenBox.Fsm.Transitions
{
    public interface ITransition<TStateKey> : IDisposable where TStateKey : struct
    {
        public TStateKey StateFrom { get; }
        public TStateKey StateTo { get; }

        public void Initialize(Fsm<TStateKey> fsm);
        public bool CanDo();
        public void Do();
        public void ForceDo();
    }
}