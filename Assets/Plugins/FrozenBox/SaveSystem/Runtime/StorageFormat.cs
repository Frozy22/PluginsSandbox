using System;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FrozenBox.SaveSystem
{
    public enum StorageDecodeStatus
    {
        Ok,

        /// <summary>Not a storage file, truncated, or damaged.</summary>
        Corrupt,

        /// <summary>Written by a newer game with a container format this build does not know.</summary>
        UnsupportedContainer
    }

    public readonly struct StorageDecodeResult
    {
        public StorageDecodeResult(StorageDecodeStatus status, StorageEnvelope? envelope, string? error)
        {
            Status = status;
            Envelope = envelope;
            Error = error;
        }

        public StorageDecodeStatus Status { get; }
        public StorageEnvelope? Envelope { get; }
        public string? Error { get; }
    }

    /// <summary>
    /// Bytes of a storage file or cloud copy: UTF-8 JSON without BOM,
    /// <c>{ "format", "container", "guid", "revision", "baseRevision", "timestamp", "version", "data" }</c>.
    /// </summary>
    public static class StorageFormat
    {
        public const string FormatName = "FrozenBox.Storage";
        public const int ContainerVersion = 1;

        private static readonly UTF8Encoding Utf8 = new(false, true);

        public static byte[] Encode(StorageEnvelope envelope)
        {
            var root = new JObject
            {
                ["format"] = FormatName,
                ["container"] = ContainerVersion,
                ["guid"] = envelope.Guid.ToString("D"),
                ["revision"] = envelope.Revision,
                ["baseRevision"] = envelope.BaseRevision,
                ["timestamp"] = envelope.Timestamp,
                ["version"] = envelope.Version,
                ["data"] = envelope.Data
            };
            return Utf8.GetBytes(root.ToString(Formatting.Indented));
        }

        public static StorageDecodeResult Decode(byte[] bytes)
        {
            JObject root;
            try
            {
                var text = Utf8.GetString(bytes);
                using var reader = new JsonTextReader(new StringReader(text))
                {
                    DateParseHandling = DateParseHandling.None,
                    FloatParseHandling = FloatParseHandling.Double
                };
                root = JObject.Load(reader);
                if (reader.Read()) return Corrupt("Unexpected content after the root object.");
            }
            catch (Exception exception) when (exception is JsonException or ArgumentException or DecoderFallbackException)
            {
                return Corrupt(exception.Message);
            }

            if (root["format"] is not { Type: JTokenType.String } format || (string)format! != FormatName)
                return Corrupt("Not a storage file.");
            if (root["container"] is not { Type: JTokenType.Integer } container) return Corrupt("Missing container version.");
            if (container.Value<int>() > ContainerVersion)
                return new StorageDecodeResult(StorageDecodeStatus.UnsupportedContainer, null,
                    $"Container version {container} is newer than {ContainerVersion}.");

            if (root["guid"] is not { Type: JTokenType.String } guidToken ||
                !Guid.TryParseExact((string)guidToken!, "D", out var guid)) return Corrupt("Invalid guid.");
            if (root["data"] is not JObject data) return Corrupt("Missing data object.");
            if (!TryLong(root, "revision", out var revision) || !TryLong(root, "baseRevision", out var baseRevision) ||
                !TryLong(root, "timestamp", out var timestamp) || !TryLong(root, "version", out var version) ||
                version < 1 || version > int.MaxValue || revision < 0 || baseRevision < 0 || baseRevision > revision)
                return Corrupt("Invalid header numbers.");

            return new StorageDecodeResult(StorageDecodeStatus.Ok, new StorageEnvelope
            {
                Guid = guid,
                Revision = revision,
                BaseRevision = baseRevision,
                Timestamp = timestamp,
                Version = (int)version,
                Data = data
            }, null);
        }

        private static bool TryLong(JObject root, string name, out long value)
        {
            value = 0;
            return root[name] is { Type: JTokenType.Integer } token &&
                   long.TryParse(token.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static StorageDecodeResult Corrupt(string error) => new(StorageDecodeStatus.Corrupt, null, error);
    }
}
