using System;

namespace FrozenBox.Signals
{
    public class Signal
    {
    }

    public class Signal<TReceiveData> : Signal
    {
        public event Action<TReceiveData>? OnSending;

        public void Send(TReceiveData data)
        {
            OnSending?.Invoke(data);
        }
    }
}