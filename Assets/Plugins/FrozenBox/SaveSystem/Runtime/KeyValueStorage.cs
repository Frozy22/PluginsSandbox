using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using R3;
using UnityEngine;

namespace FrozenBox.SaveSystem
{
    /// <summary>
    /// Key-value data of one storage. A stored value wins over the default; a missing or mismatching value
    /// falls back to the default and then to <c>default(T)</c> with a warning, never throws. Main thread only.
    /// Get of a reference type returns a fresh copy: change it and Set it back to keep the change.
    /// </summary>
    public sealed class KeyValueStorage : IDisposable
    {
        private readonly IStorageDefaults _defaults;
        private readonly JsonSerializer _serializer;
        private readonly Subject<string> _changed = new();
        private readonly Subject<Unit> _reloaded = new();
        private readonly HashSet<string> _reportedProblems = new(StringComparer.Ordinal);
        private JObject _data;
        private long _changeVersion;
        private long _savedVersion;
        private bool _reportedReadOnly;

        public KeyValueStorage(string id, IStorageDefaults defaults, JsonSerializer serializer, JObject? data = null)
        {
            Id = id;
            _defaults = defaults;
            _serializer = serializer;
            _data = data ?? new JObject();
        }

        public string Id { get; }

        /// <summary>True when there are changes the save system has not written yet.</summary>
        public bool IsDirty => _changeVersion != _savedVersion;

        /// <summary>
        /// The stored file is from a newer game version or could not be migrated. Changes stay in memory and
        /// are never written, so the file survives for the version that understands it.
        /// </summary>
        public bool IsReadOnly { get; internal set; }

        /// <summary>Key whose stored value was set or removed.</summary>
        public Observable<string> Changed => _changed;

        /// <summary>All data was replaced (cloud sync, clear, expiry): re-read every key you use.</summary>
        public Observable<Unit> Reloaded => _reloaded;

        /// <summary>Keys with a stored value; keys answered by defaults are not listed.</summary>
        public IEnumerable<string> Keys
        {
            get
            {
                foreach (var property in _data.Properties()) yield return property.Name;
            }
        }

        internal long ChangeVersion => _changeVersion;

        public bool Has(string key) => _data.ContainsKey(key);

        public T Get<T>(string key)
        {
            if (TryGet<T>(key, out var value)) return value;
            Report(key, typeof(T), $"Storage '{Id}' has no value or default of type {typeof(T).Name} for '{key}'.");
            return default!;
        }

        /// <summary>Like <see cref="Get{T}"/>, but answers false instead of warning when nothing matches.</summary>
        public bool TryGet<T>(string key, out T value)
        {
            ValidateKey(key);
            if (_data.TryGetValue(key, out var stored))
            {
                if (TryConvert(stored, out value)) return true;
                Report(key, typeof(T),
                    $"Stored '{key}' of storage '{Id}' is not a {typeof(T).Name} ({stored.Type}); the default is used.");
            }

            if (_defaults.TryGetDefault(key, out var fallback))
            {
                if (TryConvert(fallback, out value)) return true;
                Report(key, typeof(T), $"Default of '{key}' in storage '{Id}' is not a {typeof(T).Name}.");
            }

            value = default!;
            return false;
        }

        /// <summary>Stores a value; null removes the stored value so the default applies again.</summary>
        public void Set<T>(string key, T value)
        {
            ValidateKey(key);
            if (value is null)
            {
                Remove(key);
                return;
            }

            var token = JToken.FromObject(value, _serializer);
            if (_data.TryGetValue(key, out var current) && JToken.DeepEquals(current, token)) return;
            _data[key] = token;
            MarkChanged();
            _changed.OnNext(key);
        }

        public bool Remove(string key)
        {
            ValidateKey(key);
            if (!_data.Remove(key)) return false;
            MarkChanged();
            _changed.OnNext(key);
            return true;
        }

        /// <summary>Removes every stored value, so all keys return their defaults.</summary>
        public void Clear()
        {
            if (_data.Count == 0) return;
            _data = new JObject();
            MarkChanged();
            _reloaded.OnNext(Unit.Default);
        }

        /// <summary>Copy of the stored data for writing outside the main thread.</summary>
        internal JObject CreateSnapshot() => (JObject)_data.DeepClone();

        /// <summary>Replaces all data with what was loaded or chosen in a sync; the result counts as saved.</summary>
        internal void Replace(JObject data)
        {
            _data = data;
            _savedVersion = _changeVersion;
            _reloaded.OnNext(Unit.Default);
        }

        /// <summary>Marks the data as changed without a key change, e.g. after a migration or an import.</summary>
        internal void MarkDirty() => _changeVersion++;

        /// <summary>Marks changes up to <paramref name="changeVersion"/> as written.</summary>
        internal void MarkSaved(long changeVersion)
        {
            if (changeVersion > _savedVersion && changeVersion <= _changeVersion) _savedVersion = changeVersion;
        }

        public void Dispose()
        {
            _changed.Dispose();
            _reloaded.Dispose();
        }

        private void MarkChanged()
        {
            _changeVersion++;
            if (!IsReadOnly || _reportedReadOnly) return;
            _reportedReadOnly = true;
            Debug.LogWarning($"Storage '{Id}' is read-only; changes are kept until the game quits but not saved.");
        }

        private bool TryConvert<T>(JToken token, out T value)
        {
            value = default!;
            var type = typeof(T);
            var underlying = Nullable.GetUnderlyingType(type);
            if (token.Type == JTokenType.Null) return !type.IsValueType || underlying != null;
            if (!IsCompatible(token, underlying ?? type)) return false;
            try
            {
                value = token.ToObject<T>(_serializer)!;
                return true;
            }
            catch (Exception exception) when (exception is JsonException or ArgumentException or FormatException
                                                  or InvalidCastException or OverflowException)
            {
                return false;
            }
        }

        private static bool IsCompatible(JToken token, Type type)
        {
            if (type == typeof(bool)) return token.Type == JTokenType.Boolean;
            if (type == typeof(string)) return token.Type == JTokenType.String;
            if (type == typeof(float) || type == typeof(double) || type == typeof(decimal))
                return token.Type is JTokenType.Integer or JTokenType.Float;
            if (type.IsEnum) return IsEnumValue(token, type);
            if (IsInteger(type))
                return token.Type == JTokenType.Integer ||
                       token.Type == JTokenType.Float && Math.Floor(token.Value<double>()) == token.Value<double>();
            return true;
        }

        private static bool IsEnumValue(JToken token, Type type)
        {
            try
            {
                return token.Type switch
                {
                    JTokenType.String => IsDefinedEnum(type, Enum.Parse(type, token.Value<string>()!)),
                    JTokenType.Integer => IsDefinedEnum(type, Enum.ToObject(type, token.Value<long>())),
                    _ => false
                };
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        // Flags combinations are valid without being declared; other enums accept only declared values.
        private static bool IsDefinedEnum(Type type, object value) =>
            type.IsDefined(typeof(FlagsAttribute), false) || Enum.IsDefined(type, value);

        private static bool IsInteger(Type type) =>
            type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte) ||
            type == typeof(uint) || type == typeof(ulong) || type == typeof(ushort) || type == typeof(sbyte);

        private void Report(string key, Type type, string message)
        {
            if (_reportedProblems.Add(key + "|" + type.FullName)) Debug.LogWarning(message);
        }

        private static void ValidateKey(string key)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Storage key must not be empty.", nameof(key));
        }
    }
}
