using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace FrozenBox.SaveSystem
{
    /// <summary>
    /// JSON settings shared by every storage: enums by name, Unity vectors and colors as plain component
    /// objects (their computed properties such as normalized would otherwise loop), no date parsing.
    /// </summary>
    public static class StorageJson
    {
        public static JsonSerializerSettings CreateSettings() => new()
        {
            Converters =
            {
                new StringEnumConverter(),
                new Vector2JsonConverter(),
                new Vector3JsonConverter(),
                new ColorJsonConverter()
            },
            DateParseHandling = DateParseHandling.None,
            FloatParseHandling = FloatParseHandling.Double,
            ReferenceLoopHandling = ReferenceLoopHandling.Error,
            Formatting = Formatting.Indented
        };

        public static JsonSerializer CreateSerializer() => JsonSerializer.Create(CreateSettings());

        private static float ReadFloat(JObject source, string name) =>
            source.TryGetValue(name, out var token) && token.Type is JTokenType.Float or JTokenType.Integer
                ? token.Value<float>()
                : throw new JsonSerializationException($"Missing number '{name}'.");

        private sealed class Vector2JsonConverter : JsonConverter<Vector2>
        {
            public override void WriteJson(JsonWriter writer, Vector2 value, JsonSerializer serializer)
            {
                writer.WriteStartObject();
                writer.WritePropertyName("x");
                writer.WriteValue(value.x);
                writer.WritePropertyName("y");
                writer.WriteValue(value.y);
                writer.WriteEndObject();
            }

            public override Vector2 ReadJson(JsonReader reader, Type objectType, Vector2 existingValue,
                bool hasExistingValue, JsonSerializer serializer)
            {
                var source = JObject.Load(reader);
                return new Vector2(ReadFloat(source, "x"), ReadFloat(source, "y"));
            }
        }

        private sealed class Vector3JsonConverter : JsonConverter<Vector3>
        {
            public override void WriteJson(JsonWriter writer, Vector3 value, JsonSerializer serializer)
            {
                writer.WriteStartObject();
                writer.WritePropertyName("x");
                writer.WriteValue(value.x);
                writer.WritePropertyName("y");
                writer.WriteValue(value.y);
                writer.WritePropertyName("z");
                writer.WriteValue(value.z);
                writer.WriteEndObject();
            }

            public override Vector3 ReadJson(JsonReader reader, Type objectType, Vector3 existingValue,
                bool hasExistingValue, JsonSerializer serializer)
            {
                var source = JObject.Load(reader);
                return new Vector3(ReadFloat(source, "x"), ReadFloat(source, "y"), ReadFloat(source, "z"));
            }
        }

        private sealed class ColorJsonConverter : JsonConverter<Color>
        {
            public override void WriteJson(JsonWriter writer, Color value, JsonSerializer serializer)
            {
                writer.WriteStartObject();
                writer.WritePropertyName("r");
                writer.WriteValue(value.r);
                writer.WritePropertyName("g");
                writer.WriteValue(value.g);
                writer.WritePropertyName("b");
                writer.WriteValue(value.b);
                writer.WritePropertyName("a");
                writer.WriteValue(value.a);
                writer.WriteEndObject();
            }

            public override Color ReadJson(JsonReader reader, Type objectType, Color existingValue,
                bool hasExistingValue, JsonSerializer serializer)
            {
                var source = JObject.Load(reader);
                return new Color(ReadFloat(source, "r"), ReadFloat(source, "g"), ReadFloat(source, "b"),
                    ReadFloat(source, "a"));
            }
        }
    }
}
