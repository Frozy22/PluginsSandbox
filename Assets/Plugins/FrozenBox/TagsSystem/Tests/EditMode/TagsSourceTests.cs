using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace FrozenBox.TagsSystem.Tests
{
    public class TagsSourceTests
    {
        private TagsSource _source = null!;

        [SetUp]
        public void SetUp()
        {
            _source = ScriptableObject.CreateInstance<TagsSource>();
            _source.SetSourceId(new TagsSourceId(0x1234));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_source);

        private TagHandle Tag(TagNode node)
        {
            Assert.IsTrue(_source.TryGetTag(node.Guid, out var tag), $"Tag '{node.Name}' not found");
            return tag;
        }

        private TagNode Add(string name, TagNode? parent = null) => _source.AddTag(parent?.Guid ?? default, name);

        [Test]
        public void AddTag_AssignsSequentialIndices()
        {
            var damage = Add("Damage");
            var fire = Add("Fire", damage);
            var poison = Add("Poison", damage);

            Assert.AreEqual(new[] { 0, 1, 2 }, new[] { damage.Index, fire.Index, poison.Index });
            Assert.AreEqual(3, _source.Count);
            Assert.AreEqual(TagsSource.Capacity - 3, _source.FreeCount);
        }

        [Test]
        public void AddTag_MakesDuplicateNamesUnique()
        {
            var first = Add("NewTag");
            var second = Add("NewTag");

            Assert.AreEqual("NewTag", first.Name);
            Assert.AreEqual("NewTag1", second.Name);
        }

        [Test]
        public void RenameMoveAndReorder_KeepIndex()
        {
            var damage = Add("Damage");
            var status = Add("Status");
            var fire = Add("Fire", damage);
            var index = fire.Index;

            Assert.IsNull(_source.TryRename(fire.Guid, "Burn"));
            Assert.IsNull(_source.TryMove(fire.Guid, status.Guid));
            Assert.IsNull(_source.TryMove(fire.Guid, default, insertBefore: damage.Guid));

            Assert.AreEqual(index, Tag(fire).Index);
            Assert.AreEqual("Burn", _source.GetFullName(Tag(fire)));
            Assert.AreEqual(fire.Guid, _source.Roots.Select(_source.GetGuid).First());
        }

        [Test]
        public void Subtree_IncludesAllDescendants()
        {
            var damage = Add("Damage");
            var fire = Add("Fire", damage);
            var dot = Add("Dot", fire);
            var poison = Add("Poison", damage);

            var subtree = Tag(damage).Subtree;

            foreach (var node in new[] { damage, fire, dot, poison }) Assert.IsTrue(subtree.HasBit(node.Index));
            Assert.AreEqual(TagMask256.Bit(dot.Index) | TagMask256.Bit(fire.Index), Tag(fire).Subtree);
            Assert.IsTrue(Tag(damage).Contains(Tag(dot)));
            Assert.IsFalse(Tag(fire).Contains(Tag(poison)));
        }

        [Test]
        public void HasTag_IsHierarchical_HasTagExact_IsNot()
        {
            var damage = Add("Damage");
            var fire = Add("Fire", damage);
            var dot = Add("Dot", fire);
            var flags = _source.EmptyFlags.With(Tag(dot));

            Assert.IsTrue(flags.HasTag(Tag(damage)));
            Assert.IsTrue(flags.HasTag(Tag(fire)));
            Assert.IsTrue(flags.HasTag(Tag(dot)));
            Assert.IsFalse(flags.HasTagExact(Tag(damage)));
            Assert.IsTrue(flags.HasTagExact(Tag(dot)));

            // Removing a parent removes only its own explicit bit.
            Assert.IsTrue(flags.With(Tag(damage)).Without(Tag(damage)).HasTag(Tag(damage)));
        }

        [Test]
        public void HasAnyAndHasAll_AreHierarchical()
        {
            var damage = Add("Damage");
            var fire = Add("Fire", damage);
            var status = Add("Status");
            var stun = Add("Stun", status);
            var other = Add("Other");

            var flags = _source.EmptyFlags.With(Tag(fire)).With(Tag(stun));
            var query = _source.EmptyFlags.With(Tag(damage)).With(Tag(status));

            Assert.IsTrue(_source.HasAll(flags, query));
            Assert.IsTrue(_source.HasAny(flags, query));
            Assert.IsFalse(flags.HasAllExact(query));
            Assert.IsFalse(_source.HasAll(flags, query.With(Tag(other))));
            Assert.IsFalse(_source.HasAny(flags, _source.EmptyFlags.With(Tag(other))));
        }

        [Test]
        public void HasAll_WithDeletedTagInQuery_IsFalse()
        {
            var fire = Add("Fire");
            var ice = Add("Ice");
            var query = _source.EmptyFlags.With(Tag(fire)).With(Tag(ice));
            var flags = _source.EmptyFlags.With(Tag(fire));

            _source.RemoveTag(ice.Guid);

            Assert.IsFalse(_source.HasAll(flags, query));
            Assert.IsTrue(_source.HasAny(flags, query));
        }

        [Test]
        public void RemoveTag_RetiresWholeSubtree_AndIndicesAreNotReused()
        {
            var damage = Add("Damage");
            var fire = Add("Fire", damage);
            Add("Dot", fire);
            var poison = Add("Poison", damage);

            _source.RemoveTag(fire.Guid);
            var next = Add("Ice", damage);

            Assert.AreEqual(2, _source.Count - 1);
            CollectionAssert.AreEqual(new[] { 1, 2 }, _source._retiredIndices);
            Assert.AreEqual(4, next.Index);
            Assert.IsFalse(_source.TryGetTag(fire.Guid, out _));
            Assert.IsTrue(_source.TryGetTag(poison.Guid, out _));
        }

        [Test]
        public void AddTagReusingIndex_TakesRetiredIndex()
        {
            var a = Add("A");
            Add("B");
            _source.RemoveTag(a.Guid);

            var reused = _source.AddTagReusingIndex(0, tagName: "C");

            Assert.AreEqual(0, reused.Index);
            Assert.AreEqual(0, _source.RetiredCount);
            Assert.Throws<ArgumentException>(() => _source.AddTagReusingIndex(0));
        }

        [Test]
        public void AddTag_WhenFull_Throws()
        {
            for (var i = 0; i < TagsSource.Capacity; i++) Add("T" + i);

            Assert.IsFalse(_source.CanAddTag);
            Assert.Throws<InvalidOperationException>(() => Add("Overflow"));
            Assert.AreEqual(TagsSource.Capacity, _source.Count);
        }

        [Test]
        public void TryRename_RejectsInvalidAndSiblingDuplicates()
        {
            var damage = Add("Damage");
            Add("Fire", damage);
            var poison = Add("Poison", damage);
            Add("Fire");

            Assert.IsNotNull(_source.TryRename(poison.Guid, "Fire"));
            Assert.IsNotNull(_source.TryRename(poison.Guid, "Fire Dot"));
            Assert.IsNotNull(_source.TryRename(poison.Guid, "class"));
            Assert.AreEqual("Poison", poison.Name);
        }

        [Test]
        public void TryMove_RejectsCyclesAndNameClashes()
        {
            var damage = Add("Damage");
            var fire = Add("Fire", damage);
            Add("Fire");

            Assert.IsNotNull(_source.TryMove(damage.Guid, fire.Guid));
            Assert.IsNotNull(_source.TryMove(damage.Guid, damage.Guid));
            Assert.IsNotNull(_source.TryMove(fire.Guid, default));
        }

        [Test]
        public void Compact_RenumbersAndClearsRetired()
        {
            var a = Add("A");
            var b = Add("B");
            var c = Add("C");
            _source.RemoveTag(b.Guid);

            _source.Compact();

            Assert.AreEqual(0, Tag(a).Index);
            Assert.AreEqual(1, Tag(c).Index);
            Assert.AreEqual(0, _source.RetiredCount);
            Assert.AreEqual(TagsSource.Capacity - 2, _source.FreeCount);
        }

        [Test]
        public void FullNames_AndTryFind()
        {
            var damage = Add("Damage");
            var fire = Add("Fire", damage);
            var dot = Add("Dot", fire);

            Assert.AreEqual("Damage.Fire.Dot", _source.GetFullName(Tag(dot)));
            Assert.IsTrue(_source.TryFind("Damage.Fire", out var found));
            Assert.AreEqual(Tag(fire), found);
            Assert.IsFalse(_source.TryFind("Damage.Ice", out _));
        }

        [Test]
        public void CorruptData_IsReportedNotThrown()
        {
            var a = Add("A");
            var b = Add("B");
            b.Index = a.Index;
            var orphan = Add("Orphan");
            orphan.ParentGuid = TagGuid.NewGuid();
            _source.Invalidate();

            Assert.IsTrue(_source.TryGetTag(a.Guid, out _));
            Assert.IsFalse(_source.TryGetTag(b.Guid, out _));
            Assert.IsTrue(_source.TryGetTag(orphan.Guid, out var orphanTag));
            Assert.IsTrue(_source.Roots.Contains(orphanTag));
            Assert.AreEqual(2, _source.DataIssues.Count);
            Assert.IsTrue(_source.Validate().Count >= 2);
        }

        [Test]
        public void RepairData_FixesMergeCorruption()
        {
            var a = Add("A");
            var b = Add("B");
            var c = Add("C", a);
            b.Index = a.Index;              // duplicate index after a merge
            c.ParentGuid = TagGuid.NewGuid(); // parent deleted in another branch
            _source._retiredIndices.Add(a.Index);
            _source.Invalidate();

            var fixes = _source.RepairData();

            Assert.Greater(fixes, 0);
            Assert.IsEmpty(_source.DataIssues);
            Assert.IsEmpty(_source.Validate());
            Assert.AreEqual(0, Tag(a).Index);
            Assert.AreEqual(3, Tag(b).Index);
            Assert.IsTrue(_source.Roots.Contains(Tag(c)));
            Assert.AreEqual(0, _source.RepairData());
        }

        [Test]
        public void FixNames_MakesNamesValidAndUnique_KeepingIdentity()
        {
            var a = Add("A");
            var b = Add("B");
            var c = Add("C", a);
            a.Name = "1";
            b.Name = "_1";
            c.Name = "";
            var index = a.Index;
            _source.Invalidate();

            var renamed = _source.FixNames();

            Assert.AreEqual(2, renamed);
            Assert.AreEqual("_11", a.Name);
            Assert.AreEqual("NewTag", c.Name);
            Assert.AreEqual(index, Tag(a).Index);
            Assert.IsEmpty(_source.Validate());
        }

        [Test]
        public void HandlesOfAnotherSource_AreRejected()
        {
            var other = ScriptableObject.CreateInstance<TagsSource>();
            try
            {
                other.SetSourceId(new TagsSourceId(0x9999));
                var foreignNode = other.AddTag(default, "X");
                other.TryGetTag(foreignNode.Guid, out var foreign);
                var own = Tag(Add("X"));

                Assert.IsFalse(_source.Contains(foreign));
                Assert.Throws<ArgumentException>(() => _source.GetName(foreign));
                Assert.IsFalse(_source.EmptyFlags.With(own).HasTag(foreign));
                Assert.Throws<InvalidOperationException>(() => _source.EmptyFlags.With(own).With(foreign));
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void TagReference_FollowsRename_AndWarnsOnceWhenDeleted()
        {
            var fire = Add("Fire");
            var reference = new TagReference(_source, fire.Guid);
            Assert.AreEqual(Tag(fire), reference.Tag);

            _source.TryRename(fire.Guid, "Burn");
            Assert.IsTrue(reference.IsValid);

            _source.RemoveTag(fire.Guid);
            LogAssert.Expect(LogType.Warning, new Regex("Missing tag"));
            Assert.IsFalse(reference.IsValid);
            Assert.IsFalse(reference.Tag.IsValid);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void FlagsReference_SkipsDeletedTags()
        {
            var fire = Add("Fire");
            var ice = Add("Ice");
            var reference = new FlagsReference(_source, fire.Guid, ice.Guid);
            Assert.AreEqual(2, reference.Flags.Count);

            _source.RemoveTag(ice.Guid);
            LogAssert.Expect(LogType.Warning, new Regex("missing tag"));

            Assert.AreEqual(1, reference.Flags.Count);
            Assert.IsTrue(reference.Flags.HasTagExact(Tag(fire)));
        }
    }
}
