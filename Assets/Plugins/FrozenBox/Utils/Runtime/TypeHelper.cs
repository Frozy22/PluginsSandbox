using System;
using System.Collections.Generic;
using System.Linq;
#if HAS_VCONTAINER
using VContainer.Unity;
#endif

namespace FrozenBox.Utils
{
    public static class TypeHelper
    {
        public static bool IsDefined<T>(this Type type, bool inherit = true)
            => type.IsDefined(typeof(T), inherit);

        /// <summary>
        /// Gets the first attribute of a given type.
        /// </summary>
        /// <typeparam name="TAttribute">Attribute type to return.</typeparam>
        /// <param name="type">The type whose attribute will be returned.</param>
        /// <param name="attribute">The attribute will be returned.</param>
        /// <param name="inherit">Whether to search this type's inheritance chain to find the attribute.</param>
        /// <returns>The first <typeparamref name="TAttribute"/> found.</returns>
        public static bool TryGetAttribute<TAttribute>(this Type type, out TAttribute? attribute, bool inherit = false)
            where TAttribute : Attribute
        {
            if (type.IsDefined(typeof(TAttribute), inherit) == false)
            {
                attribute = null;
                return false;
            }

            attribute = (TAttribute)type.GetCustomAttributes(typeof(TAttribute), inherit)[0];
            return true;
        }

        public static bool IsSubclassOfRawGeneric(Type generic, Type toCheck)
        {
            var toCheckCurrent = toCheck;

            while (toCheckCurrent != null && toCheckCurrent != typeof(object))
            {
                var cur = toCheckCurrent.IsGenericType ? toCheckCurrent.GetGenericTypeDefinition() : toCheckCurrent;
                if (generic == cur)
                {
                    return true;
                }

                toCheckCurrent = toCheckCurrent.BaseType;
            }

            return false;
        }

#if HAS_VCONTAINER
        /// <summary>The VContainer entry point interfaces that <paramref name="value"/> implements.</summary>
        public static Type[] GetEntryPointsTypes(object value)
        {
            var types = new List<Type>();

            if (value is IInitializable)
                types.Add(typeof(IInitializable));

            if (value is IPostInitializable)
                types.Add(typeof(IPostInitializable));

            if (value is IStartable)
                types.Add(typeof(IStartable));

            if (value is IAsyncStartable)
                types.Add(typeof(IAsyncStartable));

            if (value is IPostStartable)
                types.Add(typeof(IPostStartable));

            if (value is IFixedTickable)
                types.Add(typeof(IFixedTickable));

            if (value is IPostFixedTickable)
                types.Add(typeof(IPostFixedTickable));

            if (value is ITickable)
                types.Add(typeof(ITickable));

            if (value is IPostTickable)
                types.Add(typeof(IPostTickable));

            if (value is ILateTickable)
                types.Add(typeof(ILateTickable));

            if (value is IPostLateTickable)
                types.Add(typeof(IPostLateTickable));

            if (value is IDisposable)
                types.Add(typeof(IDisposable));

            return types.ToArray();
        }
#endif

        public class TypeEqualityComparer<T> : IEqualityComparer<T>
        {
            public bool Equals(T x, T y)
            {
                if (x == null)
                    return y == null;

                if (y == null)
                    return false;

                return x.GetType() == y.GetType();
            }

            public int GetHashCode(T obj)
            {
                return obj!.GetType().GetHashCode();
            }
        }

        public static bool IsNotUniqueTypes<T>(this IList<T> collection)
        {
            return collection.Count != collection.Distinct(new TypeEqualityComparer<T>()).Count();
        }

        /*TODO: public static T Clone<T>(T source)
        {
            return (T)SerializationUtility.CreateCopy(source);
        }*/

        public static object? GetDefaultValue(Type type)
        {
            return type.IsValueType ? Activator.CreateInstance(type) : null;
        }

        public static object? CreateDefaultInstance(Type type)
        {
            if (type == typeof(string))
                return "";

            return type.IsSubclassOf(typeof(UnityEngine.Object)) ? null : Activator.CreateInstance(type);
        }

        public static IEnumerable<Type> GetBaseClassesAndInterfaces(Type type, bool includeSelf = false)
        {
            if (includeSelf)
                yield return type;

            if (type.BaseType == typeof(object))
            {
                foreach (var interfaceType in type.GetInterfaces())
                {
                    yield return interfaceType;
                }
            }
            else
            {
                foreach (var baseType in Enumerable.Repeat(type.BaseType, 1)
                             .Concat(type.GetInterfaces())
                             .Concat(GetBaseClassesAndInterfaces(type.BaseType!))
                             .Distinct())
                {
                    yield return baseType;
                }
            }
        }

        public static Type? FindGenericArgumentInSelfOrParent(Type self)
        {
            var loopLimiter = LoopLimiter.New();
            while (loopLimiter.Next())
            {
                var selfGenerics = self.GetGenericArguments();

                if (selfGenerics.Length > 0) return selfGenerics.First();

                if (self.BaseType != null)
                {
                    self = self.BaseType;
                    continue;
                }

                if (self.DeclaringType != null)
                {
                    self = self.DeclaringType;
                    continue;
                }

                return null;
            }

            return null;
        }
    }
}