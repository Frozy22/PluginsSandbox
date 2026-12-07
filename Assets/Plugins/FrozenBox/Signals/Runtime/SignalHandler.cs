using System;
using UnityEngine.Assertions;

namespace FrozenBox.Signals
{
    public class SignalHandler<TReceiveData> : IDisposable
    {
        private readonly Signal<TReceiveData> _signal;

        private bool _isSignalHandled;
        private TReceiveData? _handledData;

        public SignalHandler(Signal<TReceiveData> signal)
        {
            Assert.IsNotNull(signal);
            _signal = signal;
            _signal.OnSending += HandleSignal;
        }

        public void Dispose()
        {
            _signal.OnSending -= HandleSignal;
        }

        public bool TryPopSignal(out TReceiveData? data)
        {
            var isHandled = TryPeekSignal(out data);
            _isSignalHandled = false;
            _handledData = default;
            return isHandled;
        }

        public bool TryPeekSignal(out TReceiveData? data)
        {
            data = _handledData;
            return _isSignalHandled;
        }

        private void HandleSignal(TReceiveData data)
        {
            _isSignalHandled = true;
            _handledData = data;
        }
    }
}