// Standalone adapters for exercising production save-system code without Unity.
// They replace only the UnityEngine and R3 surface the module uses; Unity serialization, the Inspector and
// file paths of a real player are not emulated.
namespace UnityEngine
{
    public class Object { public string name = ""; }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject, new() => new();
    }

    [AttributeUsage(AttributeTargets.Field)] public sealed class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.Field)] public sealed class SerializeReference : Attribute { }
    [AttributeUsage(AttributeTargets.Field)] public sealed class TooltipAttribute(string tooltip) : Attribute { }
    [AttributeUsage(AttributeTargets.Field)] public sealed class TextAreaAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Field)] public sealed class MinAttribute(float min) : Attribute { }
    [AttributeUsage(AttributeTargets.Class)] public sealed class CreateAssetMenuAttribute : Attribute { public string menuName = "", fileName = ""; }

    public static class Debug
    {
        public static readonly List<string> Warnings = new();
        public static readonly List<string> Errors = new();
        public static void Log(object message) { }
        public static void LogWarning(object message) => Warnings.Add(message.ToString()!);
        public static void LogWarning(object message, Object context) => LogWarning(message);
        public static void LogError(object message) => Errors.Add(message.ToString()!);
        public static void LogError(object message, Object context) => LogError(message);
    }

    // Computed properties mirror Unity's, so a serializer without the storage converters would loop or leak them.
    public struct Vector2(float x, float y)
    {
        public float x = x, y = y;
        public Vector2 normalized => this;
        public float magnitude => MathF.Sqrt(x * x + y * y);
    }

    public struct Vector3(float x, float y, float z)
    {
        public float x = x, y = y, z = z;
        public Vector3 normalized => this;
        public float magnitude => MathF.Sqrt(x * x + y * y + z * z);
    }

    public struct Color(float r, float g, float b, float a)
    {
        public float r = r, g = g, b = b, a = a;
        public float grayscale => (r + g + b) / 3f;
        public Color linear => this;
    }
}

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class SerializeReferenceDropdownAttribute : Attribute { }

namespace VContainer { public interface IObjectResolver { } }

namespace R3
{
    public readonly struct Unit { public static readonly Unit Default = default; }

    public abstract class Observable<T>
    {
        public abstract IDisposable Subscribe(Action<T> onNext);
    }

    public sealed class Subject<T> : Observable<T>, IDisposable
    {
        private readonly List<Action<T>> _observers = new();

        public override IDisposable Subscribe(Action<T> onNext)
        {
            _observers.Add(onNext);
            return new Subscription(() => _observers.Remove(onNext));
        }

        public void OnNext(T value)
        {
            foreach (var observer in _observers.ToArray()) observer(value);
        }

        public void Dispose() => _observers.Clear();

        private sealed class Subscription(Action dispose) : IDisposable
        {
            public void Dispose() => dispose();
        }
    }
}
