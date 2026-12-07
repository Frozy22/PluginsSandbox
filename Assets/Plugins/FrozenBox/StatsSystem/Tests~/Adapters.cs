// Standalone adapters for exercising production stat/reconciliation code without Unity.
// These do not emulate NGO transport, generated RPCs, or anticipation acknowledgement counters.
using System.Collections;
using System.Diagnostics.CodeAnalysis;
namespace UnityEngine
{
    public class Object { public string name = ""; }
    public class ScriptableObject : Object { }
    [AttributeUsage(AttributeTargets.Field)] public sealed class SerializeField : Attribute { }
    public enum RuntimeInitializeLoadType { BeforeSceneLoad }
    [AttributeUsage(AttributeTargets.Method)] public sealed class RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType loadType) : Attribute { }
    [AttributeUsage(AttributeTargets.Class)] public sealed class CreateAssetMenuAttribute : Attribute { public string menuName = "", fileName = ""; }
    public readonly record struct GUID(System.Guid Value)
    {
        public static GUID Generate() => new(System.Guid.NewGuid());
        public bool Empty() => Value == System.Guid.Empty;
    }
}
namespace UnityEngine.Assertions
{
    public static class Assert
    {
        public static void IsTrue(bool value, string? message = null) { if (!value) throw new Exception(message ?? "Assertion failed"); }
        public static void IsFalse(bool value, string? message = null) => IsTrue(!value, message);
    }
}
namespace FrozenBox.Serialization { }
namespace FrozenBox.Utils
{
    public struct FloatRange { public float Min, Max; public static FloatRange PositiveUnlimited => new() { Max = float.MaxValue }; public float Clamp(float x) => Math.Clamp(x, Min, Max); }
    public static class FrAssert
    {
        public static void IsNotNull([NotNull] object? value) { if (value == null) throw new Exception("Null"); }
        public static void IsInRange(float value, FloatRange range) => UnityEngine.Assertions.Assert.IsTrue(range.Clamp(value) == value);
    }
}
namespace ObservableCollections { public class ObservableHashSet<T> : HashSet<T> { } }
namespace R3
{
    public struct Unit { public static Unit Default => default; }
    public class Observable<T>
    {
        protected readonly List<Action<T>> Handlers = new();
        public virtual IDisposable Subscribe(Action<T> callback) { Handlers.Add(callback); return new ActionDisposable(() => Handlers.Remove(callback)); }
        public void Dispose() => Handlers.Clear();
    }
    public class Subject<T> : Observable<T> { public void OnNext(T value) { foreach (var callback in Handlers.ToArray()) callback(value); } }
    public class ReadOnlyReactiveProperty<T> : Observable<T> { }
    public class ReactiveProperty<T> : ReadOnlyReactiveProperty<T>
    {
        private T _value;
        public ReactiveProperty(T value) => _value = value;
        public T Value { get => _value; set { if (EqualityComparer<T>.Default.Equals(_value, value)) return; _value = value; foreach (var callback in Handlers.ToArray()) callback(value); } }
        public ReadOnlyReactiveProperty<T> ToReadOnlyReactiveProperty() => this;
        public override IDisposable Subscribe(Action<T> callback) { var subscription = base.Subscribe(callback); callback(_value); return subscription; }
    }
    public sealed class ActionDisposable(Action action) : IDisposable { public void Dispose() => action(); }
    public struct DisposableBag
    {
        private List<IDisposable>? _items;
        public void Add(IDisposable item) => (_items ??= new()).Add(item);
        public void Dispose() { if (_items != null) foreach (var item in _items) item.Dispose(); _items?.Clear(); }
    }
    public static class DisposableExtensions { public static void AddTo(this IDisposable item, ref DisposableBag bag) => bag.Add(item); }
}
namespace Unity.Netcode
{
    public interface IReaderWriter { }
    public interface INetworkSerializeByMemcpy { }
    public interface INetworkSerializable { void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter; }
    public sealed class Wire : IReaderWriter { public readonly List<object?> Values = new(); public int Position; }
    public readonly struct FastBufferWriter(Wire wire)
    {
        public void WriteValueSafe<T>(T value) => wire.Values.Add(value);
        public void WriteNetworkSerializable<T>(in T value) where T : INetworkSerializable
            => value.NetworkSerialize(new BufferSerializer<Wire>(wire, false));
    }
    public readonly struct FastBufferReader(Wire wire)
    {
        public void ReadValueSafe<T>(out T value) => value = (T)wire.Values[wire.Position++]!;
        public void ReadNetworkSerializable<T>(out T value) where T : INetworkSerializable, new()
        {
            value = new T();
            value.NetworkSerialize(new BufferSerializer<Wire>(wire, true));
        }
    }
    public static class UserNetworkVariableSerialization<T>
    {
        public delegate void WriteValueDelegate(FastBufferWriter writer, in T value);
        public delegate void ReadValueDelegate(FastBufferReader reader, out T value);
        public delegate void DuplicateValueDelegate(in T value, ref T copy);
        public delegate void WriteDeltaDelegate(FastBufferWriter writer, in T value, in T previous);
        public delegate void ReadDeltaDelegate(FastBufferReader reader, ref T value);
        public static WriteValueDelegate? WriteValue;
        public static ReadValueDelegate? ReadValue;
        public static DuplicateValueDelegate? DuplicateValue;
        public static WriteDeltaDelegate? WriteDelta;
        public static ReadDeltaDelegate? ReadDelta;
    }
    public readonly struct BufferSerializer<T>(Wire wire, bool reader) where T : IReaderWriter
    {
        public bool IsReader => reader;
        public void SerializeValue<TValue>(ref TValue value)
        {
            if (typeof(INetworkSerializable).IsAssignableFrom(typeof(TValue)))
            {
                var boxed = (INetworkSerializable)(object)value!;
                boxed.NetworkSerialize(this);
                value = (TValue)boxed;
            }
            else if (reader) value = (TValue)wire.Values[wire.Position++]!;
            else wire.Values.Add(value);
        }
    }
    public struct ForceNetworkSerializeByMemcpy<T> { public T Value; }
    public enum NetworkVariableReadPermission { Everyone, Owner }
    public enum NetworkVariableWritePermission { Server, Owner }
    // Distributed Authority: the owner is the authority of its object.
    public class NetworkBehaviour
    {
        public bool HasAuthority, IsSpawned;
        public virtual void OnNetworkSpawn() { IsSpawned = true; }
        public virtual void OnNetworkDespawn() { IsSpawned = false; }
        public virtual void OnDestroy() { }
        public virtual void OnLostOwnership() { HasAuthority = false; }
        public virtual void OnGainedOwnership() { HasAuthority = true; }
    }
    // Local writes stay local; Receive models a replicated update arriving on another peer.
    public class NetworkVariable<T>(T value = default!, NetworkVariableReadPermission read = NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission write = NetworkVariableWritePermission.Server)
    {
        public delegate void OnValueChangedDelegate(T previousValue, T newValue);
        public OnValueChangedDelegate? OnValueChanged;
        private T _value = value;
        public int Writes;
        public T Value
        {
            get => _value;
            set { var previous = _value; _value = value; Writes++; OnValueChanged?.Invoke(previous, value); }
        }
        public void Receive(T newValue) => Value = newValue;
    }
}
namespace FrozenBox.StatsSystem
{
    public class StatsDescAsset : UnityEngine.ScriptableObject { public StatsDesc Desc = null!; }
    public class StatsDesc { public Func<Stats> Factory = null!; public Stats Create() => Factory(); }
}
namespace FrozenBox.StatsSystem.Network
{
    public class StatsLibrary
    {
        public readonly record struct Reference(StatAsset Asset) { public StatAsset Get() => Asset; }
    }
}
namespace FrozenBox.Inspector.Runtime
{
    [AttributeUsage(AttributeTargets.Field)] public sealed class GuidGenAttribute : Attribute { }
}
namespace FrozenBox
{
    public class SaturationProgress
    {
        public float CurrentValue = 100;
        private event Action<float, float>? Changed;
        public IDisposable SubscribeToValueChanged(Action<float, float> callback, bool unused = false)
        {
            Changed += callback;
            return new R3.ActionDisposable(() => Changed -= callback);
        }
        public void Set(float value) { var previous = CurrentValue; CurrentValue = value; Changed?.Invoke(previous, value); }
    }
}
