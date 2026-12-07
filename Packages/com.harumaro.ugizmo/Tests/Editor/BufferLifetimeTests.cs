using System;
using System.Reflection;
using NUnit.Framework;
using UGizmo.Internal;
using UGizmo.Internal.Utility;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UGizmo.Tests
{
    public unsafe class BufferLifetimeTests
    {
        // A distinct job type keeps these tests separate from the live Scene View's queues.
        private struct TestJobData { public int Value; }
        private sealed class TestDrawer : GizmoDrawer<TestJobData> { }
        private SharedGizmoBuffer<TestJobData> shared;
        private TestDrawer drawer;
        private CommandBuffer commands;

        [SetUp]
        public void SetUp()
        {
            shared = SharedGizmoBuffer<TestJobData>.GetSharedBuffer();
            shared.Clear();
            drawer = new TestDrawer();
            var assets = AssetUtility.CreateMeshAndMaterial("Sphere", "CommonMesh");
            drawer.Initialize(assets.mesh, assets.material, "Sphere", "CommonMesh");
            commands = new CommandBuffer { name = "UGizmo buffer lifetime regression" };
        }

        [TearDown]
        public void TearDown()
        {
            commands.Dispose();
            drawer.Dispose();
            shared.Dispose();
            // Test-only generic singleton has no scheduler to dispose/reset it on reload.
            typeof(SharedGizmoBuffer<TestJobData>).GetField("instance", BindingFlags.Static | BindingFlags.NonPublic)
                .SetValue(null, null);
        }

        private void Prepare()
        {
            // These tests exercise the actual native/GPU buffers, not shape-generation jobs.
            ref var data = ref shared.DrawBuffer;
            for (int i = 0; i < data.Length; i++) data.Ptr[i] = new DrawData(float4x4.identity, Color.white);
            drawer.UploadGpuData();
            drawer.ClearQueuedGizmos();
            shared.Clear();
        }

        [Test]
        public void LateCommandsSurviveMultipleCameraRecords()
        {
            drawer.Add(default, 0f);
            Prepare();
            Assert.That(drawer.PreparedCount, Is.EqualTo(1));
            drawer.Add(default, 0f); // OnDrawGizmos, after preparation but before the camera pass.
            drawer.Add(default, 0f);
            drawer.Draw(commands);
            drawer.Draw(commands); // A second camera in the same frame.
            Assert.That(drawer.PendingCount, Is.EqualTo(2), "Camera recording discarded next frame's commands.");
            Assert.That(shared.JobBuffer.Length, Is.EqualTo(2));
            Prepare();
            Assert.That(drawer.PreparedCount, Is.EqualTo(2));
            Assert.That(drawer.PendingCount, Is.Zero);
        }

        [Test]
        public void LateCommandsSurviveEmptyPreparedBatch()
        {
            Prepare();
            Assert.That(drawer.PreparedCount, Is.Zero);
            drawer.Add(default, 0f);
            drawer.Draw(commands);
            Assert.That(drawer.PendingCount, Is.EqualTo(1));
            Assert.That(shared.JobBuffer.Length, Is.EqualTo(1));
            Prepare();
            Assert.That(drawer.PreparedCount, Is.EqualTo(1));
        }

        [Test]
        public void FailedUploadUnlocksBufferAndDoesNotPublishInvalidBatch()
        {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            drawer.Add(default, 0f);
            shared.Clear(); // Deliberately recreate the stale-handle state from the reported exception.
            Assert.Throws<IndexOutOfRangeException>(() => drawer.UploadGpuData());
            Assert.That(drawer.PreparedCount, Is.Zero);
            drawer.ClearQueuedGizmos();
            drawer.Add(default, 0f);
            Assert.DoesNotThrow(Prepare, "The GPU write lock survived the failed upload.");
            Assert.That(drawer.PreparedCount, Is.EqualTo(1));
#else
            Assert.Ignore("The defensive bounds check is enabled only in development/editor configurations.");
#endif
        }

        [MenuItem("Tools/UGizmo/Validate Buffer Lifetime")]
        public static void RunMenuChecks()
        {
            Action<BufferLifetimeTests>[] checks = {
                test => test.LateCommandsSurviveMultipleCameraRecords(),
                test => test.LateCommandsSurviveEmptyPreparedBatch(),
                test => test.FailedUploadUnlocksBufferAndDoesNotPublishInvalidBatch()
            };
            foreach (var check in checks)
            {
                var test = new BufferLifetimeTests();
                test.SetUp();
                try { check(test); }
                finally { test.TearDown(); }
            }
            FramePreparationContinuesAcrossPausedEditorUpdates();
            FramePreparationHandlesClockTransitions();
            Debug.Log("UGizmo buffer lifetime: 5 regression checks PASSED (native/GPU buffers and paused frame preparation).");
        }

        [Test]
        public static void FramePreparationContinuesAcrossPausedEditorUpdates()
        {
            var gate = new UGizmoDispatcher.FramePreparationGate();
            Assert.That(gate.TryBegin(2122, false), Is.True);
            Assert.That(gate.TryBegin(2122, false), Is.False, "Second camera must share the batch.");
            // The player frame remains 2122; the editor update counter continues on pause.
            for (int editorFrame = 10; editorFrame < 110; editorFrame++)
            {
                Assert.That(gate.TryBegin(editorFrame, true), Is.True, "Paused repaint was skipped.");
                Assert.That(gate.TryBegin(editorFrame, true), Is.False, "Second camera prepared twice.");
            }
        }

        [Test]
        public static void FramePreparationHandlesClockTransitions()
        {
            var gate = new UGizmoDispatcher.FramePreparationGate();
            Assert.That(gate.TryBegin(0, false), Is.True, "First frame zero must not be skipped.");
            Assert.That(gate.TryBegin(0, true), Is.True, "Pausing with equal counters must refresh.");
            Assert.That(gate.TryBegin(0, true), Is.False);
            Assert.That(gate.TryBegin(0, false), Is.True, "Resuming must return to the player clock.");
            Assert.That(gate.TryBegin(1, false), Is.True);
        }
    }
}
