using System;
using UnityEngine;

namespace FrozenBox.Inspector
{
    [AttributeUsage(AttributeTargets.Field)]
    public class PrefabWithComponentAttribute : PropertyAttribute
    {
        public readonly Type ComponentType;

        public PrefabWithComponentAttribute(Type componentType)
        {
            ComponentType = componentType;
        }
    }
}
