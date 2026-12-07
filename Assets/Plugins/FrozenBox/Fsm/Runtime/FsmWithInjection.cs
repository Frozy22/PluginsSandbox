using FrozenBox.Fsm.States;
using FrozenBox.Fsm.Transitions;
using VContainer;

namespace FrozenBox.Fsm
{
    public class FsmWithInjection<TStateKey> : Fsm<TStateKey> where TStateKey : struct
    {
        private readonly IObjectResolver _container;

        public FsmWithInjection(IObjectResolver container)
        {
            _container = container;
        }

        protected override void PreInitializeState(IState<TStateKey> state)
        {
            base.PreInitializeState(state);
            _container.Inject(state);
        }

        protected override void PreInitializeTransition(ITransition<TStateKey> transition)
        {
            base.PreInitializeTransition(transition);
            _container.Inject(transition);
        }
    }
}