using UnityEngine;
using UnityEngine.Assertions;

namespace FrozenBox.PhysicsTools
{
    public interface ICasterGizmos
    {
        public void GizmosDrawStay(IShape shape, Transform shapeOrigin, Color color, CastData castData = new());
        public void GizmosDrawCast(IShape shape, Transform shapeOrigin, Color color, CastData castData = new());
    }

    public interface ICasterGizmos<in TShape> : ICasterGizmos where TShape : IShape
    {
        void ICasterGizmos.GizmosDrawStay(IShape shape, Transform shapeOrigin, Color color, CastData castData)
        {
            Assert.IsTrue(typeof(TShape).IsAssignableFrom(shape.GetType()));
            GizmosDrawStay((TShape)shape, shapeOrigin, color, castData);
        }

        void ICasterGizmos.GizmosDrawCast(IShape shape, Transform shapeOrigin, Color color, CastData castData)
        {
            Assert.IsTrue(typeof(TShape).IsAssignableFrom(shape.GetType()));
            GizmosDrawCast((TShape)shape, shapeOrigin, color, castData);
        }

        public void GizmosDrawStay(TShape shape, Transform shapeOrigin, Color color, CastData castData = new());
        public void GizmosDrawCast(TShape shape, Transform shapeOrigin, Color color, CastData castData = new());
    }
}