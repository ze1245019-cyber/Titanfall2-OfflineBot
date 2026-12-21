# Changelog

## Offline Bot v1.4.2

- Added `-Playlist` and `-GameMode` options to `Start-OfflineBots.ps1`; command line now starts with `+setplaylist ... +mp_gamemode ... +map ...`.
- Added experimental `FrontierDefense` mode to `Switch-TF2Mode.ps1`: `mp_forwardbase_kodai`, `fd_easy`, `+mp_gamemode fd`.
- Verified offline launch reaches `GAMETYPE: fd`, generates 3 intro Bot teammates, shows the Frontier Defense HUD (harvester/currency/bot status), and native enemies damage/kill players.
- Known limitation: current Bot combat AI targets player entities only, so the 3 FD Bot teammates do not actively shoot Frontier Defense NPC waves.
- Verified normal TDM launch still reaches `GAMETYPE: tdm` and completes the 20-second navigation benchmark after reordering the startup arguments.

## TF2 Launcher v0.3.1

- Added the “启动边境防御（简单 · 实验）” button to the Offline Bot page and wired it to `Switch-TF2Mode.ps1 -Mode FrontierDefense`.
- Button includes an in-page note that FD Bot teammates currently do not target NPC enemies.

## Offline Bot v1.4.1

- Further jump reduction: obstacle-avoidance jumps now require sidestep to be active for 0.25s and use a 1.8s cooldown (was immediate with 0.9s cooldown). This removes the old hop on nearly every avoid.
- Bumped offline package version metadata/plugin SHA-256 for the v1.4.1 plugin.
- Verified on `mp_forwardbase_kodai` TDM: first-5-second jump starts dropped from 17 (v1.3.0) to 8 (v1.4.0) to 5 (v1.4.1); no plugin panic or script error.
- Launcher v0.3.0 version page will show current v1.4.1 and recommend updating from v1.4.0/v1.3.0.

## Offline Bot v1.4.0

- P1 jump reduction: jump links now use type-specific distance, low-obstacle trace, height and cooldown rules; same-level short jumps require very close proximity; height-only jumps require a real low obstacle.
- Added per-start `jump_start` verbose events, `jumpskip` and per-type metrics. In the first 5 seconds of a `mp_forwardbase_kodai` TDM run, startup jumps dropped from 17 (v1.3.0) to 8 (v1.4.0) while jump tags dropped from 7 to 5.
- P1 Titan navigation: partial Titan-hull paths are rejected; Titan targets whose nearest Titan navmesh point is more than 160 units away are blocked for 10 seconds; visible targets outside Titan navmesh cause the Titan to hold and shoot rather than drive into small spaces.
- Added `titan_unreach` metrics and `titan_unreachable` events.
- Added `version.json` to the offline package with version, build date and plugin SHA-256.
- Added P1 launcher compatibility: version page and feedback environment section read `version.json`.
- Retained v1.3.0 random unique loadouts, P0 navigation logging and the `NavBenchmark.ps1` automatic benchmark.
- Verified the 90-second offline TDM benchmark completes and reports jump metrics; no plugin panic or script errors occurred.

## TF2 Launcher v0.3.0

- Added a Version page showing installed Offline Bot version, build date, plugin SHA-256, game version, latest GitHub release and a clear update recommendation.
- Added a Bug Feedback page with title, map/mode, description and reproduction steps.
- Feedback page loads the latest Northstar log tail with local path and long-ID redaction, shows a preview and allows excluding logs.
- Feedback export creates a ZIP containing `feedback.txt`, environment details and (optionally) the redacted log; it can copy feedback text and open GitHub Issues, without uploading anything automatically.
- Added `version.json` reading to `GameService` and new offline plugin hashes to the known-plugin labels.

## Offline Bot v1.3.0

