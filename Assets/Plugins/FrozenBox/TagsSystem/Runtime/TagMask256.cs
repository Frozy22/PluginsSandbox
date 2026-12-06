using System;
using System.Diagnostics;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// Blittable 256-bit mask. Fields are public on purpose: Netcode for Entities replicates
    /// only public fields of a <c>[GhostField]</c> struct. Burst-compatible: no managed calls.
    /// </summary>
    [Serializable]
    public struct TagMask256 : IEquatable<TagMask256>
    {
        public const int Capacity = 256;

        public ulong U0;
        public ulong U1;
        public ulong U2;
        public ulong U3;

        public static readonly TagMask256 Empty = default;
        public static readonly TagMask256 All = new(ulong.MaxValue, ulong.MaxValue, ulong.MaxValue, ulong.MaxValue);

        public TagMask256(ulong u0, ulong u1, ulong u2, ulong u3)
        {
            U0 = u0;
            U1 = u1;
            U2 = u2;
            U3 = u3;
        }

        public readonly bool IsEmpty => (U0 | U1 | U2 | U3) == 0;

        public readonly int Count => PopCount(U0) + PopCount(U1) + PopCount(U2) + PopCount(U3);

        /// <summary>Mask with one bit. Out of range: throws in the Editor and development builds, empty mask otherwise.</summary>
        public static TagMask256 Bit(int index)
        {
            CheckIndex(index);
            if ((uint)index >= Capacity) return Empty;
            var bit = 1ul << (index & 63);
            return (index >> 6) switch
            {
                0 => new TagMask256(bit, 0, 0, 0),
                1 => new TagMask256(0, bit, 0, 0),
                2 => new TagMask256(0, 0, bit, 0),
                _ => new TagMask256(0, 0, 0, bit),
            };
        }

        public readonly bool HasBit(int index)
        {
            if ((uint)index >= Capacity) return false;
            var word = (index >> 6) switch { 0 => U0, 1 => U1, 2 => U2, _ => U3 };
            return (word & (1ul << (index & 63))) != 0;
        }

        public readonly TagMask256 WithBit(int index) => this | Bit(index);
        public readonly TagMask256 WithoutBit(int index) => this & ~Bit(index);

        /// <summary>True when at least one bit is set in both masks.</summary>
        public readonly bool Intersects(in TagMask256 other)
            => ((U0 & other.U0) | (U1 & other.U1) | (U2 & other.U2) | (U3 & other.U3)) != 0;

        /// <summary>True when every bit of <paramref name="other"/> is set in this mask.</summary>
        public readonly bool ContainsAll(in TagMask256 other)
            => (U0 & other.U0) == other.U0 && (U1 & other.U1) == other.U1
                                           && (U2 & other.U2) == other.U2 && (U3 & other.U3) == other.U3;

        /// <summary>Iterates indices of set bits in ascending order without allocations.</summary>
        public readonly BitEnumerator GetEnumerator() => new(this);

        public readonly bool Equals(TagMask256 other)
            => U0 == other.U0 && U1 == other.U1 && U2 == other.U2 && U3 == other.U3;

        public override readonly bool Equals(object? obj) => obj is TagMask256 other && Equals(other);
        public override readonly int GetHashCode() => HashCode.Combine(U0, U1, U2, U3);
        public override readonly string ToString() => $"{U3:X16}{U2:X16}{U1:X16}{U0:X16}";

        public static bool operator ==(TagMask256 left, TagMask256 right) => left.Equals(right);
        public static bool operator !=(TagMask256 left, TagMask256 right) => !left.Equals(right);

        public static TagMask256 operator ~(TagMask256 value) => new(~value.U0, ~value.U1, ~value.U2, ~value.U3);

        public static TagMask256 operator &(TagMask256 a, TagMask256 b)
            => new(a.U0 & b.U0, a.U1 & b.U1, a.U2 & b.U2, a.U3 & b.U3);

        public static TagMask256 operator |(TagMask256 a, TagMask256 b)
            => new(a.U0 | b.U0, a.U1 | b.U1, a.U2 | b.U2, a.U3 | b.U3);

        public static TagMask256 operator ^(TagMask256 a, TagMask256 b)
            => new(a.U0 ^ b.U0, a.U1 ^ b.U1, a.U2 ^ b.U2, a.U3 ^ b.U3);

        private static int PopCount(ulong value)
        {
            value -= (value >> 1) & 0x5555555555555555ul;
            value = (value & 0x3333333333333333ul) + ((value >> 2) & 0x3333333333333333ul);
            value = (value + (value >> 4)) & 0x0F0F0F0F0F0F0F0Ful;
            return (int)((value * 0x0101010101010101ul) >> 56);
        }

        private static int TrailingZeroCount(ulong value)
        {
            var count = 0;
            if ((value & 0xFFFFFFFFul) == 0) { count += 32; value >>= 32; }
            if ((value & 0xFFFFul) == 0) { count += 16; value >>= 16; }
            if ((value & 0xFFul) == 0) { count += 8; value >>= 8; }
            if ((value & 0xFul) == 0) { count += 4; value >>= 4; }
            if ((value & 0x3ul) == 0) { count += 2; value >>= 2; }
            if ((value & 0x1ul) == 0) count += 1;
            return count;
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_ASSERTIONS")]
        private static void CheckIndex(int index)
        {
            if ((uint)index >= Capacity)
                throw new ArgumentOutOfRangeException(nameof(index), "Tag index must be in range 0..255.");
        }

        public struct BitEnumerator
        {
            private TagMask256 _remaining;
            private int _word;

            internal BitEnumerator(TagMask256 mask)
            {
                _remaining = mask;
                _word = 0;
                Current = -1;
            }

            public int Current { get; private set; }

            public bool MoveNext()
            {
                while (_word < 4)
                {
                    var value = _word switch { 0 => _remaining.U0, 1 => _remaining.U1, 2 => _remaining.U2, _ => _remaining.U3 };
                    if (value != 0)
                    {
                        var bit = TrailingZeroCount(value);
                        value &= value - 1;
                        switch (_word)
                        {
                            case 0: _remaining.U0 = value; break;
                            case 1: _remaining.U1 = value; break;
                            case 2: _remaining.U2 = value; break;
                            default: _remaining.U3 = value; break;
                        }

                        Current = (_word << 6) + bit;
                        return true;
                    }

                    _word++;
                }

                return false;
            }
        }
    }
}
