using System;
using R3;

namespace FrozenBox.StatsSystem
{
    public class StatAttribute : IDisposable
    {
        private readonly ReactiveProperty<float> _currentValue;

        public Stat MaxValue { get; }
        public ReadOnlyReactiveProperty<float> CurrentValue => _currentValue.ToReadOnlyReactiveProperty();

        private DisposableBag _disposableBag;

        public StatAttribute(float initialValue, Stat maxValue)
        {
            _currentValue = new ReactiveProperty<float>(initialValue);

            MaxValue = maxValue;
            MaxValue.OnChanged.Subscribe(_ => ResolveMaxValue()).AddTo(ref _disposableBag);
        }

        private void ResolveMaxValue()
        {
            var newMaxValue = MaxValue.CurrentValue;

            if (_currentValue.Value > newMaxValue)
                _currentValue.Value = newMaxValue;
        }

        public void Dispose()
        {
            _disposableBag.Dispose();
            _currentValue.Dispose();
        }
    }
}