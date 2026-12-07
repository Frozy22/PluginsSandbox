using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;

namespace FrozenBox.PhysicsTools
{
    public interface ICaster : ICasterGizmos
    {
        public Vector3 Origin(IShape shape, Transform shapeOrigin, CastData castData = new());
        public bool Check(IShape shape, Transform shapeOrigin, CastData castData = new());
        public Collider[]? Overlap(IShape shape, Transform shapeOrigin, CastData castData = new());
        public IEnumerable<Collider> OverlapNonAlloc(IShape shape, Transform shapeOrigin, CastData castData = new());
        public int OverlapNonAlloc(IShape shape, Transform shapeOrigin, Collider[] results, CastData castData = new());
        public bool Cast(IShape shape, Transform shapeOrigin, out RaycastHit hit, CastData castData = new());
        public RaycastHit[]? CastAll(IShape shape, Transform shapeOrigin, CastData castData = new());
        public IEnumerable<RaycastHit> CastNonAlloc(IShape shape, Transform shapeOrigin, CastData castData = new());
        public int CastNonAlloc(IShape shape, Transform shapeOrigin, RaycastHit[] results, CastData castData = new());
    }
}