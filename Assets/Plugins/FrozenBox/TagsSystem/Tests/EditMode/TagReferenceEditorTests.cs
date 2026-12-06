using FrozenBox.TagsSystem.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace FrozenBox.TagsSystem.Tests
{
    public class TagReferenceEditorTests
    {
        private TagsSource _source = null!;
        private TagsHolder _holder = null!;
        private SerializedObject _serialized = null!;

        [SetUp]
        public void SetUp()
        {
            _source = ScriptableObject.CreateInstance<TagsSource>();
            _source.SetSourceId(new TagsSourceId(0x42));
            _holder = ScriptableObject.CreateInstance<TagsHolder>();
            _holder.tag = new TagReference(_source, default);
            _holder.flags = new FlagsReference(_source);
            _serialized = new SerializedObject(_holder);
        }

        [TearDown]
        public void TearDown()
        {
            _serialized.Dispose();
            Object.DestroyImmediate(_holder);
            Object.DestroyImmediate(_source);
        }

        [Test]
        public void WritingGuidThroughSerializedProperty_ResolvesTag_AndUndoReverts()
        {
            var fire = _source.AddTag(default, "Fire");
            _source.TryGetTag(fire.Guid, out var fireTag);
            Assert.IsFalse(_holder.tag.IsValid);

            Undo.IncrementCurrentGroup();
            var property = _serialized.FindProperty("tag._tag");
            TagGuidProperty.Write(property, fire.Guid);
            _serialized.ApplyModifiedProperties();

            Assert.AreEqual(fireTag, _holder.tag.Tag);
            Assert.AreEqual(fire.Guid, TagGuidProperty.Read(property));

            Undo.PerformUndo();
            Assert.IsFalse(_holder.tag.IsValid);
        }

        [Test]
        public void ToggleFlags_AddsAndRemoves_AndRuntimeCacheFollows()
        {
            var fire = _source.AddTag(default, "Fire");
            var ice = _source.AddTag(default, "Ice");
            var tags = _serialized.FindProperty("flags._tags");

            FlagsReferenceDrawer.Toggle(tags, fire.Guid);
            FlagsReferenceDrawer.Toggle(tags, ice.Guid);
            Assert.AreEqual(2, _holder.flags.Flags.Count);

            FlagsReferenceDrawer.Toggle(tags, fire.Guid);
            Assert.AreEqual(1, _holder.flags.Flags.Count);
            _source.TryGetTag(ice.Guid, out var iceTag);
            Assert.IsTrue(_holder.flags.Flags.HasTagExact(iceTag));
        }

        [Test]
        public void Describe_ShowsFullNameNoneAndMissing()
        {
            var damage = _source.AddTag(default, "Damage");
            var fire = _source.AddTag(damage.Guid, "Fire");

            Assert.AreEqual("Damage.Fire", TagGuidProperty.Describe(_source, fire.Guid, out var missing));
            Assert.IsFalse(missing);
            Assert.AreEqual(TagGuidProperty.NoneText, TagGuidProperty.Describe(_source, default, out missing));
            Assert.IsFalse(missing);

            _source.RemoveTag(fire.Guid);
            Assert.AreEqual(TagGuidProperty.MissingText, TagGuidProperty.Describe(_source, fire.Guid, out missing));
            Assert.IsTrue(missing);
        }

        [Test]
        public void Drawers_BuildWithoutErrors()
        {
            var tagGui = new TagReferenceDrawer().CreatePropertyGUI(_serialized.FindProperty("tag"));
            var flagsGui = new FlagsReferenceDrawer().CreatePropertyGUI(_serialized.FindProperty("flags"));

            Assert.IsNotNull(tagGui.Q<Button>());
            Assert.IsNotNull(flagsGui.Q<Button>());
        }
    }
}
