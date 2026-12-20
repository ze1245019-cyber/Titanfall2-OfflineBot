# bp-ort AI modifications

This directory contains the source patch used by the bundled modified `bp_ort.dll`.

Upstream project: https://github.com/catornot/bp-ort  
License: Apache License 2.0 (see `LICENSE-Apache-2.0.txt`)

Apply from the root of an upstream bp-ort checkout:

```powershell
git apply ..\Titanfall2-OfflineBot\bp-ort-patches\bp-ort-ai-improvements.patch
```

The patch changes four Rust files:

- `bp_ort/src/bots/mod.rs`
  - FFA teams start at 7 instead of the invalid 3–6 range.
  - Adds per-bot opening-spread state.
- `bp_ort/src/bots/cmds_utils.rs`
  - Adds opening lane spread to path targets.
  - Fixes nearest-player selection.
- `bp_ort/src/bots/cmds/basic_combat.rs`
  - Fixes fallback target selection to choose the nearest enemy.
- `bp_ort/src/bots/cmds/battery_yoinker.rs`
  - Chooses nearest enemy/friendly targets and removes the incorrect friendly fallback.

Build with the toolchain from the bp-ort repository (`nightly-2025-09-11`, Windows GNU target):

```powershell
cargo build -p bp_ort
```

The resulting DLL is `target\x86_64-pc-windows-gnu\debug\bp_ort.dll`. Copy it to `TF2BOT_Offline\plugins\bp_ort.dll`. The release package uses a stripped build.

The local build environment used for testing reduced the workspace members in `Cargo.toml` to `bp_ort`, `bspeater` and `shared` to avoid native dependencies from unrelated tools. That workspace-only build convenience change is not included in the patch.
