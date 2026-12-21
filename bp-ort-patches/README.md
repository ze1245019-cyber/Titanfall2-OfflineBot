# bp-ort AI and navigation modifications

This directory contains the source patch used by the modified `bp_ort.dll`.

Upstream project: https://github.com/catornot/bp-ort  
License: Apache License 2.0 (see `LICENSE-Apache-2.0.txt`)

Apply from the root of an upstream bp-ort checkout:

```powershell
git apply ..\Titanfall2-OfflineBot\bp-ort-patches\bp-ort-ai-improvements.patch
```

## Changed files

- `bp_ort/src/bots/mod.rs`
  - FFA teams start at 7 instead of the invalid 3–6 range.
  - Stores per-bot opening-spread state.
  - Adds a navigation-query initialization retry timer.
- `bp_ort/src/bots/cmds/mod.rs`
  - Retries navigation-query initialization and hull switching once per second.
  - Recovers when the map navmesh was not ready when the bot connected.
- `bp_ort/src/bots/cmds/basic_combat.rs`
  - Selects the nearest enemy in the fallback target path.
- `bp_ort/src/bots/cmds/battery_yoinker.rs`
  - Selects the nearest enemy/friendly titan and removes the incorrect friendly fallback.
- `bp_ort/src/bots/cmds_utils.rs`
  - Adds opening lane spread to path targets.
  - Guards against zero-origin path requests.
  - Fixes nearest-player selection.
  - Uses navigation jump tags and height checks instead of constant bunny-hopping.
  - Clears and recalculates the path after 8 seconds without waypoint progress.
- `bp_ort/src/bots/cmds_exec.rs`
  - Periodically logs navigation counters.
- `bp_ort/src/navmesh/mod.rs`
  - Registers the navigation metrics module.
- `bp_ort/src/navmesh/navigation.rs`
  - Adds fallback extents for nearest-poly lookup.
  - Splits no-start/no-end errors and records path success/failure/partial statuses.
  - Uses the snapped navigation endpoint for path construction.
  - Clears stale path and endpoint data when switching hulls or when a new path query fails.
  - Passes the correct mutable jump-type buffer to `findPath` and enables jump links in `findStraightPath`.
  - Keeps straight-path jump flags aligned with reversed path points and exposes `next_point_with_jump`.
  - Keeps jump-type arrays at their allocated length and fixes one-poly path point order.
- `bp_ort/src/navmesh/metrics.rs`
  - Adds atomic navigation/follower counters and a 30-second `nav stats`/`nav follow` summary.

## Build

Build with the toolchain from the bp-ort repository (`nightly-2025-09-11`, Windows GNU target):

```powershell
cargo build -p bp_ort
```

The resulting DLL is `target\x86_64-pc-windows-gnu\debug\bp_ort.dll`. Copy it to `TF2BOT_Offline\plugins\bp_ort.dll`. The release package uses a stripped build.

The local build environment used for testing reduced the workspace members in `Cargo.toml` to `bp_ort`, `bspeater` and `shared` to avoid native dependencies from unrelated tools. That workspace-only build convenience change is not included in the patch.
