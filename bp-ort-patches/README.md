# bp-ort AI and navigation modifications

This directory contains the source patch used by the modified `bp_ort.dll`.

Upstream project: https://github.com/catornot/bp-ort
License: Apache License 2.0 (see `LICENSE-Apache-2.0.txt`)

Apply from the root of an upstream bp-ort checkout:

```powershell
git apply ..\Titanfall2-OfflineBot\bp-ort-patches\bp-ort-ai-improvements.patch
```

## Offline Bot v1.4.0 P1 jump / Titan space update

- `bp_ort/src/bots/cmds_utils.rs`
  - Type-specific jump gating for small objects, crates, short walls and same-level short jumps using low-obstacle trace, height and cooldown checks.
  - Obstacle-avoidance jumps are delayed until avoid has been active 0.25s and use a 1.8s cooldown.
  - Height-only jumps now require a low obstacle trace; enables `start_jump` verbose events and `NAV_JUMP_SKIPPED`.
  - Titan partial paths are rejected with `PathPartial`; Titan paths whose end snaps more than 160 units from the requested target are blocked for 10 seconds.
- `bp_ort/src/navmesh/navigation.rs`
  - Added `NavigationError::PathPartial` and reject partial paths when using the Titan hull.
- `bp_ort/src/navmesh/metrics.rs`
  - Added `jumpskip`, `titan_unreach` counters and summary fields.
- `bp_ort/src/bots/cmds/basic_combat.rs`
  - Visible Titan targets outside the Titan navmesh stop forward/back movement while allowing ranged fire.
- `bp_ort/src/bots/mod.rs`
  - Added cached Titan target reachability check fields.

## Offline Bot v1.3.0 P0 / Titan AI update

- `bp_ort/src/navmesh/metrics.rs`
  - Adds per-bot `log_nav_event` helper and `bot_nav_debug` level support.
  - Keeps all navigation counters and adds event logging.
- `bp_ort/src/bots/mod.rs`
  - Registers `bot_nav_debug` with `TF2BOT_NAV_DEBUG` environment default.
  - Adds per-bot dodge and jump-log timing fields.
- `bp_ort/src/bots/cmds_utils.rs`
  - Logs stuck, repath, avoid side, target blacklist, path failure, lookahead, jump type and map reset events with bot position/target/node counts.
  - Prevents repeated jump-node pops from resetting route progress (fixes jump-node log/repath loops).
  - Prefers visible enemy Titans for Titan bots and keeps a jump-log rate limit.
- `bp_ort/src/bots/cmds/basic_combat.rs`
  - Adds class-specific Titan engagement ranges and range-hold/backpedal movement.
  - Titan target priority, timed dodge instead of per-4-frame spam, corrected horizontal distances and melee ranges.
- `bp_ort/src/bots/cmds/mod.rs`, `cmds/basic_combat.rs`
  - Fixes `dx² * dy²` squared-distance bugs.

Random Pilot loadouts and lobby slot shuffling are implemented in the Squirrel mods (`TF2BOT.OfflineDelayedBots` and `TF2BOT.OfflineLobbyBots`), not in the Rust patch.

## Offline Bot v1.2.0 navigation update

- `bp_ort/src/navmesh/navigation.rs`
  - Adds `nearest_point` for snapping lane-spread targets to the navmesh.
  - Adds `segment_walkable` (multi-sample navmesh check) and `peek_next_with_jump`.
  - Adds `append_end` repair for the straight-path fallback so bots reach the final target.
  - Publishes jump-type statistics for tuning.
- `bp_ort/src/navmesh/metrics.rs`
  - Adds progress-stuck, lookahead, avoidance, trace-block, segment-check and target-block counters.
  - Adds a per-jump-type histogram to `nav stats`.
- `bp_ort/src/bots/cmds_utils.rs`
  - Replaces the fixed 8-second waypoint timeout with real route-progress detection (waypoint approach + directional movement).
  - Adds navmesh-safe waypoint lookahead with navmesh segment and engine trace validation.
  - Adds deterministic left/right side avoidance probes and proactive wall avoidance for close blocked waypoints.
  - Snaps opening lane-spread targets to the navmesh.
  - Starts traversal jumps only near jump nodes and while grounded.
  - Adds per-map timestamp reset and blocked-target memory.
- `bp_ort/src/bots/cmds/basic_combat.rs`, `hardpoint.rs`, `battery_yoinker.rs`
  - Temporarily blacklists unreachable enemy, hardpoint and battery targets and chooses another map-reachable target.
- Path-follow callers (`cmds/mod.rs`, `basic_combat.rs`, `hardpoint.rs`, `battery_yoinker.rs`, `slide_hopper.rs`)
  - Pass the bot player through for trace/ground-aware movement.

Previous AI fixes (FFA teams, nearest enemy, battery yoinker, lane spread, nav query retry, jump-buffer fixes) are retained.

## Changed files

- `bp_ort/src/bots/mod.rs`
  - Per-bot navigation, progress, avoidance and target-memory state.
- `bp_ort/src/bots/cmds/mod.rs`
  - Navigation-query retry/hull switch and path-follow call updates.
- `bp_ort/src/bots/cmds/basic_combat.rs`
  - Nearest fallback target with reachability filter; unreachable hardpoints/batteries filtered.
- `bp_ort/src/bots/cmds/battery_yoinker.rs`
  - Nearest enemy/friendly titan targeting and path-follow player argument.
- `bp_ort/src/bots/cmds/hardpoint.rs`
  - Hardpoint selection skips temporarily unreachable targets.
- `bp_ort/src/bots/cmds_utils.rs`
  - Map-aware path following, progress-based stuck detection, trace avoidance, lane spread and jump handling.
- `bp_ort/src/bots/cmds_exec.rs`
  - Periodic navigation metric logging.
- `bp_ort/src/bots/cmds/slide_hopper.rs`
  - Updated path-follow call signature.
- `bp_ort/src/navmesh/mod.rs`
  - Registers the navigation metrics module.
- `bp_ort/src/navmesh/navigation.rs`
  - Native path queries, reachability checks, lookahead peeking and fallback endpoint repair.
- `bp_ort/src/navmesh/metrics.rs`
  - Navigation/follower metrics and jump-type histogram.

## Build

Build with the toolchain from the bp-ort repository (`nightly-2025-09-11`, Windows GNU target):

```powershell
cargo build -p bp_ort
```

The resulting DLL is `target\x86_64-pc-windows-gnu\debug\bp_ort.dll`. Copy it to `TF2BOT_Offline\plugins\bp_ort.dll`. The release package uses a stripped build.

The local build environment used for testing reduced the workspace members in `Cargo.toml` to `bp_ort`, `bspeater` and `shared` to avoid native dependencies from unrelated tools. That workspace-only build convenience change is not included in the patch.
