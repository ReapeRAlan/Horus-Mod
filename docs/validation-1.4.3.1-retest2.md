# Horus 1.4.3.1 (retest.2)

Local Windows x64 build for Nuclear Option, tested with Free Flight – Heartland. The player reported 0.35.2. The runtime reported 0.35, Unity 6000.3.28f1 and Steam build 27525286. The plugin version remains 1.4.3.1. The startup marker and informational version distinguish this build from retest.1.

## Player observations on retest.1

The HLT Radar Truck star toggled without arming the row. The favorites filter showed it. W and S changed the search text without visible camera motion. W resumed motion after leaving search. HLT placement, duplication, Move and Delete worked. An Alkyon at 1000 m and 90° showed Tusk in both bays. Debug PASS was readable.

The Boscali Ground Vehicle Factory produced one live LCV25 AA after about 90 seconds. Sandbox paused the timer and RTS resumed it. After restarting the game, the initial Sandbox list was empty. Load Factories restored a paused site with about 85.2 seconds remaining and an empty live unit count. The player then deleted this test site and saved.

Player-prev.log and Player.log show the same factory ID, building key and requested global position across sessions. The second session logged successful recreation, then deliberate deletion and two saves of zero factories. BepInEx retained the second session. The Steam HTTP 504 and Discord warnings carried no Horus stack. There was no Focus exception. The visible error was the camera position.

## Camera regression

Manage, the context menu and F share FocusSelection. A null rotation passed to the game made it back the camera away along the previous forward vector. Looking upward moved the camera under a ground target. Horus now passes an explicit rotation, tests the local surface and terrain sightline and increases the viewing angle until the view clears the terrain. A blocked view leaves the camera in place. The next right-drag uses the same angles. This does not constrain ordinary free flight.

Two HLT Radar Trucks were placed through map and world entry points. The offline probe selected each and invoked FocusSelection from three starting pitches. Each measurement sampled the main camera and the camera rig after 0.35 s. Positive pitch looks down.

| Placement | Starting pitch | Previous height above terrain | Corrected height above terrain |
| --- | ---: | ---: | ---: |
| Map | −30° | −24.25 m | 20.97 m |
| Map | 0° | 0.73 m | 20.97 m |
| Map | 29° | 24.99 m | 26.49 m |
| World | −30° | −23.97 m | 21.27 m |
| World | 0° | 1.05 m | 21.27 m |
| World | 29° | 25.27 m | 26.77 m |

All six corrected cases had a clear sightline and aligned camera controls. Two of six met all criteria on retest.1. The regression suite also covers synthetic slopes, obstructed views and negative local coordinates.

## Restart regression

An isolated retest.1 session saved a Ground Vehicle Factory with 4.8 seconds elapsed. The following tests used two separate fresh retest.2 launches, each reading that same snapshot. The player's game directory and preferences were outside the test copy.

| Fresh session | Result |
| --- | --- |
| Sandbox, Load Factories twice, switch to RTS | One registered building after both loads. The timer stayed paused at 4.8 elapsed. A tracked Boscali LCV25 AA appeared 85.202 s after resuming. |
| Enter RTS without manual loading | One registered building. A tracked Boscali LCV25 AA appeared after 85.204 s. |

Each test checked the live building key, global position, heading and nearby building count. Position error rounded to 0.000 m and heading error to 0.00°. The counter started at zero and reached one. The timer restarted in both cases. A generated factory was previously labelled “virtual” even when its building was present. The UI now indicates whether the building exists. The saved building takes precedence over later preset changes. The stored global position goes directly to the spawner. See [factory controls](../README.md#rts-factories--production) for loading rules.

## Repeating the checks

Run the [logic suite and game binding verifier](../README.md). The two test plugins under `tests/Offline` are separate from the shipped DLL. With DOTNET_ROOT pointing to the .NET 8 SDK installation, run `./tests/Offline/Build.ps1 -GameDir $game` after building Horus. Use only an isolated graphical player copy named RetestLocal with company and profile HorusTests, a clean test config and no active network. The probes reject the Steam game directory. Keep them out of a regular installation.

- Use `-probeFocus` for map and world HLT tests. Add `-probeFactoryFocus` to check a previously saved factory site.
- Use `-probeAnchorSave` once with an empty test factory list. Keep the generated configuration and reference file between launches. Run `-probeAnchorLoad` and `-probeAnchorAuto` on separate launches. Allow at least 130 seconds per restore. The probes exit automatically.

## Limits

These are local code-driven tests. The retest.2 UI still needs physical clicks and keyboard verification. There is no validation of remote clients, network synchronization or dedicated servers. Coverage does not extend to every map, terrain profile, unit, factory type, attachment, group or loadout. The instance file is shared across maps. This test restored a generated building on the same map. It did not restore a mission, its spawned army or an attached carrier.