- P0 navigation diagnostics: added `bot_nav_debug` convar (0 off, 1 per-bot events, 2 verbose), `TF2BOT_NAV_DEBUG` environment default and per-bot event logs for stuck, repath, side avoidance, target blacklist, path failure, jump type, lookahead and map reset.
- Added `TF2BOT_Offline\tools\NavBenchmark.ps1`: starts a specified map, waits for the new match to reach Playing, samples navigation events/stats, stops the environment and writes a text report.
- Fixed jump-node progress starvation: popping a jump node no longer resets the route-progress timer, so repeated path regeneration cannot hide a stuck bot.
- Random per-match Pilot loadouts: first 20 bots get unique primary weapons from a shuffled deck; secondary, sidearm, ordnance, two passive slots, suit, race and titan class are randomized; a signature check prevents identical complete Pilot loadouts. Lobby bots get shuffled pilot/titan slots.
- Fixed random loadout validation: passive skills are selected from their correct slots, avoiding `Invalid Loadout Property` and `#RESETTING_LOADOUT` bot disconnects.
- Titan AI: Titan bots prioritize visible enemy Titans over pilots, hold class-specific combat distances and backpedal when targets get too close, dodge on a cooldown instead of every four frames, and use corrected horizontal distance checks for melee and titan mounting.
- Fixed a family of AI distance bugs where horizontal squared distance was computed as `dx² * dy²` instead of `dx² + dy²`.
- Verified random loadouts across 11 bots (no repeated primary weapons), no invalid-loadout resets, and navigation event logging in an offline TDM benchmark.

## Offline Bot v1.2.0

- Navigation follower now uses native navmesh paths with walkable-segment lookahead, engine trace validation and progress-based waypoint tracking.
- Added real stuck detection: bots monitor waypoint approach and directional movement; stalled routes are cleared and recovered in about two seconds instead of waiting for the old eight-second timeout.
- Added deterministic wall avoidance: left/right engine traces choose the clearer side, with proactive side-stepping only for close blocked waypoints.
- Opening lane-spread targets are snapped to the navmesh before pathing, preventing lane offsets from aiming into walls.
- Added target reachability memory: unreachable enemies, hardpoints and batteries are temporarily filtered from selection for four seconds.
- Jump handling now starts traversal jumps only near the node and while grounded; jump-type statistics are logged for tuning.
- Added navigation diagnostics for progress stalls, lookahead skips, avoidance starts, trace blocks, segment rejects, target blocks and jump types.
- Map-time resets clear path cooldowns and blocked-target memory when a new map loads.
- Tested on `mp_forwardbase_kodai` and `mp_eden` TDM runs with no plugin panic or navigation error.

## Offline Bot v1.1.0

- Updated bundled `bp_ort.dll` to navigation core v4 (jump tags, stuck reset, safer path queries).
- Added `-NoPause` and `-NoLaunch` support to the offline startup and mode-switch scripts.
- Added sanitized generic UID/player settings and freshened the complete release package.
- Added an offline package release used by TF2 Launcher one-click install/update.

## TF2 Launcher v0.2.0

- Added an “Offline Mode” switch to the Offline Bot page that applies offline patches/mods or restores official files without launching the game.
- Added `-NoLaunch` support to `Start-OfflineBots.ps1` and the offline path of `Switch-TF2Mode.ps1`.
- Added an “Updates” page with launcher update detection, release notes, download and self-replacement/restart.
- Added silent startup update check with a notification mark on the Updates navigation item.
- Added one-click offline Bot installation/repair, including Northstar v1.31.16 when it is missing.
- Released Offline Bot v1.1.0 with the latest navigation plugin and launcher-compatible scripts.
- Mod list now shows authors for known Northstar/offline mods and supports the user mod named 大明皇帝猪元璋.
- Added GitHub release service, update download verification and writable data-directory fallback.

## TF2 Launcher v0.1.1

- Fixed the backup list read-only `Run.Text` bindings (`DateText` and `SizeText`) that could cause repeated WPF binding error dialogs.
- Made settings writes fail-safe so a locked or read-only settings file does not prevent startup.
- Added a writable data-directory fallback: LocalAppData, then the launcher's `data` folder, then the temporary directory.
- Unhandled UI errors now show one dialog and close instead of cascading into repeated dialogs.
- Updated launcher version metadata to 0.1.1.

