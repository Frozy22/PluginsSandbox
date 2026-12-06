using System;
using UnityEngine;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// Stable id of a <see cref="TagsSource"/>: FNV-1a hash of the asset GUID, computed in the Editor and
    /// stored in the asset. Same on every peer and in every build. Zero is reserved for "no source".
    /// </summary>
    [Serializable]
    public struct TagsSourceId : IEquatable<TagsSourceId>
    {
        [SerializeField] private uint _value;

        public static readonly TagsSourceId None = default;

        public TagsSourceId(uint value) => _value = value;

        public readonly uint Value => _value;
        public readonly bool IsValid => _value != 0;

        /// <summary>Hashes a Unity asset GUID (32 hex characters). Never returns <see cref="None"/>.</summary>
        public static TagsSourceId FromAssetGuid(string assetGuid)
        {
            if (assetGuid == null || assetGuid.Length != 32)
                throw new ArgumentException("Asset GUID must be 32 hex characters.", nameof(assetGuid));

            const uint offsetBasis = 2166136261;
            const uint prime = 16777619;
            var hash = offsetBasis;
            for (var i = 0; i < 32; i += 2)
            {
                var value = (HexValue(assetGuid[i]) << 4) | HexValue(assetGuid[i + 1]);
                hash = (hash ^ (uint)value) * prime;
            }

            return new TagsSourceId(hash == 0 ? 1u : hash);
        }

        private static int HexValue(char c) => c switch
        {
            >= '0' and <= '9' => c - '0',
            >= 'a' and <= 'f' => c - 'a' + 10,
            >= 'A' and <= 'F' => c - 'A' + 10,
            _ => throw new ArgumentException($"'{c}' is not a hex character.")
        };

        public readonly bool Equals(TagsSourceId other) => _value == other._value;
        public override readonly bool Equals(object? obj) => obj is TagsSourceId other && Equals(other);
        public override readonly int GetHashCode() => (int)_value;
        public override readonly string ToString() => $"0x{_value:X8}";

        public static bool operator ==(TagsSourceId left, TagsSourceId right) => left.Equals(right);
        public static bool operator !=(TagsSourceId left, TagsSourceId right) => !left.Equals(right);
    }
}
