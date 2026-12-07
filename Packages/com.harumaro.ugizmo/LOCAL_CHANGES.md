# Local embedded package changes

Upstream: https://github.com/harumas/UGizmo
Baseline: f35b0bd2b7126272f280c813f4ff3a1d64113f2e (version 1.2.0).
The upstream main branch and issues were checked on 2026-10-25; this baseline
already contains the upstream reserve-pointer and bounds-check fixes.

This project embeds the package to keep the following additional fix versioned:

- CPU gizmo handles and their shared job/draw data are cleared together at the end
  of preparation, immediately after GPU upload. No camera/render-graph pass clears
  these queues. Late OnDrawGizmos submissions belong to the next preparation.
- GPU batch counts remain available for all cameras in the current frame.
- A failed upload does not publish an invalid batch, and its GraphicsBuffer write
  lock is released in a finally block.

Regression tests are in Tests/Editor. Run them from Unity Test Runner or from
Tools > UGizmo > Validate Buffer Lifetime. They use an isolated job-data type and
real native/GraphicsBuffer allocations; they do not emulate these buffers.

The package's original .meta files/GUIDs, resources, samples and license notices
are preserved. Update this embedded copy deliberately when updating upstream;
Package Manager will prefer it over a Git dependency with the same package name.
