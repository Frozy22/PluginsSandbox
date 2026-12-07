using System;
using System.Collections.Generic;
using System.Linq;
using FrozenBox.Fsm.States;
using FrozenBox.Fsm.Transitions;
using FrozenBox.Signals;
using FrozenBox.Utils;
using UnityEngine.Assertions;

namespace FrozenBox.Fsm
{
    public class Fsm<TStateKey> : IDisposable where TStateKey : struct
    {
        public event Action<IState<TStateKey>>? OnEnterState;
        public event Action<IState<TStateKey>>? OnExitState;

        public bool IsBuilded { get; private set; }
        public SignalsBus SignalsBus { get; } = new();

        public IState<TStateKey>? CurrentState { get; private set; }
        public IState<TStateKey>? PreviousState { get; private set; }

        private readonly Dictionary<TStateKey, IState<TStateKey>> _states = new();
        private readonly Dictionary<TStateKey, Dictionary<TStateKey, ITransition<TStateKey>>> _transitions = new();
        private readonly Dictionary<TStateKey, ITransition<TStateKey>> _fromAnyTransitions = new();

        private Dictionary<TStateKey, ITransition<TStateKey>>? _currentTransitions;
        private bool _canAutoTransition = true;

        public bool CanAutoTransition
        {
            get => _canAutoTransition;
            set
            {
                Assert.IsFalse(IsBuilded);
                _canAutoTransition = value;
            }
        }

        public void FinalizeBuild(TStateKey initialState)
        {
            Assert.IsFalse(IsBuilded);
            Assert.IsTrue(_states.ContainsKey(initialState));

            IsBuilded = true;
            SignalsBus.FinalizeBuild();

            foreach (var state in _states.Values)
            {
                PreInitializeState(state);
                state.Initialize(this);
            }

            foreach (var transition in _transitions.Values.SelectMany(transitions => transitions.Values))
            {
                PreInitializeTransition(transition);
                transition.Initialize(this);
            }

            foreach (var transition in _fromAnyTransitions.Values)
            {
                PreInitializeTransition(transition);
                transition.Initialize(this);
            }

            FinalizeBuildInner();

            ForceChangeState(initialState);
        }

        protected virtual void PreInitializeState(IState<TStateKey> state)
        {
        }

        protected virtual void PreInitializeTransition(ITransition<TStateKey> transition)
        {
        }

        protected virtual void FinalizeBuildInner()
        {
        }

        public void Update(float deltaTime)
        {
            Assert.IsTrue(IsBuilded);
            FrAssert.IsNotNull(CurrentState);

            CurrentState.Update(deltaTime);

            if (_canAutoTransition && CurrentState.CanExit())
            {
                FrAssert.IsNotNull(_currentTransitions);
                var transition = _currentTransitions.FirstOrDefault(pair => pair.Value.CanDo()).Value ??
                                 _fromAnyTransitions.FirstOrDefault(pair =>
                                     !pair.Key.Equals(CurrentState.Key) && pair.Value.CanDo()).Value;

                transition?.ForceDo();
            }

            UpdateInner();
        }

        protected virtual void UpdateInner()
        {
        }

        public void Dispose()
        {
            TerminateInner();

            foreach (var transition in _transitions.Values.SelectMany(transitions => transitions.Values))
                transition.Dispose();

            foreach (var transition in _fromAnyTransitions.Values)
                transition.Dispose();

            foreach (var state in _states.Values)
                state.Dispose();
        }

        protected virtual void TerminateInner()
        {
        }

        public void AddState(IState<TStateKey> state)
        {
            Assert.IsFalse(IsBuilded);

            Assert.IsFalse(_states.ContainsKey(state.Key));

            _states.Add(state.Key, state);
            _transitions.Add(state.Key, new Dictionary<TStateKey, ITransition<TStateKey>>());
        }

        public void AddTransition(ITransition<TStateKey> transition)
        {
            Assert.IsFalse(IsBuilded);

            Assert.IsTrue(_states.ContainsKey(transition.StateFrom));
            Assert.IsTrue(_states.ContainsKey(transition.StateTo));

            Assert.IsFalse(_transitions[transition.StateFrom].ContainsKey(transition.StateTo));

            _transitions[transition.StateFrom].Add(transition.StateTo, transition);
        }

        public void AddFromAnyTransition(ITransition<TStateKey> transition)
        {
            Assert.IsFalse(IsBuilded);

            Assert.IsTrue(transition.StateFrom.Equals(default(TStateKey)));
            Assert.IsTrue(_states.ContainsKey(transition.StateTo));

            Assert.IsFalse(_fromAnyTransitions.ContainsKey(transition.StateTo));

            _fromAnyTransitions.Add(transition.StateTo, transition);
        }

        public bool CanChangeState(TStateKey stateTo)
        {
            FrAssert.IsNotNull(CurrentState);
            FrAssert.IsNotNull(_currentTransitions);

            return CurrentState.CanExit()
                   && _currentTransitions.ContainsKey(stateTo) && _currentTransitions[stateTo].CanDo()
                   || _fromAnyTransitions.ContainsKey(stateTo) && _fromAnyTransitions[stateTo].CanDo();
        }

        public void ChangeState(TStateKey stateTo)
        {
            Assert.IsTrue(CanChangeState(stateTo));

            ForceChangeState(stateTo);
        }

        public void ForceChangeState(TStateKey stateTo)
        {
            if (CurrentState != null)
            {
                Assert.AreNotEqual(CurrentState.Key, stateTo);
                CurrentState.Exit();
                OnExitState?.Invoke(CurrentState);
            }

            PreviousState = CurrentState;
            CurrentState = _states[stateTo];
            _currentTransitions = _transitions[stateTo];
            CurrentState.Enter();
            OnEnterState?.Invoke(CurrentState);
        }
    }
}