using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace FrozenBox.SaveSystem
{
    /// <summary>
    /// A value written in the Inspector through [SerializeReference]: a default of a storage key or the
    /// value of a migration step. Converted to JSON with the storage serializer.
    /// </summary>
    [Serializable]
    public abstract class StorageValue
    {
        public abstract JToken ToToken(JsonSerializer serializer);
    }

    [Serializable]
    public abstract class StorageValue<T> : StorageValue
    {
        [SerializeField] private T _value = default!;

        public T Value
        {
            get => _value;
            set => _value = value;
        }

        public override JToken ToToken(JsonSerializer serializer) =>
            _value is null ? JValue.CreateNull() : JToken.FromObject(_value, serializer);
    }

    [Serializable] public sealed class BoolStorageValue : StorageValue<bool> { }

    [Serializable] public sealed class IntStorageValue : StorageValue<int> { }

    [Serializable] public sealed class FloatStorageValue : StorageValue<float> { }

    [Serializable] public sealed class StringStorageValue : StorageValue<string> { }

    [Serializable] public sealed class Vector2StorageValue : StorageValue<Vector2> { }

    [Serializable] public sealed class Vector3StorageValue : StorageValue<Vector3> { }

    [Serializable] public sealed class ColorStorageValue : StorageValue<Color> { }

    /// <summary>
    /// Base of an enum default. Unity cannot show an open generic in the type dropdown, so each enum gets a
    /// one-line sealed subclass next to it. Enums are stored by name.
    /// </summary>
    [Serializable]
    public abstract class EnumStorageValue<TEnum> : StorageValue<TEnum> where TEnum : struct, Enum { }

    /// <summary>Any other value (an object, a list) written as raw JSON.</summary>
    [Serializable]
    public sealed class JsonStorageValue : StorageValue
    {
        [SerializeField, TextArea] private string _json = "null";

        public string Json
        {
            get => _json;
            set => _json = value;
        }

        public override JToken ToToken(JsonSerializer serializer) => JToken.Parse(_json);
    }
}
