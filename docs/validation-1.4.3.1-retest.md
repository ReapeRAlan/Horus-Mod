# Horus 1.4.3.1 (retest.1)

This local build targets the v1.4.3 line. It keeps the plugin version at 1.4.3.1. Identify it by the startup line `Horus Mod v1.4.3.1 (retest.1)` or the informational version `1.4.3.1+retest.1`. All gameplay checks used Free Flight – Heartland. The player reported 0.35.2. The executable reported 0.35, Steam build 27525286 and Unity 6000.3.28f1.

## Observed on the earlier 1.4.3.1 build

| Local player action | Observation |
| --- | --- |
| F9, GND, search, preview and place HLT Radar Truck | Duplicate, Focus, Move and delete worked. The clone advanced. |
| AIR and buildings | Alkyon AB-4 and Vertical Factory appeared after placement. |
| Sandbox, BDF Tank Platoon, Column, 30 m, map click | The message reported four units. The player saw one Type-12 MBT on the map. The full group was not counted in the world. |
| RTS Commander, Boscali, Ground Vehicle Factory, Arm Factory Placement, map click | Enabled factory remained at 90.0 s with zero produced and a missing Nailer message. The log repeatedly reported the missing key. |
| Sandbox to RTS | The factory list appeared empty. The saved file held only a version number. Reinitialization discarded the live list. |
| Catalog | W and S entered search text and moved the camera. Stars selected rows, including HLT Radar Truck and Spearhead at 1.50×. Filtering returned zero definitions. |
| Settings | Scaling from 1.00× to 1.50× and back and toggling Debug worked. The self-test was hard to read. |
| SEA, OTB-31 | Map icon showed LCAC. Focus showed a wake. Move was followed by displacement and rotation. |
| Alkyon AB-4, SEAD, 1000 m, yaw 90° | Map label showed ALT 1000m/HDG 90°. Copy current aircraft showed ARAD-116 x4 in both bays and Radar Jamming Pod. Applying Tusk reported one aircraft and a second copy showed Tusk. Combat and preset persistence remain untested. |

## What changed

The production resolver uses game definitions. Old stock names blocked the timer before the production tick could advance. The five built-in production queues now use native keys. Ground and naval replacements are explicit choices because the catalog had no Nailer or Goldfinch entry.

| Preset | Native keys in queue order |
| --- | --- |
| Ground Vehicle Factory | `LightTruck1_AA` (LCV25 AA) |
| Airbase Production | `COIN` (CI-22 Cricket) |
| Naval Yard | `LandingCraft1` (OTB-31) |
| Defense Battery | `Emplacement1_23mm`, `Emplacement1_MANPADS`, `Emplacement1_ATGM`, `guardTower1`, `pillbox`, `radarStation1` |
| Mixed Production | `LightTruck1_AA`, `COIN`, `LandingCraft1`, `Emplacement1_23mm`, `Emplacement1_MANPADS`, `guardTower1` |

Migration checks preset name, type, length, order and all historical keys. Unknown custom keys still require a valid definition. Config normalization can write missing economy settings and migrated stock entries on startup. Saved instances migrate in memory when loaded. The game supplies Newtonsoft.Json for nested settings, budgets and factory lists.

Sandbox and RTS share live factories within a mission. Sandbox suspends income and production. Returning to RTS resets budgets and retains live units, buildings and elapsed production time. On first RTS entry or before the first Sandbox factory creation, Horus checks the shared snapshot in `BepInEx/config/HorusMod/rts_factory_instances.json`. The file is global to this installation. Use Save Factories for a current timer snapshot. A version-only file contains no recoverable factories. A damaged list or duplicate IDs suspend autosave until a successful reload.

The catalog star and row now have separate hit areas. Named text controls pause Horus camera polling and ordinary shortcuts. F9 and F10 stay available. Free-camera collision behavior outside text entry is unchanged. The self-test uses bright PASS and FAIL labels with separate light detail text. Group restrictions appear in Place and RTS. With `AllowGroupPurchasesInRtsMode=false`, the default, use Sandbox for groups or turn off group placement to buy individual units in RTS.

## Validation on retest.1

- Release build completed with warnings treated as errors. The logic suite passed 87 checks. The binding verifier checked 167 game types and 555 members in the installed DLL.
- An isolated offline single-player test resolved all 15 production entries across nine unique identifiers. Ground Vehicle Factory produced one live, registered Boscali LCV25 AA after 90.006 s of active simulation. The charge was 0.44. The timer restarted. Sandbox paused the timer. Reentering RTS kept the produced unit in the faction count. Save and reload retained the timer and one building.
- World placement, map placement and offline host world placement each passed five checks. Each run checked a vehicle, aircraft, ship, building and a two-vehicle column with 45 m separation. These tests used the plugin entry points. The four-unit BDF group was a separate manual observation.
- The standalone hit-area and gesture harness passed 16 of 16 after the fix and 4 of 16 before it. Filter and preference checks passed 9 of 9. A separate camera harness passed 24 simulated movement and recovery checks. A hidden-window interaction attempt timed out before its first click. Physical input and visual contrast still need a player.
- Offline host ran with no listening socket. Remote clients, network replication, dedicated servers, combat, cross-map restores and long-running campaigns remain unverified. Only ground production completed a timed cycle.

## Repeat in a local mission

1. Confirm the startup marker. Open Horus with F9. In Place search for a ground vehicle. Type W and S, then press Esc or Enter or click outside the field. Movement should resume only after focus leaves.
2. At both 1.00× and 1.50×, click the HLT Radar Truck and Spearhead stars. Clear search and select the favorites filter. Verify addition and removal without arming either row. Repeat with MSV CRAM.
3. Place a new Ground Vehicle Factory on open terrain for Boscali in Sandbox. Select RTS Commander. Confirm a single building and a falling timer. Pause briefly in Sandbox and resume. Wait for 90 seconds of unpaused RTS time with sufficient budget. Check that one LCV25 AA appears and the next interval starts.
4. Check the group warning before placement, then check Debug and the self-test at both scales. Save and reload the factory list and confirm the same building and timer. Record the mode, exact action, clock time and redacted log excerpt for any remaining failure.
