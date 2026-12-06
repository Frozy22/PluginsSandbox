using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FrozenBox.TagsSystem
{
    /// <summary>An object that is listed in <see cref="TaggedObjects"/> while it is active.</summary>
    public interface ITaggedObject : ITagsComponent
    {
        /// <summary>Components set in the Inspector, returned by <see cref="TaggedQueryExtensions.OfComponent{T}"/>.</summary>
        IEnumerable<Component> GetAttachedComponents();

        IEnumerable<T> GetAttachedComponents<T>() where T : Component => GetAttachedComponents().OfType<T>();
    }

    /// <summary>
    /// <see cref="TagsComponent"/> registered in <see cref="TaggedObjects"/> from OnEnable to OnDisable/OnDestroy.
    /// Subclasses must call the base lifecycle methods.
    /// </summary>
    [AddComponentMenu("FrozenBox/Tags/Tagged Object")]
    public class TaggedObject : TagsComponent, ITaggedObject
    {
        [SerializeField] private Component[] _attachedComponents = Array.Empty<Component>();

        public IEnumerable<Component> GetAttachedComponents() => _attachedComponents;

        protected virtual void OnEnable() => TaggedObjects.Register(this);
        protected virtual void OnDisable() => TaggedObjects.Unregister(this);
        protected virtual void OnDestroy() => TaggedObjects.Unregister(this);
    }

    public static class TaggedQueryExtensions
    {
        public static IEnumerable<T> OfComponent<T>(this IEnumerable<ITaggedObject> taggedObjects) where T : Component
            => taggedObjects.SelectMany(taggedObject => taggedObject.GetAttachedComponents<T>());
    }
}
