using System;
using System.Diagnostics.CodeAnalysis;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FrozenBox.Utils
{
    public static class GameObjectUtilities
    {
        public static GameObject WithLayer(this GameObject gameObject, int layer)
        {
            gameObject.layer = layer;
            return gameObject;
        }

        public static GameObject WithParent(this GameObject gameObject, Transform parent,
            bool worldPositionStays = true)
        {
            gameObject.transform.SetParent(parent, worldPositionStays);
            return gameObject;
        }

        public static GameObject WithDontDestroyOnLoad(this GameObject gameObject)
        {
            Object.DontDestroyOnLoad(gameObject);
            return gameObject;
        }

        public static T WithDontDestroyOnLoad<T>(this T component) where T : Component
        {
            Object.DontDestroyOnLoad(component);
            return component;
        }

        public static T GetComponentFrom<T>(this GameObject gameObject, ComponentValidSources validSources)
            where T : Component
        {
            if (gameObject.TryGetComponentFrom(out T? value, validSources))
                return value;

            throw new ArgumentException(
                $"GameObject({gameObject.name}) has not contains component <{typeof(T).Name}>. ValidSources = {validSources}");
        }

        public static bool TryGetComponentFrom<T>(this GameObject gameObject, [NotNullWhen(true)] out T? component,
            ComponentValidSources validSources)
        {
            if (validSources.HasFlag(ComponentValidSources.Owner) && gameObject.TryGetComponent(out component) &&
                component != null)
                return true;

            if (validSources.HasFlag(ComponentValidSources.Parent))
            {
                component = gameObject.GetComponentInParent<T>();

                if (component != null)
                    return true;
            }

            if (validSources.HasFlag(ComponentValidSources.Child))
            {
                component = gameObject.GetComponentInChildren<T>();

                if (component != null)
                    return true;
            }

            component = default;
            return false;
        }
    }

    [Flags]
    public enum ComponentValidSources
    {
        All = ~0,
        Owner = 1 << 0,
        Parent = 1 << 1,
        Child = 1 << 2
    }
}