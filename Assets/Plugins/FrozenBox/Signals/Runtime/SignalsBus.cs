using System;
using System.Collections.Generic;
using UnityEngine.Assertions;

namespace FrozenBox.Signals
{
    public class SignalsBus
    {
        public bool IsBuilded { get; private set; } = false;

        private readonly Dictionary<Type, Signal> _signals = new();

        public void FinalizeBuild()
        {
            Assert.IsFalse(IsBuilded);
            IsBuilded = true;
        }

        public void AddSignal<TData>(Signal<TData> signal)
        {
            Assert.IsFalse(IsBuilded);

            Assert.IsNotNull(signal);

            var type = typeof(TData);
            Assert.IsFalse(_signals.ContainsKey(type));

            _signals.Add(type, signal);
        }

        public Signal<TData> GetSignal<TData>()
        {
            var type = typeof(TData);
            Assert.IsTrue(_signals.ContainsKey(type));
            return (Signal<TData>)_signals[type];
        }

        public TSignal GetExactSignal<TSignal>() where TSignal : Signal
        {
            var type = typeof(TSignal);
            Assert.IsFalse(type.IsGenericType);

            var dataType = type.BaseType!.GetGenericArguments()[0];
            return (TSignal)_signals[dataType];
        }

        public SignalHandler<TData> ConstructSignalHandler<TData>()
        {
            return new SignalHandler<TData>(GetSignal<TData>());
        }
    }
}