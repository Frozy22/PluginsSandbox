using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FrozenBox.TagsSystem.Tests
{
    /// <summary>Shared fixture: a source "Damage.Fire.Dot / Damage.Poison / Status.Stun" and tagged objects.</summary>
    public abstract class TagsFixture
    {
        protected TagsSource Source = null!;
        protected TagHandle Damage, Fire, Dot, Poison, Status, Stun;
        private readonly List<Object> _created = new();

        [SetUp]
        public void CreateSource()
        {
            Source = ScriptableObject.CreateInstance<TagsSource>();
            Source.SetSourceId(new TagsSourceId(0x5EED));
            _created.Add(Source);
            Damage = Add("Damage");
            Fire = Add("Fire", Damage);
            Dot = Add("Dot", Fire);
            Poison = Add("Poison", Damage);
            Status = Add("Status");
            Stun = Add("Stun", Status);

            // Handles are snapshots: re-read them now that the tree is complete, so subtrees include children.
            TagHandle Fresh(TagHandle tag) => Source.TryGetTagByIndex(tag.Index, out var fresh) ? fresh : default;
            (Damage, Fire, Dot, Poison, Status, Stun) = (Fresh(Damage), Fresh(Fire), Fresh(Dot), Fresh(Poison), Fresh(Status), Fresh(Stun));
        }

        [TearDown]
        public void DestroyCreated()
        {
            foreach (var obj in _created) Object.DestroyImmediate(obj);
            _created.Clear();
        }

        protected T CreateObject<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            _created.Insert(0, go);
            return go.AddComponent<T>();
        }

        protected FlagsHandle Set(params TagHandle[] tags)
            => tags.Aggregate(Source.EmptyFlags, (flags, tag) => flags.With(tag));

        private TagHandle Add(string name, TagHandle? parent = null)
        {
            var node = Source.AddTag(parent.HasValue ? Source.GetGuid(parent.Value) : default, name);
            Source.TryGetTag(node.Guid, out var tag);
            return tag;
        }
    }

    public class TagsComponentTests : TagsFixture
    {
        [Test]
        public void AddAndRemove_ReturnTrueOnlyOnChange()
        {
            var tags = CreateObject<TagsComponent>("Tags");

            Assert.IsTrue(tags.AddTag(Dot));
            Assert.IsFalse(tags.AddTag(Dot));
            Assert.IsTrue(tags.RemoveTag(Dot));
            Assert.IsFalse(tags.RemoveTag(Dot));
            Assert.IsFalse(tags.AddTag(default));
        }

        [Test]
        public void Queries_AreHierarchical_ExactAreNot()
        {
            var tags = CreateObject<TagsComponent>("Tags");
            tags.AddTag(Dot);
            tags.AddTag(Stun);

            Assert.IsTrue(tags.HasTag(Damage));
            Assert.IsFalse(tags.HasTagExact(Damage));
            Assert.IsTrue(tags.HasAll(Set(Damage, Status)));
            Assert.IsTrue(tags.HasAny(Set(Poison, Fire)));
            Assert.IsFalse(tags.HasAny(Set(Poison)));
            Assert.IsFalse(tags.HasAllExact(Set(Damage, Status)));
            Assert.IsTrue(tags.HasAllExact(Set(Dot, Stun)));
            Assert.AreEqual(Set(Dot, Stun), tags.GetFlags(Source.SourceId));
        }

        [Test]
        public void Events_AreRaisedAfterCommit_RemovedBeforeAdded()
        {
            var tags = CreateObject<TagsComponent>("Tags");
            tags.AddTags(Set(Fire, Poison));
            var log = new List<string>();
            tags.OnTagRemoved += tag => log.Add($"-{Source.GetName(tag)}:{tags.HasTagExact(tag)}");
            tags.OnTagAdded += tag => log.Add($"+{Source.GetName(tag)}:{tags.HasTagExact(tag)}");
            tags.OnFlagsChanged += flags => log.Add($"flags:{flags.Count}");

            // Replace {Fire, Poison} with {Fire, Dot} in one change.
            tags.RemoveTags(Set(Poison));
            log.Add("|");
            tags.AddTag(Dot);

            CollectionAssert.AreEqual(new[] { "-Poison:False", "flags:1", "|", "+Dot:True", "flags:2" }, log);
        }

        [Test]
        public void EventHandles_CarrySubtreeFromTheSource()
        {
            var tags = CreateObject<TagsComponent>("Tags");
            TagHandle added = default;
            tags.OnTagAdded += tag => added = tag;

            tags.AddTag(Fire);

            Assert.AreEqual(Fire, added);
            Assert.AreEqual(Fire.Subtree, added.Subtree);
        }

        [Test]
        public void ResetToInitial_RestoresEmptyStateWithEvents()
        {
            var tags = CreateObject<TagsComponent>("Tags");
            tags.AddTag(Stun);
            var removed = 0;
            tags.OnTagRemoved += _ => removed++;

            tags.ResetToInitial();

            Assert.AreEqual(1, removed);
            Assert.IsTrue(tags.GetFlags(Source.SourceId).IsEmpty);
        }
    }

    public class TaggedObjectsTests : TagsFixture
    {
        [TearDown]
        public void UnregisterAll()
        {
            foreach (var obj in TaggedObjects.GetAll().ToArray()) TaggedObjects.Unregister(obj);
        }

        private TaggedObject CreateTagged(string name, params TagHandle[] tags)
        {
            var obj = CreateObject<TaggedObject>(name);
            foreach (var tag in tags) obj.AddTag(tag);
            TaggedObjects.Register(obj); // OnEnable does not run for plain MonoBehaviours in Edit Mode.
            return obj;
        }

        private static string[] Names(IEnumerable<ITaggedObject> objects)
            => objects.Select(obj => ((Component)obj).name).OrderBy(name => name).ToArray();

        [Test]
        public void Queries_MatchHierarchically_AndExactly()
        {
            CreateTagged("dot", Dot);
            CreateTagged("fire", Fire);
            CreateTagged("stun", Stun);
            CreateTagged("dotAndStun", Dot, Stun);

            CollectionAssert.AreEqual(new[] { "dot", "dotAndStun", "fire" }, Names(TaggedObjects.Get(Damage)));
            CollectionAssert.AreEqual(new[] { "fire" }, Names(TaggedObjects.GetExact(Fire)));
            CollectionAssert.AreEqual(new[] { "dotAndStun" }, Names(TaggedObjects.GetAll(Set(Damage, Status))));
            CollectionAssert.AreEqual(new[] { "dotAndStun", "stun" }, Names(TaggedObjects.GetAny(Set(Poison, Stun))));
            CollectionAssert.AreEqual(new[] { "dotAndStun" }, Names(TaggedObjects.GetAllExact(Set(Dot, Stun))));
            Assert.AreEqual(4, TaggedObjects.GetAll(Source.EmptyFlags).Count());
            Assert.AreEqual(0, TaggedObjects.GetAny(Source.EmptyFlags).Count());
            Assert.AreEqual(0, TaggedObjects.Get(default).Count());
        }

        [Test]
        public void Watch_TracksEnterAndLeave()
        {
            var existing = CreateTagged("existing", Dot);
            var entered = new List<string>();
            var left = new List<string>();
            using var subscription = TaggedObjects.Watch(Fire, obj => entered.Add(((Component)obj).name),
                obj => left.Add(((Component)obj).name));

            var late = CreateTagged("late");
            late.AddTag(Fire);
            existing.RemoveTag(Dot);
            TaggedObjects.Unregister(late);

            CollectionAssert.AreEqual(new[] { "existing", "late" }, entered);
            CollectionAssert.AreEqual(new[] { "existing", "late" }, left);
        }

        [Test]
        public void Watch_DisposeStopsCallbacks()
        {
            var calls = 0;
            var subscription = TaggedObjects.Watch(Damage, _ => calls++, _ => calls++);
            subscription.Dispose();

            CreateTagged("after", Dot);

            Assert.AreEqual(0, calls);
        }

        [Test]
        public void Register_IsIdempotent_AndRaisesEventsOnce()
        {
            var added = 0;
            TaggedObjects.ObjectAdded += Count;
            try
            {
                var obj = CreateTagged("obj");
                Assert.IsFalse(TaggedObjects.Register(obj));
                Assert.IsTrue(TaggedObjects.Unregister(obj));
                Assert.IsFalse(TaggedObjects.Unregister(obj));
            }
            finally
            {
                TaggedObjects.ObjectAdded -= Count;
            }

            Assert.AreEqual(1, added);
            void Count(ITaggedObject _) => added++;
        }
    }
}
