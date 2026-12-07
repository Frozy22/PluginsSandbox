using UnityEngine;

namespace FrozenBox.PhysicsTools
{
    public interface IShape
    {
        public float Volume { get; }
        public ICaster GetCaster();
        public void DrawGizmos(Transform transform, Color color);
    }
}