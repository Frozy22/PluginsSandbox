# Timers

Cooldown timers over different clocks and static cooldown checks.

## Assembly

- `FrozenBox.Timers` (`Runtime/`), namespace `FrozenBox.Timers`.
- References: Unity.Mathematics.
- Netcode for GameObjects is optional (`HAS_NETCODE_GO`): `NetTimeUtilities`,
  `ServerCooldownTimer`, `LocalCooldownTimer`.

## API

- `ICooldownTimerReadOnly`: `CooldownTime`, `CurrentTime` (time since `Trigger`), `CurrentDelta`,
  `IsInCooldown()`. `ICooldownTimer` adds `Trigger()` and `Reset()`.
- Clocks: `CooldownTimer` (`Time.time`), `FixedCooldownTimer` (`Time.fixedTimeAsDouble`),
  `RealtimeCooldownTimer` (`Time.realtimeSinceStartup`); with Netcode `ServerCooldownTimer`
  (network server time) and `LocalCooldownTimer` (network local time).
- `TimeUtilities.IsInCooldown` / `IsInCooldownFixed(startTime, duration)`: true while less than
  `duration` has passed since `startTime`.
- `CooldownTime` is serialized in seconds.

## Pitfalls

- `IsInCooldown()` does not mean the same thing for all timers: `CooldownTimer` returns true
  while the cooldown runs (`CurrentTime < CooldownTime`); the other timers return true once it has
  passed (`CurrentTime > CooldownTime`). Check the type before relying on it.
- `CurrentDelta` calls `math.clamp(0, 1, value)`, which always returns 1, not the progress 0..1.
- `NetTimeUtilities` keeps one `NetworkTimeSystem` created at static initialization, not the
  `NetworkManager`'s own time system.
- The types came from `Assembly-CSharp` of IsleSurvival (`FrozenBox.Packages.TimePackage`);
  serialized timers carry `[MovedFrom]` with the old namespace.

## Verification

Compile with and without Netcode for GameObjects; check fields of timer types in existing assets
keep their `CooldownTime`.
