# Horus Director preview

Development branch based on [Starter v1.4.5](https://github.com/ReapeRAlan/Horus-Mod/tree/v1.4.5). The [latest stable download](https://github.com/ReapeRAlan/Horus-Mod/releases/latest) and [release history](https://github.com/ReapeRAlan/Horus-Mod/releases) are separate from this work. The development build still carries the stable version number. Keep it in a separate test profile and identify it by Git commit.

## Direct a mission

1. Press **F9** in a running mission. The Place tab opens at the top with no tool armed. Choose a faction. Star a unit in the list to pin it. The shortcuts show three entries per row. Use **›** to cycle pages. Recent placements are tracked per faction for this mission, with saved recents as a fallback.
2. Fly with **WASD**, **Q/E** and either **Shift** key. Right-drag to look around. Scroll over the world for speed, or over the panel to scroll that panel. **Ctrl + wheel** adjusts placement altitude and **Alt + wheel** turns the preview. Add Shift to either shortcut for larger steps.
3. Select a favorite and click a valid spot. Hold Shift to keep placing compatible units. A ship preview accounts for nearby vessels and earlier members of the same group. Read the depth at the final center point. An unknown bottom is a warning. A center on land or an unresolved overlap blocks the placement. Bow, stern and draft still need a visual check.
4. Start a group order or patrol. Fly and right-drag while choosing points. A stationary right click or Esc cancels. Open and close the map to inspect the area without losing a draft. Enter confirms a patrol of at least two points.
5. **F10** hides Horus and suspends editor actions. The camera keeps moving. Press F10 again to resume the current tool. F9 exits. The game HUD and ongoing orders remain under the game's control.

### Camera settings

The adaptive profile interpolates from 24 m/s at 10 m above the surface to 800 m/s at 1,000 m. It uses sea level when terrain is unavailable. It does not prevent terrain collisions. The wheel multiplier ranges from 0.125× to 4×, with a total speed ceiling of 6,400 m/s. Shift requests a 4× boost. F9 resets the multiplier.

In **Settings → Free camera**, turn off adaptive speed for a fixed base of 800 m/s. Disable world vertical to use the camera's local up vector. Acceleration takes 0–1 second and defaults to instant response. Releasing movement stops immediately. Adjust the near and cruise speeds in the BepInEx Camera section.

## Reinforcements without an economy

In single player or as host, keep **Sandbox Mode** selected. Open **RTS → Factories & reinforcements**, choose a production preset, arm factory placement and click in the world. Select the site and check its queue. Choose **Pick rally point** and click the world or map to mark the destination. Right-drag to adjust your view. Right click or Esc cancels.

| Mode | When production stops |
| --- | --- |
| One batch | The requested number of units has been delivered. |
| Repeat | The requested number of batches has been delivered. Each unit uses one interval. |
| Continuous | The host pauses or cancels the order. |
| Replenish | Production waits at the target active count and resumes after a loss. |

Set the interval, quantity and maximum active units. Select **Start free reinforcements** on each intended site. The lower of the order limit and the site's positive limit applies. A full site freezes the clock. A blocked exit keeps one pending delivery and retries after two simulation seconds. Proximity checks are conservative approximations.

For a quick test use a ground vehicle factory, one batch of three, a 30-second interval and a cap of two. Expect vehicles at 30 s and 60 s. Remove the first at 80 s and expect the last at 110 s. A second, untouched factory should stay idle. No budget or income should appear. Manual placement remains free.

F9 and F10 leave production running. Entering RTS pauses free orders and retains the existing RTS budget reset behavior. Returning to Sandbox requires explicit resume. Cancel a pending free order in Sandbox before changing its queue. Free orders are session-only. Loading saved sites starts them with free production off. Existing site autosave still applies, so back up factory data before testing.

## Verification

Run the following from the repository root with the .NET 8 SDK and PowerShell.

```powershell
dotnet run --project tests/HorusLogicTests -c Release
dotnet run --project tests/AircraftSimulation -c Release
dotnet run --project tests/DirectorSimulation -c Release
./tests/RtsSimulation/Run.ps1
```

The director simulation links the production camera and input router against stand-ins for Unity, game input and destinations. The RTS simulation substitutes the game spawner. These tests cannot establish binary compatibility, actual collision clearance, native camera restoration or replication.

### In-game checks pending

Use a separate Windows x64 game profile with BepInEx 5 and a single Horus DLL. Record the exact game version, Steam build, map, control device and other mods. Run the stable build and this branch separately. Set `$game` to the local game directory first.

```powershell
dotnet build HorusMod.csproj -c Release "-p:NuclearOptionDir=$game" -p:SkipPluginCopy=true
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
./tests/VerifyGameBindings.ps1 -GameDir $game -Plugin ./bin/Release/net472/HorusMod.dll
```

- On Heartland and Cold Front in Inverno Highlands, enter and leave 20 times. Test pitch, Shift, scroll, text focus, Alt+Tab during a drag, returning to the cockpit and restarting the mission. Check for stuck input or a visible ghost after F10.
- Test a single vehicle, a mixed group, an aircraft, a building and a ship five times each where supported. Check aircraft presets and livery on the C-75, Q-4D and available HLT variants. Check ship spacing near a coast, open water, an occupied harbor and a missing seabed sample.
- Check a rally click, a blocked exit, an inactive site, a destroyed anchor, a missing HQ and a reload. Check orders continue while the editor is closed. Verify the host alone can enable free production and clients cannot place, delete or order units.
- Confirm terrain samples, wheel direction, UI scaling, menu capture and command feedback with real mouse input. Review the BepInEx log for missing API members or skipped definitions. A direct game API change can still require a rebuild.
