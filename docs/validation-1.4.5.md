# Horus Mod Starter 1.4.5 validation

## Scope and API

This release starts from Starter v1.4.4 (b2669d9). Both that release and the separate 2.0 RC line had per-model choices for aircraft. In Starter, a fresh placement requested the first built-in skin and the player's default loadout. Group members without overrides and factory aircraft also used defaults. A default LiveryKey is built-in index 0. Its faction depends on the aircraft.

The local Windows x64 installation was identified by the player as Nuclear Option 0.35.2. The runtime reported 0.35, Steam build 27525286, Unity 6000.3.28f1. The build used BepInEx 5.4.23.5 and a matching reference copy of Assembly-CSharp.dll. Inspection of FactionHQ.DeployAIAircraft and AircraftParameters.GetRandomStandardLoadout showed a draw from enabled native presets allowed by the HQ. Horus adds conservative filters. It does not simulate AI task assignment, rearming, logistics or every native mission filter.

The authoritative spawn path resolves the built-in livery key and complete loadout before Spawner.SpawnAircraft. Matching uses the model's actual faction references and original indices. The native vehicle and ship spawn signatures have no equivalent customization parameters. Existing fixed armament is unchanged. No additional workshop or local liveries are enumerated.

## Automated tests

Run these from a clean checkout with the .NET 8 SDK in PowerShell. The variable `$game` should point to a compatible game reference directory with its BepInEx core.

```powershell
dotnet build HorusMod.csproj -c Release -warnaserror -p:SkipPluginCopy=true "-p:NuclearOptionDir=$game"
dotnet run --project tests/HorusLogicTests/HorusLogicTests.csproj -c Release
dotnet run --project tests/AircraftSimulation/AircraftSimulation.csproj -c Release
./tests/RtsSimulation/Run.ps1
./tests/VerifyGameBindings.ps1 -GameDir $game -Plugin ./bin/Release/net472/HorusMod.dll
./tests/Offline/Build.ps1 -GameDir $game
```

- 222 general logic checks, 55 aircraft checks and 83 simulated RTS checks passed. The aircraft tests link the production selectors, placement snapshot, spawn plan and loadout service. Test doubles control the engine inputs and random indices.
- Cases include non-contiguous matching indices, a deliberate cross-faction choice, missing HQ, unavailable skin, stale preset, first and last random choices, fuel and mount identity, conflicts, HQ vetoes, unregistered weapons, disabled options, cargo, nuclear exclusions and default, empty or rejected fallbacks.
- The Release build passed with warnings treated as errors. Binary binding checks resolved all inspected game references. Probe DLLs are test-only and excluded from the distribution.

## Instrumented player results

Free Flight – Heartland ran in a separate player copy with isolated preferences, offline sockets and no network listener. The aircraft probe requires an isolated `RetestLocal` player with company name `HorusTests`, separate BepInEx configuration, the test plugin and `-probeAircraft`. Never put a probe in the live installation.

- **24/24 live aircraft** in single player. Per faction the probe checked four direct automatic spawns, a concrete copy with explicit skin 0, two group members, two world placements, two factory-route aircraft and a no-preset fallback.
- Primeva used an A-19 Brawler (CAS1) with two matching skins and five eligible preset signatures. Boscali used an Alkyon AB-4 (FastBomber1) with one matching skin and six eligible signatures. The final run observed both Primeva skins and five and six different loads respectively. Repeats remain valid.
- In this mission each side had 15 of 16 inspected models with an exact skin and eight with eligible presets. These counts depend on the mission and content. A T/A-30 Compass with no standard presets received its validated default and a fallback message on both sides.
- The probe checked live network fields, HQ, native mount identities and preset fuel at spawn. The explicit copy reused live mounts and fuel with a deliberately selected zero key. The factory test invoked the actual production spawn method in Sandbox, bypassing timing and charging. Timers and budgets ran separately in simulation.
- The hidden player delivered no OnGUI events. The probe called the same editor preparation method directly. It verified both eligibility counts and pending Specific and Standard preset choices. It did not validate physical clicks, the drawn window, on-screen notice readability or final texture rendering.
- A separate placement regression checked vehicle, aircraft, ship, building and group placement. It passed 5/5 in single-player world, 5/5 in single-player map and 5/5 in offline host world. Network listening was disabled.

## Manual retest

1. Close the game. Save your plugin and config folders outside the installation. Keep one Horus DLL. Extract the release's BepInEx folder and compare the DLL SHA-256 to its adjacent checksum. Check the startup line for Horus Mod v1.4.5.
2. Start Free Flight – Heartland in single player. Press F9, choose Primeva, select the A-19 Brawler in AIR and expand Place → Aircraft loadout, skin & pilot. Check Faction random and Random standard. Place several aircraft at altitude. Repeat with Boscali and the Alkyon AB-4.
3. Inspect each aircraft in the world. Under Manage select Copy current aircraft to inspect the mounted weapons. Compare them with the model's standard presets. Repeated rolls are expected, especially when only one skin matches.
4. Choose Specific, the first skin and an explicit Standard preset. Place, duplicate and redo. Check that the skin and loadout stay fixed. Switch back to automatic and try a T/A-30 Compass. If its preset count is zero, check the fallback notice and current mounts.
5. In Sandbox try a two-aircraft group with and without the group's override. For RTS choose a factory whose queue actually contains the model, and check production with its override off and on. Leave unrelated saved factories intact.
6. To roll back, close the game and restore the previous Horus folder, including its checksum. Restore saved settings only if needed. Do not leave a backup DLL in the plugin tree.

## Remaining limits

No physical retest of 1.4.5, remote client, live replication, dedicated server, combat, full factory cycle in the player, custom texture transfer, mod manager installation, other map or exhaustive model and weapon combination was verified. Preset files carry mount keys only. No guarantee is made for third-party aircraft or asset availability. The 2.0 RC branch is separate.
