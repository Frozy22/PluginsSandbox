using UnityEngine;

namespace FrozenBox.Fsm.States
{
    public abstract class MonoBaseState<TStateKey, TFsm> : MonoBehaviour, IState<TStateKey>
        where TFsm : Fsm<TStateKey> where TStateKey : struct
    {
        public abstract TStateKey Key { get; }
        protected TFsm Fsm { get; private set; }

        public void Initialize(Fsm<TStateKey> fsm)
        {
            Fsm = (TFsm)fsm;
            InitializeInner();
        }

        protected virtual void InitializeInner()
        {
        }

        public virtual void Enter()
        {
            //Debug.Log(this.GetType().Name);
        }

        public virtual void Update(float deltaTime)
        {
        }

        public virtual void Exit()
        {
        }

        public virtual bool CanExit() => true;

        public virtual void Dispose()
        {
        }
    }
}