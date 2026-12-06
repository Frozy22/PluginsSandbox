using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace FrozenBox.TagsSystem.Tests
{
    public class TagMaskTests
    {
        [TestCase(0)]
        [TestCase(63)]
        [TestCase(64)]
        [TestCase(128)]
        [TestCase(255)]
        public void Bit_SetsOnlyThatIndex(int index)
        {
            var mask = TagMask256.Bit(index);

            Assert.IsTrue(mask.HasBit(index));
            Assert.AreEqual(1, mask.Count);
            if (index > 0) Assert.IsFalse(mask.HasBit(index - 1));
            if (index < 255) Assert.IsFalse(mask.HasBit(index + 1));
        }

        [Test]
        public void Bit_OutOfRange_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => TagMask256.Bit(256));
            Assert.Throws<ArgumentOutOfRangeException>(() => TagMask256.Bit(-1));
        }

        [Test]
        public void BinaryOperators_UseBothOperands()
        {
            // Regression: Handle256 combined the left operand with itself.
            var a = TagMask256.Bit(1) | TagMask256.Bit(100);
            var b = TagMask256.Bit(100) | TagMask256.Bit(200);

            Assert.AreEqual(TagMask256.Bit(100), a & b);
            Assert.AreEqual(TagMask256.Bit(1) | TagMask256.Bit(100) | TagMask256.Bit(200), a | b);
            Assert.AreEqual(TagMask256.Bit(1) | TagMask256.Bit(200), a ^ b);
        }

        [Test]
        public void Complement_FlipsAllBits()
        {
            var mask = ~TagMask256.Bit(70);

            Assert.IsFalse(mask.HasBit(70));
            Assert.AreEqual(255, mask.Count);
        }

        [Test]
        public void IntersectsAndContainsAll()
        {
            var set = TagMask256.Bit(3) | TagMask256.Bit(130);

            Assert.IsTrue(set.Intersects(TagMask256.Bit(130)));
            Assert.IsFalse(set.Intersects(TagMask256.Bit(4)));
            Assert.IsTrue(set.ContainsAll(TagMask256.Bit(3)));
            Assert.IsFalse(set.ContainsAll(TagMask256.Bit(3) | TagMask256.Bit(4)));
            Assert.IsTrue(set.ContainsAll(TagMask256.Empty));
        }

        [Test]
        public void Enumerator_YieldsSetBitsInOrder()
        {
            var mask = TagMask256.Bit(255) | TagMask256.Bit(0) | TagMask256.Bit(64) | TagMask256.Bit(63);
            var indices = new List<int>();
            foreach (var index in mask) indices.Add(index);

            CollectionAssert.AreEqual(new[] { 0, 63, 64, 255 }, indices);
        }

        [Test]
        public void WithAndWithoutBit()
        {
            var mask = TagMask256.Empty.WithBit(10).WithBit(20).WithoutBit(10);

            Assert.AreEqual(TagMask256.Bit(20), mask);
        }
    }

    public class TagIdentityTests
    {
        private const string GuidA = "52d8e65fbf97b4c48b89fbd0effba746";
        private const string GuidB = "7b2a9296638c27c47b1b58b6eb7ecd0b";

        [Test]
        public void SourceId_IsDeterministicAndValid()
        {
            var a = TagsSourceId.FromAssetGuid(GuidA);

            Assert.IsTrue(a.IsValid);
            Assert.AreEqual(a, TagsSourceId.FromAssetGuid(GuidA));
            Assert.AreEqual(a, TagsSourceId.FromAssetGuid(GuidA.ToUpperInvariant()));
            Assert.AreNotEqual(a, TagsSourceId.FromAssetGuid(GuidB));
        }

        [Test]
        public void SourceId_RejectsMalformedGuid()
        {
            Assert.Throws<ArgumentException>(() => TagsSourceId.FromAssetGuid("abc"));
            Assert.Throws<ArgumentException>(() => TagsSourceId.FromAssetGuid(new string('z', 32)));
        }

        [Test]
        public void TagGuid_RoundTripsThroughText()
        {
            var guid = TagGuid.NewGuid();

            Assert.IsFalse(guid.IsEmpty);
            Assert.AreNotEqual(guid, TagGuid.NewGuid());
            Assert.IsTrue(TagGuid.TryParse(guid.ToString(), out var parsed));
            Assert.AreEqual(guid, parsed);
            Assert.IsFalse(TagGuid.TryParse("not a guid", out _));
        }

        [TestCase(256)]
        [TestCase(-1)]
        public void TagHandle_OutOfRangeIndex_IsInvalidNotWrapped(int index)
        {
            var handle = new TagHandle(new TagsSourceId(5), index, TagMask256.All);

            Assert.IsFalse(handle.IsValid);
            Assert.AreNotEqual(new TagHandle(new TagsSourceId(5), index & 0xFF, TagMask256.All), handle);
        }

        [Test]
        public void DefaultHandles_AreInvalid()
        {
            var flags = new FlagsHandle(new TagsSourceId(5), TagMask256.All);

            Assert.IsFalse(default(TagHandle).IsValid);
            Assert.IsFalse(flags.HasTag(default));
            Assert.IsFalse(flags.HasTagExact(default));
        }
    }

    public class TagNameRulesTests
    {
        [TestCase("Fire")]
        [TestCase("_private")]
        [TestCase("Dot2")]
        [TestCase("snake_case")]
        public void Accepts(string name) => Assert.IsNull(TagNameRules.Validate(name));

        [TestCase("")]
        [TestCase(null)]
        [TestCase("2Fast")]
        [TestCase("Fire-Dot")]
        [TestCase("Fire Dot")]
        [TestCase("Fire.Dot")]
        [TestCase("Fire|Dot")]
        [TestCase("Огонь")]
        [TestCase("class")]
        [TestCase("Tag")]
        [TestCase("__GHOST")]
        public void Rejects(string? name) => Assert.IsNotNull(TagNameRules.Validate(name));

        [TestCase("1", "_1")]
        [TestCase("New TAG", "New_TAG")]
        [TestCase("", "NewTag")]
        [TestCase(null, "NewTag")]
        [TestCase("class", "class_")]
        [TestCase("Tag", "Tag_")]
        [TestCase("__GHOST", "_GHOST")]
        [TestCase("Огонь", "NewTag")]
        [TestCase("Fire Огонь", "Fire______")]
        [TestCase("Fire", "Fire")]
        public void Sanitize_ProducesValidNames(string? input, string expected)
        {
            var result = TagNameRules.Sanitize(input);

            Assert.AreEqual(expected, result);
            Assert.IsNull(TagNameRules.Validate(result));
        }
    }
}
