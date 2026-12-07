namespace FrozenBox.Packages.FsmPackage.Transitions
{
    /*public class SignalTransition<TStateKey, TReceiveData> : Transition<TStateKey>
    {
        private SignalHandler<TReceiveData> _signalHandler;

        public SignalTransition(TStateKey stateFrom, TStateKey stateTo,
            SignalHandler<TReceiveData> signalHandler) : base(stateFrom, stateTo)
        {
            _signalHandler = signalHandler;
        }

        public override void Terminate()
        {
            base.Terminate();

            _signalHandler.Dispose();
        }
    }*/
}