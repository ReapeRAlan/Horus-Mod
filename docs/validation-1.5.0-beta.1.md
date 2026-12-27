# Director 1.5.0-beta.1 · Verification and retest

This is a **prerelease** for solo testing. The build targets .NET Framework 4.7.2 and was compiled in Release with the .NET 8 SDK against local Nuclear Option 0.35.4 and BepInEx 5.4.23.5 assemblies. Deployment was disabled. No in-game run of this exact DLL is recorded.

## Evidence from the earlier development build

A player reported leaving a borrowed C-75 unexpectedly and losing the upper weapon and ammunition readout on re-entry. An earlier log recorded two C-75 sessions without a handback reason. Separately, the log showed three flight-entry rejections and a protective flight return. Those events do not establish the cause of the cockpit exits.

The native cockpit and map paths can hide the flight canvas. Attaching the combat HUD alone does not guarantee an already equipped station is bound. This build rebinds the station on entry, restores the flight canvas in cockpit view, and releases its HUD listeners on handback. Loss of focus, pilot or aircraft replacement, destruction and mission changes remain reasons to release control. A failed HUD refresh alone does not release the aircraft.

## Automated checks

The Release build completed with zero errors and warnings. Static resolution covered 195 game, Unity, Mirage and Rewired types and 648 members, plus 30 dependency types and 49 members. All resolved. The five non-public fields used by the surface driver were also checked by name and type against the local assembly. Runtime behavior can change with game updates.

| Suite | Checks | Coverage |
| --- | ---: | --- |
| HorusLogicTests | 402 | Selection, input, layout, camera, placement and shared policies |
| DirectorSimulation | 372 | 55 simulated scenarios for camera, pointer input, map contacts and orders |
| FlightGuardSimulation | 228 | Parked and low flight, cruise and hover, failed guidance, clock ownership, chat, menus, authority and mission changes |
| AircraftSeatTests | 62 | Re-entry, station changes, HUD listeners, views, pauses, eligibility, failures and pilot restoration |
| SurfaceDriveTests | 29 | Vehicle and ship control and release against stubs |
| RtsSimulation | 144 | Factory lifecycle, simulated production, economy, exits, persistence and mission transitions |
| AircraftSimulation | 55 | Aircraft skin and loadout selection with simulated objects |
| **Total** | **1,292** | **All passed** |

The simulations use isolated game objects, simulated time and selected production code. They cannot prove Unity callback order, camera or HUD rendering, controller behavior, physics or network synchronization. The RTS simulation compiles selected sections of the production factory manager with test doubles. Its missing-HQ warning is expected in the corresponding negative case.

For a local repeat, follow the build instructions in the [README](../README.md#building-from-source). Use the .NET 8 SDK from the source checkout and run the following PowerShell commands.

```powershell
$ErrorActionPreference = 'Stop'
foreach ($name in 'HorusLogicTests','DirectorSimulation','FlightGuardSimulation','AircraftSeatTests','SurfaceDriveTests','AircraftSimulation') {
    dotnet run --project "tests/$name/$name.csproj" -c Release
    if ($LASTEXITCODE) { throw "$name failed" }
}
./tests/RtsSimulation/Run.ps1
```

## In-game checks still needed

Use a disposable solo mission with backups. Check the startup marker, then repeat these steps.

1. As a spectator, choose a friendly AI C-75 with a known loadout. Close the map, clear orders, enter the cockpit and check the selected station and ammunition. Cycle weapons and spend a round where the loadout permits. Verify the count. Open and close the map, pause and resume, then switch out of cockpit view and back.
2. Press **F9** to hand back control. Check that the panel is visible. Enter the same aircraft twice more, then a different aircraft. Check the readout on each return. Try **F10** and **Esc** with the map closed. If a return is unexpected, look for `Ended vehicle control. Reason` in the log.
3. In your own aircraft, try **F9** while parked and then from a low, controlled flight. Check **SIM PAUSED**, free-camera motion and stopped factory timers. Open and close chat. Press **F9** to resume, verify the prior time scale and check flight input. Repeat in stable cruise with generous clearance. Monitor the aircraft throughout.
4. Drive an eligible vehicle and steer a ship, return both to AI, produce reinforcements and try selecting overlapping factory markers on **M**. Check the site count, faction and follow view. Compare an empty site and a blocked exit.

Remote clients, dedicated servers, multiplayer synchronization, all aircraft and crew variants, alternative HUDs, third-party units, controller layouts and every terrain or loadout combination remain unverified. Free-camera movement can still pass through terrain. Avoid using a valuable save for these tests.
