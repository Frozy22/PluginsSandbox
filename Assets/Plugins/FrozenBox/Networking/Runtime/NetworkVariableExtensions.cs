using System;
using R3;
using Unity.Netcode;

namespace FrozenBox.Networking
{
    public static class NetworkVariableExtensions
    {
        /// <summary>
        /// Wraps the NetworkVariable in an Observable that emits the current value and every change.
        /// </summary>
        public static Observable<T> AsObservable<T>(this NetworkVariable<T> networkVariable) where T : unmanaged
        {
            return Observable.Create<T>(observer =>
            {
                observer.OnNext(networkVariable.Value);

                NetworkVariable<T>.OnValueChangedDelegate onValueChanged = (previousValue, newValue) =>
                {
                    observer.OnNext(newValue);
                };

                networkVariable.OnValueChanged += onValueChanged;

                return Disposable.Create(() =>
                {
#pragma warning disable CS8601 // Possible null reference assignment.
                    networkVariable.OnValueChanged -= onValueChanged;
#pragma warning restore CS8601 // Possible null reference assignment.
                });
            });
        }

        public static ReadOnlyReactiveProperty<T> ToReadOnlyReactiveProperty<T>(this NetworkVariable<T> networkVariable)
            where T : unmanaged
        {
            return networkVariable.AsObservable().ToReadOnlyReactiveProperty();
        }
    }
}
