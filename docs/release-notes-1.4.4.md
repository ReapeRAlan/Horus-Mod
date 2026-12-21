# Horus Mod Starter v1.4.4

Horus Starter v1.4.4 updates the v1.4.3 line for Nuclear Option 0.35 on Windows x64. It includes the same plugin tested as `1.4.4+local.3`. The in-game version is **1.4.4**.

## Changes

- Updated unit and group placement, aircraft mounts, ordnance and targeting calls for the 0.35 game assemblies.
- Fixed RTS initialization when restarting a mission with RTS already active. Late factions receive their starting budgets without refunding earlier purchases. Missing HQs pause the affected factories.
- Updated recognized stock production queues and restored saved factory sites, timers and building choices. Sandbox pauses production. RTS group purchases remain disabled by default.
- Protected RTS files against invalid budgets, unsupported factory versions and changes made on disk after loading. Custom group names stay inside the groups folder.
- Separated favorite stars from catalog selection. Search and Ctrl+A / Ctrl+D no longer move the camera in the tested cases. Focus checks terrain and visibility. Manual flight can still cross hills.

## What was verified

**Physical retest on local.3.** In Free Flight – Heartland, Restart Mission kept RTS active. Both factions started at 10,000 credits without a manual reset or mode switch. One Boscali Ground Vehicle Factory had its building, resumed its timer and produced an LCV25 AA. The production count reached one and Boscali showed 1/30.

**Charge verification.** The production record showed a cost of 0.44 credits and 10,212.98 remaining. The whole-credit display rounded both balances to 10,213. The next observed balance was 10,226, consistent with faction and factory income. Prices depend on the game definition and local cost settings.

**Automated and earlier checks.** Local.3 passed 222 logic checks and 83 simulated RTS checks. The simulation used a fixed 20-credit vehicle to exercise spending and insufficient funds. Earlier local.2 player instrumentation covered 72 input cases, six Focus cases and five placement cases per path in single-player world, single-player map and offline host world tests. See `docs/validation-1.4.4.md` in the ZIP for the complete scope.

## Install

Close the game and back up plugins and configuration outside the game directory. Use BepInEx 5 x64. Keep one Horus installation and move old Horus or Zeus DLLs outside the plugin tree. Extract the `BepInEx` folder from `Horus_Mod_Starter_v1.4.4.zip` into the game folder. Verify the DLL against its adjacent `SHA256SUMS.txt`. The loader and game files are excluded.

## Limits

The physical retest used player-reported Nuclear Option 0.35.2, Steam build 27525286. The host test had no listener or remote peers. Remote clients, replication, dedicated servers, other maps and the full range of models, control schemes, factory types and loadouts remain untested. Attached units and automatic airbase or carrier registration need more testing. Factory saves are shared across maps. Back them up before changing scenarios. The separate 2.0 RC tools are outside this Starter release.