## TF2 Launcher v0.1.0

- Added a WPF / .NET 8 desktop launcher in `launcher/TF2Launcher`.
- Added game, Northstar, bp-ort plugin and offline-patch status detection.
- Added offline Bot, manual lobby and official mode launch buttons.
- Added official-file restore without launching.
- Added Northstar public server list browsing, search and copy-info actions.
- Added installed mod listing, enable/disable and ZIP import.
- Added offline mod/plugin backup, restore and backup deletion.
- Added latest Northstar log viewer.
- Added game path settings and orange/cyan/violet accent themes.
- Added `-NoPause` and UTF-8 output support to the mode/offline scripts for hidden launcher subprocesses.

## Unreleased - Navigation core v1

- Added per-bot navigation-query initialization retry when the map navmesh is not ready.
- Added fallback nearest-poly extents and separated no-start/no-end error categories.
- Added path status, partial-path and straight-path fallback counters.
- Added zero-origin guards and stopped repeated warning spam in path failures.
- Added a 30-second `nav stats` diagnostic summary.
- Fixed `findPath` jump-type output buffer and enabled jump links in `findStraightPath`.
- Added jump flags to path points so bots no longer bunny-hop on every flat waypoint.
- Added an 8-second no-progress path reset and `nav follow` counters (`jumptags`, `stuck_reset`).
- TDM comparison test: baseline run logged 152 nearest-poly warnings and 76 path failures; the first navigation-core build logged zero warning lines and accumulated 37 failed requests (24 no-start, 13 no-end) across 3351 requests, with zero script errors.
- Latest TDM follower test: 5702 requests, 42 failed requests (26 no-start, 16 no-end), 1784 straight-path fallbacks, 588 jump-tagged waypoints, 4 stuck resets, zero script errors.

## v1.0.0 - 2026-12-20

### Offline launch and packaging

- Added a local offline LSX authentication service and local mock Northstar master server.
- Added local engine/Northstar patches so the offline mode starts without launching the real EA App.
- Added automatic installation and backup of the modified bp-ort plugin and offline mods.
- Added `一键切换正版与离线.bat` for switching between official Steam/EA App mode and offline Bot mode.
- Added install check, stop, restore and cleanup scripts.

### Bots and modes

- TDM 6v6 with 11 bots and a full dropship intro for two-team `classic_mp` modes.
- Pre-spawned dropship bots for TDM/TT and other compatible two-team modes.
- Manual private-match mode with five lobby placeholder bots.
- FFA team fix for TFFA / Amped Killrace, avoiding invalid teams 3–6.
- Mode AI mapping for CTF/CTF Comp/Raid, CP and `hh`; generic combat AI elsewhere.
- Per-team battery thief role using bp-ort simulation type 18, with health checks.
- Bot loadout diversity across default Pilot 0–9 and Titan 0–6 loadouts.

### AI improvements

- Added script-level stuck detection and jump escape.
- Added opening lane spread: nine lanes for 30 seconds, fading out near the target, to reduce bots walking in a single-file queue.
- Fixed target-selection code that picked the farthest enemy instead of the nearest.
- Fixed battery thief target selection and removed the incorrect friendly-titan fallback.
- Fixed bp-ort obstacle-avoidance jump cooldown so `jump_hold` is not reset every frame.

### Persistence

- Added local pdata persistence via mock master endpoints.
- Manual mode reads/writes `TF2BOT_Offline\persistence\<UID>.pdata` with `.bak` backups.
- Added default placeholder pdata and reset instructions.

### Known limitations

- Requires Steam Titanfall 2 `v2_0_11_0` + Northstar `v1.31.16`.
- Official mode requires a real EA App and Steam/EA login.
- Full navmesh/pathfinding fixes remain incomplete.
- Battery theft and riding behavior are still experimental.
- Opening lane spread is not physical bot-bot collision avoidance; narrow corridors can still queue.
