using System;
using System.Collections.Generic;
using FrozenBox.Serialization;
using FrozenBox.Utils;
using ObservableCollections;
using R3;
using UnityEngine;
using UnityEngine.Assertions;

namespace FrozenBox.StatsSystem
{
    public sealed class Stat : Stat.IReadonly, IDisposable
    {
        public Observable<Unit> OnChanged => _onChanged;
        public Observable<ChangeData> OnModifierChanged => _onModifierChanged;

        public StatAsset SourceAsset { get; }
        public FloatRange ValueRange => SourceAsset.ValueRange;

        public float BaseValue
        {
            get => _baseValue.Value;
            set => _baseValue.Value = ValueRange.Clamp(value);
        }

        public ReadOnlyReactiveProperty<float> ROBaseValue { get; }

        public float CurrentValue
        {
            get
            {
                if (_isDirty)
                {
                    _currentValue = RecalculateValue();
                    _isDirty = false;
                }

                return _currentValue;
            }
        }

        public IReadOnlyCollection<GUID> Modifiers => _sources;

        private readonly ReactiveProperty<float> _baseValue;
        private readonly Subject<Unit> _onChanged = new();
        private readonly Subject<ChangeData> _onModifierChanged = new();

        private readonly ObservableHashSet<GUID> _sources = new();
        private readonly List<KeyValuePair<GUID, StatModifier>> _modifiers = new();

        private float _currentValue;
        private bool _isDirty;
        private bool _requiredSortModifiers;

        public Stat(float baseValue, StatAsset sourceAsset)
        {
            FrAssert.IsInRange(baseValue, sourceAsset.ValueRange);

            SourceAsset = sourceAsset;
            _baseValue = new ReactiveProperty<float>(baseValue);
            ROBaseValue = _baseValue.ToReadOnlyReactiveProperty();
            _baseValue.Subscribe(MarkAsDirty);
            _currentValue = baseValue;
        }

        public bool HasModifier(GUID id)
            => _sources.Contains(id);

        public StatModifier GetModifier(GUID id)
        {
            Assert.IsFalse(id.Empty());
            Assert.IsTrue(HasModifier(id));

            for (var i = _modifiers.Count - 1; i >= 0; i--)
            {
                if (_modifiers[i].Key == id)
                    return _modifiers[i].Value;
            }

            throw new KeyNotFoundException();
        }

        public void AddModifier(GUID id, StatModifier modifier)
        {
            Assert.IsFalse(id.Empty());
            if (HasModifier(id))
                throw new ArgumentException("A modifier with this ID is already applied.", nameof(id));

            _sources.Add(id);
            _modifiers.Add(new KeyValuePair<GUID, StatModifier>(id, modifier));
            _requiredSortModifiers = true;

            MarkAsDirty(new ChangeData
            {
                Type = ChangeType.ADDED,
                ModifierId = id
            });
        }

        public bool TryRemoveModifier(GUID id)
        {
            Assert.IsFalse(id.Empty());

            if (!_sources.Remove(id))
                return false;

            for (var i = _modifiers.Count - 1; i >= 0; i--)
            {
                if (_modifiers[i].Key == id)
                {
                    _modifiers.RemoveAt(i);
                    break;
                }
            }

            MarkAsDirty(new ChangeData
            {
                Type = ChangeType.REMOVED,
                ModifierId = id
            });
            return true;
        }

        private static int CompareModifierOrder(KeyValuePair<GUID, StatModifier> a, KeyValuePair<GUID, StatModifier> b)
        {
            return a.Value.Order.CompareTo(b.Value.Order);
        }

        private float RecalculateValue()
        {
            var finalValue = _baseValue.Value;
            var sumPercentAdd = 0f;

            if (_requiredSortModifiers)
            {
                _modifiers.Sort(CompareModifierOrder);
                _requiredSortModifiers = false;
            }

            for (int i = 0; i < _modifiers.Count; i++)
            {
                var mod = _modifiers[i].Value;

                switch (mod.Type)
                {
                    case StatModifierType.Flat:
                    {
                        finalValue += mod.Value;
                        break;
                    }
                    case StatModifierType.PercentAdd:
                    {
                        sumPercentAdd += mod.Value;

                        if (i + 1 >= _modifiers.Count || _modifiers[i + 1].Value.Type != StatModifierType.PercentAdd)
                        {
                            finalValue *= 1 + sumPercentAdd;
                            sumPercentAdd = 0;
                        }

                        break;
                    }
                    case StatModifierType.PercentMultiply:
                    {
                        finalValue *= mod.Value;
                        break;
                    }
                    default:
                        throw new ArgumentOutOfRangeException();
                }
            }

            return ValueRange.Clamp(finalValue);
        }

        private void MarkAsDirty(float _) => MarkAsDirty();

        private void MarkAsDirty(ChangeData changeData)
        {
            _isDirty = true;
            _onModifierChanged.OnNext(changeData);
            _onChanged.OnNext(Unit.Default);
        }

        private void MarkAsDirty()
        {
            _isDirty = true;
            _onChanged.OnNext(Unit.Default);
        }

        public void Dispose()
        {
            _onChanged.Dispose();
            _onModifierChanged.Dispose();
            _baseValue.Dispose();
        }

        public override string ToString()
        {
            return $"({SourceAsset.name} - base: {_baseValue}; current: {CurrentValue})";
        }

        public interface IReadonly
        {
            public Observable<Unit> OnChanged { get; }
            public Observable<ChangeData> OnModifierChanged { get; }
            public StatAsset SourceAsset { get; }
            public ReadOnlyReactiveProperty<float> ROBaseValue { get; }
            public float CurrentValue { get; }
            public IReadOnlyCollection<GUID> Modifiers { get; }
            public bool HasModifier(GUID id);
            public StatModifier GetModifier(GUID id);
        }

        public struct ChangeData
        {
            public ChangeType Type;
            public GUID ModifierId;
        }

        public enum ChangeType
        {
            ADDED,
            REMOVED
        }
    }
}