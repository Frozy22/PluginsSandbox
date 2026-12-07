using UnityEngine.Assertions;

namespace FrozenBox.Fsm.Transitions
{
    public class Transition<TStateKey, TFsm> : ITransition<TStateKey>
        where TFsm : Fsm<TStateKey> where TStateKey : struct
    {
        protected TFsm Fsm { get; private set; } = null!;

        private readonly TStateKey _stateFrom;
        private readonly TStateKey _stateTo;

        public TStateKey StateFrom => _stateFrom;
        public TStateKey StateTo => _stateTo;

        protected Transition(TStateKey stateTo)
        {
            _stateFrom = default;
            _stateTo = stateTo;
        }

        protected Transition(TStateKey stateFrom, TStateKey stateTo)
        {
            _stateFrom = stateFrom;
            _stateTo = stateTo;
        }

        public void Initialize(Fsm<TStateKey> fsm)
        {
            Fsm = (TFsm)fsm;
            InitializeInner();
        }

        public virtual void InitializeInner()
        {
        }

        public bool CanDo()
        {
            return (Fsm.CurrentState?.CanExit() ?? true) && !Equals(Fsm.CurrentState?.Key, _stateTo) && CanDoInternal();
        }

        protected virtual bool CanDoInternal() => true;

        public void Do()
        {
            Assert.IsTrue(CanDo());
            ForceDo();
        }

        public void ForceDo()
        {
            Fsm.ForceChangeState(_stateTo);
        }

        public virtual void Dispose()
        {
        }
    }
}