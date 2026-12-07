using UGizmo;
using UnityEngine;

namespace FrozenBox.PhysicsTools
{
    public interface IPointShape : IShape
    {
        float IShape.Volume => Mathf.Epsilon;
        ICaster IShape.GetCaster() => PointCaster.Instance;

        public Vector3 Position { get; }
        public Vector3 GetPosition(Transform origin) => origin.TransformPoint(Position);

        void IShape.DrawGizmos(Transform origin, Color color)
        {
            UGizmos.DrawPoint(GetPosition(origin),
                Mathf.Min(origin.lossyScale.x, origin.lossyScale.y, origin.lossyScale.z) * 0.01f, color);
        }
    }
}