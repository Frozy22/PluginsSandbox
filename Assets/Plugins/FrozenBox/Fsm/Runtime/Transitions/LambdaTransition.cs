namespace FrozenBox.Packages.FsmPackage.Transitions
{
    /*public class LambdaTransition<TStateKey> : Transition<TStateKey>
    {
        public delegate bool CanDoDelegate(LambdaTransition<TStateKey> selfTransition);

        private readonly CanDoDelegate _canDoFunc;

        public LambdaTransition(TStateKey stateFrom, TStateKey stateTo,
            CanDoDelegate canDoFunc) : base(stateFrom, stateTo)
        {
            _canDoFunc = canDoFunc;
        }

        protected override bool CanDoInternal()
        {
            return _canDoFunc(this);
        }
    }*/
}