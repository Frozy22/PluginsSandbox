using FrozenBox.Utils;
using UnityEngine.Assertions;
using UnityEngine.UIElements;

namespace FrozenBox.Inspector.Runtime
{
    /// <summary>
    /// Element bound to a value while it is attached to a panel.
    /// <see cref="BindToValue"/> and <see cref="UnbindFromValue"/> are always called in pairs:
    /// the binding is applied on attach (or on <c>Bind</c> when already attached) and released on detach
    /// (or on <c>Unbind</c>). Detaching keeps <see cref="Value"/>, so the element binds again when re-attached.
    /// </summary>
    public abstract class RuntimeBindableElement<T> : VisualElement
    {
        private bool _hasValue;
        private bool _isBound;

        public T? Value { get; private set; }

        protected RuntimeBindableElement()
        {
            RegisterCallback<AttachToPanelEvent>(HandleAttachToPanel);
            RegisterCallback<DetachFromPanelEvent>(HandleDetachFromPanel);
        }

        public void Bind<TValue>(TValue value) where TValue : class, T
        {
            FrAssert.IsNotNull(value);
            SetValue(value);
        }

        public void Bind<TValue>(TValue? value) where TValue : unmanaged, T
        {
            Assert.IsTrue(value.HasValue);
            SetValue(value!.Value);
        }

        protected abstract void BindToValue();
        protected abstract void UnbindFromValue();

        public void Unbind()
        {
            ReleaseBinding();
            Value = default;
            _hasValue = false;
        }

        private void SetValue(T value)
        {
            Unbind();

            Value = value;
            _hasValue = true;

            if (panel != null)
                ApplyBinding();
        }

        private void ApplyBinding()
        {
            if (_isBound || !_hasValue)
                return;

            _isBound = true;
            BindToValue();
        }

        private void ReleaseBinding()
        {
            if (!_isBound)
                return;

            _isBound = false;
            UnbindFromValue();
        }

        private void HandleAttachToPanel(AttachToPanelEvent evt) => ApplyBinding();

        private void HandleDetachFromPanel(DetachFromPanelEvent evt) => ReleaseBinding();
    }
}
