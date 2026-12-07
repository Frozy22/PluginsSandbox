using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Pool;

namespace FrozenBox.PhysicsTools
{
    // No [AutoStaticsCleanup]: Instance is built once by the static constructor and must live for the
    // whole code load. The generator also cannot clear a get-only property and fails for the entire assembly.
    public abstract partial class Caster<TCaster, TShape> : ICaster, ICasterGizmos<TShape>
        where TCaster : Caster<TCaster, TShape>, new()
        where TShape : IShape
    {
        public static TCaster Instance { get; }

        static Caster()
        {
            Instance = new TCaster();
        }

        protected static readonly Color TrueColor = new(0.12f, 0.75f, 1f, 1f);
        protected static readonly Color FalseColor = new(1f, 0.09f, 0.12f, 1f);

        public const int OverlapPoolMaxCapacity = 8;
        public const int OverlapPoolDefaultCapacity = 2;
        public const int OverlapBufferCapacity = 8;

        public const int HitsPoolMaxCapacity = 8;
        public const int HitsPoolDefaultCapacity = 2;
        public const int HitsBufferCapacity = 8;

        private readonly ObjectPool<Collider[]> _overlapBuffersPool = new(() => new Collider[OverlapBufferCapacity],
            defaultCapacity: OverlapPoolDefaultCapacity, maxSize: OverlapPoolMaxCapacity);

        private readonly ObjectPool<RaycastHit[]> _hitsBuffersPool = new(() => new RaycastHit[HitsBufferCapacity],
            defaultCapacity: HitsPoolDefaultCapacity, maxSize: HitsPoolMaxCapacity);

        public Vector3 Origin(IShape shape, Transform shapeOrigin, CastData castData = new CastData())
        {
            Assert.IsTrue(shape is TShape);
            return Origin((TShape)shape, shapeOrigin, castData);
        }

        public bool Check(IShape shape, Transform shapeOrigin, CastData castData = new())
        {
            Assert.IsTrue(shape is TShape);
            return Check((TShape)shape, shapeOrigin, castData);
        }

        public Collider[]? Overlap(IShape shape, Transform shapeOrigin, CastData castData = new())
        {
            Assert.IsTrue(shape is TShape);
            return Overlap((TShape)shape, shapeOrigin, castData);
        }

        public IEnumerable<Collider> OverlapNonAlloc(IShape shape, Transform shapeOrigin, CastData castData = new())
        {
            Assert.IsTrue(shape is TShape);
            return OverlapNonAlloc((TShape)shape, shapeOrigin, castData);
        }

        public int OverlapNonAlloc(IShape shape, Transform shapeOrigin, Collider[] results, CastData castData = new())
        {
            Assert.IsTrue(shape is TShape);
            return OverlapNonAlloc((TShape)shape, shapeOrigin, results, castData);
        }

        public bool Cast(IShape shape, Transform shapeOrigin, out RaycastHit hit, CastData castData = new())
        {
            Assert.IsTrue(shape is TShape);
            return Cast((TShape)shape, shapeOrigin, out hit, castData);
        }

        public RaycastHit[]? CastAll(IShape shape, Transform shapeOrigin, CastData castData = new())
        {
            Assert.IsTrue(shape is TShape);
            return CastAll((TShape)shape, shapeOrigin, castData);
        }

        public IEnumerable<RaycastHit> CastNonAlloc(IShape shape, Transform shapeOrigin, CastData castData = new())
        {
            Assert.IsTrue(shape is TShape);
            return CastNonAlloc((TShape)shape, shapeOrigin, castData);
        }

        public int CastNonAlloc(IShape shape, Transform shapeOrigin, RaycastHit[] results, CastData castData = new())
        {
            Assert.IsTrue(shape is TShape);
            return CastNonAlloc((TShape)shape, shapeOrigin, results, castData);
        }

        public IEnumerable<Collider> OverlapNonAlloc(TShape shape, Transform shapeOrigin, CastData castData = new())
        {
            var buffer = _overlapBuffersPool.Get();
            var hits = OverlapNonAlloc(shape, shapeOrigin, buffer, castData);

            for (var i = 0; i < hits; i++)
                yield return buffer[i];

            _overlapBuffersPool.Release(buffer);
        }

        public IEnumerable<RaycastHit> CastNonAlloc(TShape shape, Transform shapeOrigin, CastData castData = new())
        {
            var buffer = _hitsBuffersPool.Get();
            var hits = CastNonAlloc(shape, shapeOrigin, buffer, castData);

            for (var i = 0; i < hits; i++)
                yield return buffer[i];

            _hitsBuffersPool.Release(buffer);
        }

        public abstract Vector3 Origin(TShape shape, Transform shapeOrigin, CastData castData = new());
        public abstract bool Check(TShape shape, Transform shapeOrigin, CastData castData = new());
        public abstract Collider[]? Overlap(TShape shape, Transform shapeOrigin, CastData castData = new());

        public abstract int OverlapNonAlloc(TShape shape, Transform shapeOrigin, Collider[] results,
            CastData castData = new());

        public abstract bool Cast(TShape shape, Transform shapeOrigin, out RaycastHit hit, CastData castData = new());
        public abstract RaycastHit[]? CastAll(TShape shape, Transform shapeOrigin, CastData castData = new());

        public abstract int CastNonAlloc(TShape shape, Transform shapeOrigin, RaycastHit[] results,
            CastData castData = new());

        public abstract void GizmosDrawStay(TShape shape, Transform shapeOrigin, Color color,
            CastData castData = new CastData());

        public abstract void GizmosDrawCast(TShape shape, Transform shapeOrigin, Color color,
            CastData castData = new CastData());
    }
}