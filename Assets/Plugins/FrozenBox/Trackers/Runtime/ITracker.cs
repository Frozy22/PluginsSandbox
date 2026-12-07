using System;
using FrozenBox.Utils;
using UnityEngine;
using UnityEngine.Assertions;

namespace FrozenBox.Trackers
{
    public interface ITracker : IEquatable<ITracker?>
    {
        public bool IsValid { get; }
        public Vector3 Position { get; }
        public Quaternion Rotation { get; }

        /// <summary>
        ///   <para>Transforms the position x, y, z from local space to world space.</para>
        /// </summary>
        public Vector3 TransformPoint(Vector3 localPosition)
            => Position + Rotation * localPosition;

        /// <summary>
        ///   <para>Transforms position from world space to local space.</para>
        /// </summary>
        public Vector3 InverseTransformPoint(Vector3 position)
            => Quaternion.Inverse(Rotation) * (position - Position);

        /// <summary>
        ///   <para>Transforms the vector x, y, z from local space to world space.</para>
        /// </summary>
        public Vector3 TransformVector(Vector3 localVector)
            => Rotation * localVector;

        /// <summary>
        ///   <para>Transforms vector from world space to local space.</para>
        /// </summary>
        public Vector3 InverseTransformVector(Vector3 vector)
            => Quaternion.Inverse(Rotation) * vector;

        /// <summary>
        ///   <para>Transforms the rotation from local space to world space.</para>
        /// </summary>
        public Quaternion TransformRotation(Quaternion rotation)
            => rotation * Rotation;

        /// <summary>
        ///   <para>Transforms the rotation from world space to local space.</para>
        /// </summary>
        public Quaternion InverseTransformRotation(Quaternion rotation)
            => rotation * Quaternion.Inverse(Rotation);
    }
}