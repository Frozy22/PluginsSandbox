using System;
using UnityEngine;

namespace FrozenBox.Inspector
{
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
    public class NavMeshAgentIdAttribute : PropertyAttribute
    {
    }
}
