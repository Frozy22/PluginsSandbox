using FrozenBox.TagsSystem.Editor;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FrozenBox.TagsSystem.Tests
{
    public class TagsCodeGeneratorTests
    {
        private const string AssetGuid = "0123456789abcdef0123456789abcdef";
        private TagsSource _source = null!;
        private TagNode _damage = null!;
        private TagNode _fire = null!;
        private TagNode _dot = null!;

        [SetUp]
        public void SetUp()
        {
            _source = ScriptableObject.CreateInstance<TagsSource>();
            _source.name = "Damage";
            _source.SetSourceId(new TagsSourceId(0xABCD1234));
            _source._generateCode = true;
            _source._className = "DamageTags";
            _source._namespace = "Game.Tags";
            _damage = _source.AddTag(default, "Damage");
            _fire = _source.AddTag(_damage.Guid, "Fire");
            _dot = _source.AddTag(_fire.Guid, "Dot");
            _source.AddTag(_damage.Guid, "Poison");
            _source.AddTag(default, "Heal");
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_source);

        private TagsCodeGenerator.Result Generate() => TagsCodeGenerator.Generate(_source, AssetGuid, "Assets/Damage.asset");

        [Test]
        public void Generates_StructGroups_TypedTag_AndHeader()
        {
            var result = Generate();

            Assert.IsTrue(result.Success, string.Join("\n", result.Errors));
            var code = result.Code!;
            StringAssert.StartsWith(TagsCodeGenerator.HeaderMarker, code);
            StringAssert.Contains(TagsCodeGenerator.SourceGuidPrefix + AssetGuid, code);
            StringAssert.Contains("namespace Game.Tags", code);
            StringAssert.Contains("public readonly struct DamageTag ", code);
            StringAssert.Contains("public static partial class DamageTags", code);
            StringAssert.Contains("public const uint SourceIdValue = 0xABCD1234u;", code);
            StringAssert.Contains("public static readonly DamageGroup Damage = new DamageGroup(", code);
            StringAssert.Contains("new DamageGroup.FireGroup(", code);
            StringAssert.Contains("public readonly DamageTag Dot;", code);
            StringAssert.Contains("public static readonly DamageTag Heal = new DamageTag(", code);
            StringAssert.DoesNotContain("HAS_ENTITIES", code);
        }

        [Test]
        public void SubtreeMasksAndIndices_AreEmbedded()
        {
            var code = Generate().Code!;
            // Fire has index 1 and subtree {1, 2} = 0x6.
            StringAssert.Contains($"TagHandle(SourceId, {_fire.Index}, new global::FrozenBox.TagsSystem.TagMask256(0x6UL, 0x0UL, 0x0UL, 0x0UL))", code);
            StringAssert.Contains($"TagHandle(SourceId, {_dot.Index}, new global::FrozenBox.TagsSystem.TagMask256(0x4UL,", code);
        }

        [Test]
        public void Output_IsDeterministic_AndChangesOnRename()
        {
            var first = Generate().Code;
            Assert.AreEqual(first, Generate().Code);

            var hash = TagsCodeGenerator.TreeHash(_source);
            _source.TryRename(_dot.Guid, "Burn");

            Assert.AreNotEqual(hash, TagsCodeGenerator.TreeHash(_source));
            StringAssert.Contains("public readonly DamageTag Burn;", Generate().Code!);
        }

        [Test]
        public void EcsComponent_IsGuardedByDefines()
        {
            _source._generateEcsComponent = true;
            var code = Generate().Code!;

            StringAssert.Contains("#if HAS_ENTITIES", code);
            StringAssert.Contains("public struct DamageTagsData : global::Unity.Entities.IComponentData", code);
            StringAssert.Contains("#if HAS_NETCODE_ENTITIES", code);
            StringAssert.Contains("[global::Unity.Netcode.GhostField]", code);
            StringAssert.Contains("public sealed class DamageTagsBaker : global::Unity.Entities.Baker<global::FrozenBox.TagsSystem.TagsComponent>", code);
            StringAssert.Contains("DependsOn(reference.Source);", code);
        }

        [TestCase("Bad Name")]
        [TestCase("class")]
        [TestCase("")]
        public void InvalidClassName_IsRejected(string className)
        {
            _source._className = className;
            Assert.IsFalse(Generate().Success);
        }

        [TestCase("Game.Data")]
        [TestCase("Game.Source.Tag")]
        public void NamespaceWithTagReservedSegments_IsAccepted(string ns)
        {
            _source._namespace = ns;
            var result = Generate();
            Assert.IsTrue(result.Success, string.Join("\n", result.Errors));
        }

        [Test]
        public void ClassNameUsedByAnotherSource_IsRejected()
        {
            var result = TagsCodeGenerator.Generate(_source, AssetGuid, "Assets/Damage.asset", new[] { "StatusTags", "DamageTags" });

            Assert.IsFalse(result.Success);
            StringAssert.Contains("already used", string.Join("\n", result.Errors));
            Assert.IsTrue(TagsCodeGenerator.Generate(_source, AssetGuid, "Assets/Damage.asset", new[] { "StatusTags" }).Success);
        }

        [Test]
        public void InvalidNamespace_IsRejected()
        {
            _source._namespace = "Game..Tags";
            Assert.IsFalse(Generate().Success);
        }

        [Test]
        public void TagNamedLikeEnclosingType_IsRejected()
        {
            _source.AddTag(default, "DamageTags");
            Assert.IsFalse(Generate().Success);
        }

        [Test]
        public void ChildNamedLikeItsGroupType_IsRejected()
        {
            _source.AddTag(_fire.Guid, "FireGroup");
            var result = Generate();

            Assert.IsFalse(result.Success);
            StringAssert.Contains("FireGroup", string.Join("\n", result.Errors));
        }

        [Test]
        public void GroupTypeClashingWithSibling_IsRejected()
        {
            _source.AddTag(_damage.Guid, "FireGroup");
            Assert.IsFalse(Generate().Success);
        }

        [Test]
        public void MissingSourceId_IsRejected()
        {
            _source.SetSourceId(TagsSourceId.None);
            Assert.IsFalse(Generate().Success);
        }

        [TestCase("DamageTags", "DamageTag")]
        [TestCase("Status", "StatusTag")]
        public void TagTypeName_FollowsClassName(string className, string expected)
            => Assert.AreEqual(expected, TagsCodeGenerator.TagTypeName(className));
    }
}
