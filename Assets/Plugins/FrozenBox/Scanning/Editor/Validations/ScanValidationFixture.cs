using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using FrozenBox.TagsSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using TagHandle = FrozenBox.TagsSystem.TagHandle;

namespace FrozenBox.Scanning.Editor
{
    /// <summary>
    /// Isolated preview scene for scanning validations: one <see cref="ScanSystem"/>, a <see cref="Scanner"/> at the
    /// origin and a <see cref="ScanTarget"/> five meters ahead, both in the category of tag <see cref="Sight"/>.
    /// Scans run synchronously with real Jobs and PhysX through <see cref="Scan()"/>. Dispose closes the scene.
    /// </summary>
    public sealed class ScanValidationFixture : IDisposable
    {
        private static readonly MethodInfo RunBatchMethod =
            typeof(ScanSystem).GetMethod("RunBatch", BindingFlags.Instance | BindingFlags.NonPublic)!;

        private readonly string _name;
        private readonly Scene _originalScene;

        public Scene Scene { get; }
        public ScanSystem System { get; }
        public Scanner Scanner { get; }
        public ScanTarget Target { get; }
        public ScanCategory Category { get; }

        /// <summary>Another category asset with the same tag as <see cref="Category"/>.</summary>
        public ScanCategory SameTagCategory { get; }

        /// <summary>Source with Sight (bit 0), Scent (bit 1) and HighBit (last bit).</summary>
        public TagsSource Tags { get; }

        /// <summary>Same names and bits as <see cref="Tags"/>, another source id.</summary>
        public TagsSource OtherTags { get; }

        public TagHandle Sight { get; }
        public TagHandle Scent { get; }
        public TagHandle HighBit { get; }
        public int Checks { get; private set; }

        private ScanValidationFixture(string name)
        {
            _name = name;
            _originalScene = SceneManager.GetActiveScene();
            Scene = EditorSceneManager.NewPreviewScene();
            Category = ScriptableObject.CreateInstance<ScanCategory>();
            SameTagCategory = ScriptableObject.CreateInstance<ScanCategory>();
            Tags = ScriptableObject.CreateInstance<TagsSource>();
            OtherTags = ScriptableObject.CreateInstance<TagsSource>();
            InitTags(Tags, 0x5CA11001u);
            InitTags(OtherTags, 0x5CA11002u);
            Sight = Require(Tags, "Sight");
            Scent = Require(Tags, "Scent");
            HighBit = Require(Tags, "HighBit");
            Set(Category, "_tag", Sight);
            Set(SameTagCategory, "_tag", Sight);
            Check(Scene.GetPhysicsScene().IsValid() && Scene.GetPhysicsScene() != Physics.defaultPhysicsScene,
                "preview physics scene must be isolated");
            Scanner = CreateObject("Scanner", Vector3.zero).AddComponent<Scanner>();
            Target = CreateObject("Target", Vector3.forward * 5f).AddComponent<ScanTarget>();
            System = CreateObject("System", Vector3.zero).AddComponent<ScanSystem>();
            Set(Scanner, "_category", Category);
            Set(Target, "_categories", Tags.EmptyFlags | Sight);
            Set(Scanner, "_authority", ScanAuthority.EveryPeer);
        }

        /// <summary>Creates the scene; <paramref name="name"/> prefixes failure messages.</summary>
        public static ScanValidationFixture Create(string name)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException($"Run {name} outside Play Mode.");
            return new ScanValidationFixture(name);
        }

        public void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException($"{_name}: {message}");
            Checks++;
        }

        /// <summary>The active scene must not have changed while the fixture was open.</summary>
        public void CheckActiveSceneUnchanged() =>
            Check(SceneManager.GetActiveScene() == _originalScene, "active scene must remain unchanged");

        public GameObject CreateObject(string name, Vector3 position)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, Scene);
            go.transform.position = position;
            return go;
        }

        /// <summary>One synchronous batch of <see cref="Category"/> for the fixture's scanner and target.</summary>
        public void Scan() => Scan(Category, new[] { Scanner }, new[] { Target });

        public void Scan(ScanCategory category, Scanner[] scanners, ScanTarget[] targets) =>
            RunBatchMethod.Invoke(System, new object[] { category, scanners, targets });

        /// <summary>The tag with this full name, or an exception naming the source.</summary>
        public static TagHandle Require(TagsSource source, string fullName)
        {
            if (!source.TryFind(fullName, out var tag))
                throw new InvalidOperationException($"Tags source '{source.name}' has no tag '{fullName}'.");
            return tag;
        }

        /// <summary>Sets a private field; tag handles are converted to the serialized references the field holds.</summary>
        public void Set(object instance, string field, object? value)
        {
            var info = instance.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)
                       ?? throw new MissingFieldException(instance.GetType().Name, field);
            if (info.FieldType == typeof(FlagsReference) && value is FlagsHandle flags) value = ToReference(flags);
            if (info.FieldType == typeof(TagReference) && value is TagHandle tag)
            {
                var source = FindSource(tag.Source);
                value = source != null && tag.IsValid ? new TagReference(source, source.GetGuid(tag)) : new TagReference();
            }

            info.SetValue(instance, value);
        }

        public void Dispose()
        {
            typeof(ScanSystem).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(System, null);
            EditorSceneManager.ClosePreviewScene(Scene);
            Object.DestroyImmediate(Category);
            Object.DestroyImmediate(SameTagCategory);
            Object.DestroyImmediate(Tags);
            Object.DestroyImmediate(OtherTags);
        }

        private TagsSource? FindSource(TagsSourceId id) =>
            Tags.SourceId == id ? Tags : OtherTags.SourceId == id ? OtherTags : null;

        private FlagsReference ToReference(FlagsHandle flags)
        {
            if (!flags.IsValid) return new FlagsReference();
            var source = FindSource(flags.Source)!;
            var guids = new List<TagGuid>();
            foreach (var index in flags.Mask)
                if (source.TryGetTagByIndex(index, out var tag))
                    guids.Add(source.GetGuid(tag));
            return new FlagsReference(source, guids.ToArray());
        }

        /// <summary>An in-memory source with an id and the tags Sight (bit 0), Scent (bit 1) and HighBit (last bit).</summary>
        private static void InitTags(TagsSource source, uint id)
        {
            var so = new SerializedObject(source);
            so.FindProperty("_sourceId._value").uintValue = id;
            var nodes = so.FindProperty("_tags");
            var specs = new[] { ("Sight", 0), ("Scent", 1), ("HighBit", TagsSource.Capacity - 1) };
            nodes.arraySize = specs.Length;
            for (var i = 0; i < specs.Length; i++)
            {
                var node = nodes.GetArrayElementAtIndex(i);
                WriteGuid(node.FindPropertyRelative("Guid"), TagGuid.NewGuid());
                WriteGuid(node.FindPropertyRelative("ParentGuid"), TagGuid.Empty);
                node.FindPropertyRelative("Name").stringValue = specs[i].Item1;
                node.FindPropertyRelative("Index").intValue = specs[i].Item2;
            }

            so.FindProperty("_nextIndex").intValue = TagsSource.Capacity;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WriteGuid(SerializedProperty guid, TagGuid value)
        {
            var text = value.ToString();
            guid.FindPropertyRelative("_hi").ulongValue =
                ulong.Parse(text.Substring(0, 16), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            guid.FindPropertyRelative("_lo").ulongValue =
                ulong.Parse(text.Substring(16, 16), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }
    }
}
