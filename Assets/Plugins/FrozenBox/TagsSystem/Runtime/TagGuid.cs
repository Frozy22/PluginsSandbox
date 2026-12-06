using System;
using System.Globalization;
using UnityEngine;

namespace FrozenBox.TagsSystem
{
    /// <summary>Stable identity of a tag inside its source. Never changes on rename, reorder or reparent.</summary>
    [Serializable]
    public struct TagGuid : IEquatable<TagGuid>
    {
        [SerializeField] private ulong _hi;
        [SerializeField] private ulong _lo;

        public static readonly TagGuid Empty = default;

        public TagGuid(ulong hi, ulong lo)
        {
            _hi = hi;
            _lo = lo;
        }

        public readonly bool IsEmpty => _hi == 0 && _lo == 0;

        internal readonly ulong Hi => _hi;
        internal readonly ulong Lo => _lo;

        public static TagGuid NewGuid()
        {
            var bytes = Guid.NewGuid().ToByteArray();
            return new TagGuid(BitConverter.ToUInt64(bytes, 0), BitConverter.ToUInt64(bytes, 8));
        }

        public static bool TryParse(string? text, out TagGuid guid)
        {
            guid = default;
            if (text == null || text.Length != 32) return false;
            if (!ulong.TryParse(text.AsSpan(0, 16), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hi)) return false;
            if (!ulong.TryParse(text.AsSpan(16, 16), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var lo)) return false;
            guid = new TagGuid(hi, lo);
            return true;
        }

        public readonly bool Equals(TagGuid other) => _hi == other._hi && _lo == other._lo;
        public override readonly bool Equals(object? obj) => obj is TagGuid other && Equals(other);
        public override readonly int GetHashCode() => HashCode.Combine(_hi, _lo);
        public override readonly string ToString() => $"{_hi:x16}{_lo:x16}";

        public static bool operator ==(TagGuid left, TagGuid right) => left.Equals(right);
        public static bool operator !=(TagGuid left, TagGuid right) => !left.Equals(right);
    }
}
