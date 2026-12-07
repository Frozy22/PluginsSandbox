using System;
using System.Collections.Generic;
using System.Reflection;
using FrozenBox.PhysicsTools;
using FrozenBox.Trackers;
using FrozenBox.TagsSystem;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FrozenBox.Scanning.Editor
{
    /// <summary>Runs real Jobs and PhysX queries in an isolated scene without entering Play Mode.</summary>
    public static class ScanSystemValidation
    {
        [MenuItem("Tools/FrozenBox/Validate Scanning")]
        public static void Run()
        {
            using var f = ScanValidationFixture.Create("Scanning validation");
            var scanner = f.Scanner;
            var target = f.Target;
            var system = f.System;
            var category = f.Category;
            var sameTagCategory = f.SameTagCategory;
            var tags = f.Tags;
            var otherTags = f.OtherTags;
            var sight = f.Sight;
            var scent = f.Scent;
            var highBit = f.HighBit;
            void Check(bool condition, string message) => f.Check(condition, message);
            GameObject Create(string name, Vector3 position) => f.CreateObject(name, position);
            void Set(object instance, string field, object? value) => f.Set(instance, field, value);
            void Scan() => f.Scan();
            void ScanWith(ScanCategory scanCategory, ScanTarget[] targets) =>
                f.Scan(scanCategory, new[] { scanner }, targets);

            {
                int RayCount() => ((Unity.Collections.NativeList<RaycastCommand>)typeof(ScanSystem)
                    .GetField("_commands", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(system)!).Length;

                System.Collections.IList RayGizmos() => (System.Collections.IList)typeof(Scanner)
                    .GetField("_rayGizmos", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(scanner)!;

                T RayGizmoField<T>(int index, string field)
                {
                    var ray = RayGizmos()[index]!;
                    return (T)ray.GetType().GetField(field)!.GetValue(ray)!;
                }

                target.SetTrackers(new ITracker[] { new TransformTracker { Transform = target.transform } });
                var entered = 0;
                var exited = 0;
                scanner.TargetEntered += _ => entered++;
                scanner.TargetExited += _ => exited++;

                Scan();
                Check(scanner.IsVisible(target), "clear tracker must be visible");
                Check(RayCount() == 1, "candidate must produce one ray");
                Check(RayGizmos().Count == 0, "ray diagnostics must remain empty when disabled");
                Set(scanner, "_showRaycasts", true);
                Scan();
                Check(RayGizmos().Count == 1 && RayGizmoField<bool>(0, "TargetVisible")
                                             && !RayGizmoField<bool>(0, "Blocked"),
                    "clear ray diagnostic must include final target success");
                Check(RayGizmoField<Vector3>(0, "From") == Vector3.zero
                      && RayGizmoField<Vector3>(0, "To") == Vector3.forward * 5f,
                    "diagnostics must preserve cast endpoints");
                Check(entered == 1, "overlapping ticks must not repeat enter events");

                var wall = Create("Wall", new Vector3(0f, 0f, 2.5f));
                var wallCollider = wall.AddComponent<BoxCollider>();
                wallCollider.size = new Vector3(2f, 2f, 0.2f);
                Physics.SyncTransforms();
                Scan();
                Check(!scanner.IsVisible(target) && exited == 1, "wall must block visibility and emit exit");
                Check(RayGizmos().Count == 1 && RayGizmoField<bool>(0, "Blocked")
                                             && !RayGizmoField<bool>(0, "TargetVisible"),
                    "blocked target diagnostic must record failure");
                Check(RayGizmoField<Vector3>(0, "HitPoint").z > 2f
                      && RayGizmoField<Vector3>(0, "HitPoint").z < 3f, "diagnostic must retain the physical wall hit");

                target.transform.position = Vector3.forward * 30f;
                Scan();
                Check(RayCount() == 0 && !scanner.IsVisible(target), "out-of-shape target must produce no rays");
                Check(RayGizmos().Count == 0, "out-of-shape target must leave no stale ray diagnostics");
                target.transform.position = Vector3.forward * 5f;
                Set(category, "_requireRaycasts", false);
                Scan();
                Check(scanner.IsVisible(target) && RayCount() == 0, "category without rays must ignore walls");
                Check(RayGizmos().Count == 0, "category without raycasts must not show invented rays");
                Set(category, "_requireRaycasts", true);

                target.SetTrackers(new ITracker[]
                {
                    (ValueTracker)new Vector3(0f, 0f, 5f),
                    (ValueTracker)new Vector3(0f, 5f, 5f)
                });
                Set(target, "_requiredVisibleTrackers", 2);
                Scan();
                Check(!scanner.IsVisible(target), "one of two clear trackers cannot meet a threshold of two");
                Check(RayGizmos().Count == 2 && !RayGizmoField<bool>(0, "TargetVisible")
                                             && !RayGizmoField<bool>(1, "TargetVisible"),
                    "ray colors must reflect final threshold failure");
                Set(target, "_requiredVisibleTrackers", 1);
                Scan();
                Check(scanner.IsVisible(target), "one clear tracker must meet a threshold of one");
                Check(RayGizmoField<bool>(0, "TargetVisible") && RayGizmoField<bool>(1, "TargetVisible"),
                    "ray colors must reflect final target success despite one blocked tracker");
                Set(scanner, "_showRaycasts", false);
                Scan();
                Check(RayGizmos().Count == 0, "disabling ray diagnostics must discard the old trace at the next scan");
                Set(scanner, "_showRaycasts", true);
                target.SetTrackers(Array.Empty<ITracker>());
                Scan();
                Check(!scanner.IsVisible(target) && RayCount() == 0, "missing trackers must fail closed");

                int TrackerWarnings()
                {
                    var warnings =
                        typeof(ScanSystem).GetField("_trackerWarnings", BindingFlags.Instance | BindingFlags.NonPublic)!
                            .GetValue(system)!;
                    return (int)warnings.GetType().GetProperty("Count")!.GetValue(warnings)!;
                }

                Scan();
                Check(TrackerWarnings() == 1,
                    "a target that can never meet its tracker threshold must be reported exactly once");

                Object.DestroyImmediate(wall);
                target.SetTrackers(new ITracker[] { new TransformTracker { Transform = target.transform } });
                // More than four own colliders force growth of the multi-hit buffer.
                for (var i = 0; i < 8; i++)
                {
                    var child = Create("Own collider " + i, Vector3.forward * (0.5f + i * 0.4f));
                    child.transform.SetParent(scanner.transform, true);
                    child.AddComponent<BoxCollider>().size = Vector3.one * 0.1f;
                }

                target.gameObject.AddComponent<SphereCollider>().radius = 0.4f;
                Physics.SyncTransforms();
                Scan();
                Check(scanner.IsVisible(target),
                    "own colliders and target colliders must be ignored after buffer growth");
                var denseWall = Create("Dense wall", Vector3.forward * 4f);
                denseWall.AddComponent<BoxCollider>().size = new Vector3(2f, 2f, 0.1f);
                Physics.SyncTransforms();
                Scan();
                Check(!scanner.IsVisible(target), "buffer growth must retain a wall behind own colliders");
                Object.DestroyImmediate(denseWall);

                Set(category, "_requireRaycasts", false);
                Set(scanner, "_shapes", new ScanShape[]
                {
                    new BoxScanShape { Size = new Vector3(2f, 2f, 12f) },
                    new SphereScanShape { Radius = 6f }
                });
                Scan();
                Check(scanner.VisibleTargets.Count == 1, "several shapes must deduplicate one target");
                Set(target, "_categories", tags.EmptyFlags | scent);
                Scan();
                Check(!scanner.IsVisible(target), "unselected category tag must filter targets");
                Set(target, "_categories", tags.EmptyFlags | sight | scent);
                Scan();
                Check(scanner.IsVisible(target), "several tag flags must include each selected category");
                Set(scanner, "_category", sameTagCategory);
                ScanWith(sameTagCategory, new[] { target });
                Check(scanner.IsVisible(target), "category identity must use the tag rather than the settings asset");
                Set(scanner, "_category", category);
                Set(target, "_categories", otherTags.EmptyFlags | ScanValidationFixture.Require(otherTags, "Sight"));
                Scan();
                Check(!scanner.IsVisible(target), "same bit in another TagsSource must not match or assert");
                Set(target, "_categories", default(FlagsHandle));
                Scan();
                Check(!scanner.IsVisible(target), "unset flags must accept no categories");
                Set(target, "_categories", tags.EmptyFlags);
                Scan();
                Check(!scanner.IsVisible(target), "empty flags must accept no categories");
                Check(!(tags.EmptyFlags | sight).HasTag(default), "invalid tag must not match");
                Set(category, "_tag", highBit);
                Set(target, "_categories", tags.EmptyFlags | highBit);
                Scan();
                Check(scanner.IsVisible(target), "tag at the highest bit must be supported");
                Set(category, "_tag", sight);
                Set(target, "_categories", tags.EmptyFlags | sight);
                Set(scanner, "_targetLayers", (LayerMask)0);
                Scan();
                Check(!scanner.IsVisible(target), "layer mask must filter targets");
                Set(scanner, "_targetLayers", (LayerMask)(~0));
                Set(scanner, "_shapes", Array.Empty<ScanShape>());
                Scan();
                Check(!scanner.IsVisible(target), "empty shapes must clear visibility");

                var cone = new ConeScanShape { Range = 10f, FieldOfView = 90f }.Snapshot(
                    (TransformTracker)scanner.transform);
                Check(cone.Contains(Vector3.forward * 9f) && !cone.Contains(Vector3.back)
                                                          && !cone.Contains(new Vector3(9f, 0f, 1f)),
                    "cone distance and field of view");
                Check(cone.Contains(Vector3.zero) && !cone.Contains(Vector3.back * 1e-7f),
                    "cone apex must be included without accepting points behind it through a near-zero tolerance");
                var rayCone =
                    new ConeScanShape { Range = 10f, FieldOfView = 0f }.Snapshot((TransformTracker)scanner.transform);
                Check(rayCone.Contains(Vector3.forward) && !rayCone.Contains(new Vector3(0.001f, 0f, 1f)),
                    "zero field of view must not be widened by an angular tolerance");

                var sphere = new SphereScanShape { Radius = 2f }.Snapshot((TransformTracker)scanner.transform);
                Check(sphere.Contains(Vector3.right) && !sphere.Contains(Vector3.right * 3f),
                    "sphere dimensions use world units");
                scanner.transform.localScale = Vector3.one;
                var capsule =
                    new CapsuleScanShape { Radius = 1f, Height = 6f, Direction = FrozenBox.Utils.Axis.AxisY }.Snapshot(
                        (TransformTracker)scanner.transform);
                Check(capsule.Contains(Vector3.up * 2.5f) && !capsule.Contains(Vector3.right * 2f),
                    "capsule endpoints and radius");

                Set(scanner, "_shapes", new ScanShape[] { new SphereScanShape() });
                Set(category, "_requireRaycasts", true);
                var anchor = new TestTrackerWrapper { Tracker = (ValueTracker)(Vector3.forward * 15f) };
                Set(target, "_anchorTracker", anchor);
                var modifier = new TestTargetModifier { Multiplier = 2f };
                Set(target, "_modifiers", new IScanTargetModifier[] { modifier });
                Scan();
                Check(scanner.IsVisible(target), "modifier multiplier must expand detection range per target");
                modifier.Multiplier = 1f;
                Scan();
                Check(!scanner.IsVisible(target), "tracker anchor and normal range must reject a distant target");
                anchor.Tracker = (ValueTracker)(Vector3.forward * 5f);
                modifier.Multiplier = 0.25f;
                Scan();
                Check(!scanner.IsVisible(target), "modifier multiplier must reduce detection range");
                foreach (var invalid in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
                {
                    modifier.Multiplier = invalid;
                    Scan();
                    Check(!scanner.IsVisible(target) && RayCount() == 0,
                        "invalid or zero multiplier must disable channel");
                }

                modifier.Multiplier = 2f;
                modifier.Available = false;
                Scan();
                Check(scanner.IsVisible(target), "non-applicable modifier must leave the base range unchanged");
                modifier.Available = true;
                modifier.Multiplier = 0.5f;
                modifier.Calls = 0;
                var stop = new TestTargetModifier { Priority = 10f, Multiplier = 3f, CanBreakSequence = true };
                Set(target, "_modifiers", new IScanTargetModifier[] { modifier, stop });
                anchor.Tracker = (ValueTracker)(Vector3.forward * 20f);
                Scan();
                Check(scanner.IsVisible(target) && modifier.Calls == 0,
                    "higher priority must run first and stop lower priorities");
                stop.CanBreakSequence = false;
                Scan();
                Check(!scanner.IsVisible(target), "all applicable modifiers must multiply their factors");
                stop.Available = false;
                stop.CanBreakSequence = true;
                Scan();
                Check(!scanner.IsVisible(target) && modifier.Calls > 0, "skipped modifier must not stop the sequence");
                stop.Available = true;
                modifier.Priority = 10f;
                modifier.CanBreakSequence = true;
                modifier.Multiplier = 3f;
                stop.Multiplier = 0f;
                Scan();
                Check(scanner.IsVisible(target), "equal priorities must preserve inspector order");
                Set(target, "_modifiers", new IScanTargetModifier[] { null! });
                anchor.Tracker = (ValueTracker)(Vector3.forward * 5f);
                Scan();
                Check(scanner.IsVisible(target), "empty inspector entries must be skipped");
                modifier.Multiplier = float.MaxValue;
                modifier.CanBreakSequence = false;
                Set(target, "_modifiers", new IScanTargetModifier[] { modifier, modifier });
                Scan();
                Check(!scanner.IsVisible(target) && RayCount() == 0,
                    "multiplication overflow must disable the channel");
                Set(target, "_modifiers", Array.Empty<IScanTargetModifier>());

                var scannerOrigin = new TestTrackerWrapper { Tracker = (ValueTracker)(Vector3.right * 100f) };
                Set(scanner, "_originTracker", scannerOrigin);
                Scan();
                Check(!scanner.IsVisible(target) && RayCount() == 0, "scanner origin must come from its tracker");
                var shapeOrigin = new TestTrackerWrapper { Tracker = (ValueTracker)Vector3.zero };
                var trackedShape = new SphereScanShape { OriginTracker = shapeOrigin };
                Set(scanner, "_shapes", new ScanShape[] { trackedShape });
                Set(scanner, "_rayOriginTracker", new TestTrackerWrapper { Tracker = (ValueTracker)Vector3.zero });
                Scan();
                Check(scanner.IsVisible(target), "shape tracker must override the scanner origin");
                shapeOrigin.Tracker = default(TransformTracker);
                Scan();
                Check(!scanner.IsVisible(target), "invalid shape tracker must produce no shape");
                shapeOrigin.Tracker = (ValueTracker)Vector3.zero;
                Scan();
                scannerOrigin.Tracker = default(TransformTracker);
                Scan();
                Check(!scanner.IsVisible(target), "lost scanner tracker must clear previous detection immediately");
                scannerOrigin.Tracker = (ValueTracker)Vector3.zero;
                Set(scanner, "_shapes", new ScanShape[] { new SphereScanShape() });
                var rayWall = Create("Ray tracker wall", Vector3.forward * 2.5f);
                rayWall.AddComponent<BoxCollider>().size = new Vector3(2f, 2f, 0.2f);
                Physics.SyncTransforms();
                Scan();
                Check(!scanner.IsVisible(target), "default tracked ray origin must be blocked by wall");
                Set(scanner, "_rayOriginTracker",
                    new TestTrackerWrapper { Tracker = (ValueTracker)(Vector3.right * 4f) });
                Scan();
                Check(scanner.IsVisible(target), "separate ray tracker must change the line of sight");
                Object.DestroyImmediate(rayWall);
                Set(scanner, "_rayOriginTracker", null!);
                anchor.Tracker = default(TransformTracker);
                Scan();
                Check(!scanner.IsVisible(target) && RayCount() == 0,
                    "invalid anchor tracker must reject target before rays");
                anchor.Tracker = (ValueTracker)(Vector3.forward * 5f);
                var rotated = new ConeScanShape { Range = 10f, FieldOfView = 60f }.Snapshot(new ValueTracker
                    { PositionValue = Vector3.up * 2f, RotationValue = Quaternion.Euler(0f, 90f, 0f) });
                Check(rotated.Contains(new Vector3(5f, 2f, 0f)) && !rotated.Contains(new Vector3(0f, 2f, 5f)),
                    "tracker position and rotation must orient shapes without separate offsets");


                // Graph node checks of the game run separately; continue without line-of-sight rays.
                Set(category, "_requireRaycasts", false);
                // Range multipliers scale each shape around its own origin, so an attached capsule does not move.
                var pivotModifier = new TestTargetModifier { Multiplier = 1f };
                Set(target, "_modifiers", new IScanTargetModifier[] { pivotModifier });
                Set(scanner, "_shapes", new ScanShape[]
                {
                    new CapsuleScanShape
                    {
                        Radius = 1f, Height = 4f,
                        Direction = FrozenBox.Utils.Axis.AxisY, Attach = CapsuleAttach.Down
                    }
                });
                anchor.Tracker = (ValueTracker)(Vector3.up * 7f);
                Scan();
                Check(!scanner.IsVisible(target), "an unscaled capsule must not reach beyond its height");
                pivotModifier.Multiplier = 2f;
                Scan();
                Check(scanner.IsVisible(target), "a scaled capsule must grow away from its attach point");
                anchor.Tracker = (ValueTracker)(Vector3.down * 1.5f);
                Scan();
                Check(!scanner.IsVisible(target),
                    "a scaled capsule must stay attached instead of growing below its origin");
                var capsuleSnapshot = new CapsuleScanShape
                {
                    Radius = 1f, Height = 4f, Direction = FrozenBox.Utils.Axis.AxisY,
                    Attach = CapsuleAttach.Down
                }.Snapshot((ValueTracker)Vector3.zero);
                var scaledCapsule = capsuleSnapshot.Scaled(2f);
                Check(scaledCapsule.Pivot == Vector3.zero && Mathf.Approximately(scaledCapsule.Radius, 2f)
                                                          && scaledCapsule.ContainsScaled(Vector3.up * 7f, 1f) ==
                                                          capsuleSnapshot.ContainsScaled(Vector3.up * 7f, 2f),
                    "gizmo scaling must match the job's scaling around the shape origin");
                Set(target, "_modifiers", Array.Empty<IScanTargetModifier>());
                anchor.Tracker = (ValueTracker)(Vector3.forward * 5f);

                // Spatial culling must keep targets whose multiplier reaches far beyond the base range,
                // including the unbounded bucket, and must not admit targets beyond their scaled range.
                Set(scanner, "_shapes", new ScanShape[] { new SphereScanShape { Radius = 10f } });
                var gridTargets = new List<ScanTarget> { target };
                var expected = new Dictionary<ScanTarget, bool> { [target] = true };

                void GridTarget(string name, Vector3 position, float multiplier, bool visible)
                {
                    var gridTarget = Create(name, position).AddComponent<ScanTarget>();
                    Set(gridTarget, "_categories", tags.EmptyFlags | sight);
                    Set(gridTarget, "_modifiers",
                        new IScanTargetModifier[] { new TestTargetModifier { Multiplier = multiplier } });
                    gridTargets.Add(gridTarget);
                    expected[gridTarget] = visible;
                }

                GridTarget("Grid near", Vector3.right * 9f, 1f, true);
                GridTarget("Grid out of range", Vector3.right * 12f, 1f, false);
                GridTarget("Grid scaled", Vector3.left * 25f, 3f, true);
                GridTarget("Grid scaled out of range", Vector3.left * 45f, 3f, false);
                GridTarget("Grid far bucket", Vector3.back * 900f, 100f, true);
                GridTarget("Grid unbounded", Vector3.up * 2e6f, 1e6f, true);
                GridTarget("Grid unbounded out of range", Vector3.down * 2e6f, 1e5f, false);
                for (var i = 0; i < 40; i++)
                    GridTarget("Grid crowd " + i, new Vector3(i * 0.5f - 10f, 0f, 3f), 1f,
                        Mathf.Abs(i * 0.5f - 10f) <= Mathf.Sqrt(91f));
                ScanWith(category, gridTargets.ToArray());
                var gridMismatches = 0;
                foreach (var entry in expected)
                    if (scanner.IsVisible(entry.Key) != entry.Value)
                        gridMismatches++;
                Check(gridMismatches == 0,
                    "grid culling must match the exact shape test (" + gridMismatches + " mismatches)");
                foreach (var gridTarget in gridTargets)
                    if (gridTarget != target)
                        Object.DestroyImmediate(gridTarget.gameObject);
                // Leave no visible target behind, so the callback check below observes a fresh enter event.
                Set(scanner, "_shapes", Array.Empty<ScanShape>());
                Scan();

                Set(scanner, "_shapes", new ScanShape[] { new SphereScanShape() });
                scanner.TargetEntered += _ => scanner.enabled = false;
                Scan();
                Check(scanner.VisibleTargets.Count == 0, "disabling scanner in a callback must clear results");
                Check(RayGizmos().Count == 0, "disabled scanner must clear its ray diagnostics");
                f.CheckActiveSceneUnchanged();
                Debug.Log("Scanning validation PASSED: " + f.Checks +
                          " checks (real Jobs and isolated PhysX scene; no Play Mode/network transport).");
            }
        }

        private sealed class TestTrackerWrapper : ITrackerWrapper
        {
            public ITracker Tracker { get; set; } = null!;
        }

        private sealed class TestTargetModifier : IScanTargetModifier
        {
            public float Priority { get; set; }
            public float Multiplier;
            public bool Available = true;
            public bool CanBreakSequence;
            public int Calls;

            public bool TryGetRangeModifier(FrozenBox.TagsSystem.TagHandle category, out float multiplier,
                out bool canBreakSequence)
            {
                Calls++;
                multiplier = Multiplier;
                canBreakSequence = CanBreakSequence;
                return Available;
            }
        }
    }
}