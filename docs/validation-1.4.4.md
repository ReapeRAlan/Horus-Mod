# Horus Starter 1.4.4 local.1

This candidate targets the stable Horus line. Validation used Nuclear Option on Windows x64, Steam build 27525286, Unity 6000.3.28f1, BepInEx 5.4.23.5 and Free Flight – Heartland. The player reported 0.35.2. The runtime identifies itself as 0.35.

## Keyboard change

Ctrl+A selected Horus units and moved the camera left. Ctrl+D could similarly duplicate the selection and move right. The router handled a press once, then the camera independently read a held key or a smoothed axis. The router now keeps the command letter until key-up, even when Ctrl comes up first. The camera filters residual lateral input and accepts fresh movement. An existing movement key followed by Ctrl does not trigger a new command. Text editing retains keyboard priority.

## Checks on this build

| Check | Result |
| --- | --- |
| Release build, warnings treated as errors | Passed |
| Logic suite | 131 checks passed |
| Offline keyboard sequence | 52/72 on 1.4.3.1 retest.2 and 72/72 on this candidate |
| HLT Focus by map and world, three initial pitches | 6/6 |
| Vehicle, aircraft, ship, building and two-vehicle column | 5/5 each for local world, local map and offline host world placement |

The keyboard check used two HLT Radar Trucks, real selection, duplication and camera code in an isolated player. A test plugin supplied synthetic keyboard and Rewired samples to Horus and simulated text focus. Each of the two input paths exercised 36 frames including both Ctrl keys, holding the command, release order, axis decay, fresh movement, W during a command, S, Q/E, diagonals, Shift, and editing. The same sequence reproduced the earlier drift. The candidate had zero lateral movement during the commands, and the two duplicate commands created exactly two additional registered trucks.

The optional test source is in `tests/Offline` in the repository. Use `Build.ps1` there with the .NET 8 SDK and game references. The test plugin requires an isolated RetestLocal player copy, HorusTests profile and the `-probeShortcuts` flag. It runs a local single-player mission without a network listener. It is excluded from the package.

## Earlier physical retest

On 1.4.3.1 retest.2 the player confirmed Focus for map and world HLT placements, the context menu, Duplicate and Shift held before and during the selection click. A fast Shift gesture was inconclusive. Upward initial pitch was covered by instrumentation only. After a restart, loading the same saved Boscali factory twice in Sandbox left one paused entry and one visible building at the saved location. In RTS the recovered timer completed, the live count reached one and an LCV25 AA appeared nearby. The player deleted the test site and saved an empty list.

## Repeat with a physical keyboard

1. Confirm the startup marker **Horus Mod v1.4.4 (local.1)**. Place two HLT Radar Trucks and switch to Select with the map closed.
2. Hold Ctrl, tap A, then keep A down and release Ctrl first. Check that all Horus units are selected and the view stays still. Release A and press it again to move left.
3. Select one truck. Hold the other Ctrl key and D. Check that one clone appears with no lateral drift or repeated cloning. Release D first. Check ordinary D and Shift+D movement.
4. Check W during Ctrl+A and normal W/S/Q/E movement. Focus search and try Ctrl+A, Ctrl+D and WASD. Check that the camera and world selection stay still. Leave search and confirm movement resumes.

## Scope

These checks do not verify physical keyboard timing on the candidate, every remapping or controller, all maps, every unit or all factory and loadout variants. The offline host ran without remote peers. Remote clients, replication and dedicated servers remain untested. Starter does not provide a remote administration interface.
