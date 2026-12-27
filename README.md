# Horus Mod Director

**v1.5.0-beta.1 · Windows x64 · Nuclear Option 0.35.4 · BepInEx 5**

[Download the Director beta](https://github.com/ReapeRAlan/Horus-Mod/releases/download/v1.5.0-beta.1/Horus_Mod_Director_v1.5.0-beta.1.zip) · [Release notes](docs/release-notes-1.5.0-beta.1.md) · [Controls and first mission](docs/director-preview.md) · [Validation and limits](docs/validation-1.5.0-beta.1.md)

Horus gives you a free camera and mission tools. Place aircraft, vehicles, ships and buildings, move groups, customize loadouts and set up factories. In solo play you can also drive a vehicle, steer a ship or fly an AI aircraft.

> [!WARNING]
> This prerelease still needs an in-game test on this exact build. Use a disposable solo mission. **F9** from your own aircraft can pause the simulation or request native autopilot assistance. Read the [flight precautions](docs/director-preview.md#leaving-the-cockpit-in-solo-play) first.

## Install or roll back

1. Close Nuclear Option. Back up `BepInEx/plugins`, `BepInEx/config`, mission saves and player preferences outside the game. Keep a copy of `BepInEx/config/HorusMod`, including the factory list. Site edits can trigger autosave.
2. Use [BepInEx 5 for Windows x64](https://github.com/BepInEx/BepInEx/releases). Move older Horus and Zeus plugins outside the entire plugin tree. Preserve other mods and settings.
3. Extract the ZIP's `BepInEx` folder into the game directory. Verify the single `BepInEx/plugins/HorusMod/HorusMod.dll` against the adjacent `SHA256SUMS.txt`.
4. Launch the game. BepInEx displays the numeric plugin version **1.5.0**. Look for **Horus Mod Director v1.5.0-beta.1** in `BepInEx/LogOutput.log` to identify the beta.

To roll back, close the game and save any new work separately. Move Director outside the plugin tree, restore the prior plugin and checksum together, and restore only the settings and saved data you intend to revert.

## First mission

Start a solo mission as a spectator. Press **F9**, choose a faction in **Units**, then click a row and place the preview in the world or on the **M** map. Select a unit and press **F** to follow it. Use **Orders** to issue a command or take control. Open **Factories** to start free reinforcements or enable RTS budgets.

The sidebar has three sizes, a collapse button and a settings gear. Use **More** for filters and the info button for details. The bottom bar changes with the selected tool. **Ctrl+F10** resets a misplaced panel and the UI scale.

## Controls
| Control | Action |
| --- | --- |
| **F9 / F10** | Enter or leave Director / hide or show its panel. During unit control, either key first returns the unit to AI and shows the panel. Both keys are configurable. |
| **Left Click** | Select a unit or place the armed unit or group. Drag to box-select. |
| **Shift + Left Click** | Toggle a unit in the selection, or keep placement armed. For world selection, hold Shift through mouse release. Two quick clicks on the same unit type can select all visible matches. |
| **Middle Click** | Delete the unit under the cursor or its selection, subject to [Safe Delete](#safe-delete). |
| **Right Click** | Click terrain to move. Click a selected or neutral unit for the command menu. With a selection, click a known enemy to attack or a friendly unit to guard. |
| **Alt + Right Click** | Open the terrain menu for Move, Attack-Move and Patrol. |
| **Right-drag** | Rotate after more than 10 pixels of movement. A stationary hold still counts as a click. |
| **F / H / Delete / Esc** | Toggle follow, hold position, delete or cancel. |
| **Ctrl+A / Ctrl+D** | Select all tracked Horus spawns or duplicate the selection. Press either Ctrl key first. Release the letter before pressing it again to strafe. W and S remain available. |
| **Ctrl+Z / Ctrl+Y** | Undo or redo supported actions. |
| **Ctrl+1–9 / 1–9** | Assign or recall a control group. |
| **W/A/S/D, Q/E** | Move and descend or climb. Choose world or camera up in Settings. Hold either Shift key to boost. |
| **Scroll over world** | Adjust camera speed. Settings offers height-based or fixed speed. |
| **Ctrl + Scroll / Alt + Scroll** | Adjust altitude or yaw. Add Shift for larger steps. |
| **M** | Toggle the map. A borrowed cockpit stays active. Surface control and AI guidance end. |

**Orders → Tactical Orders** opens the command menu and offers Hold, Clear Orders, Weapons Free and Hold Fire. For group orders, select units, choose Move, Attack-Move, Patrol, Attack Target or Guard/Escort, then click a destination or target. Right-click or Esc cancels. In patrol planning, left-click to add a waypoint, Backspace to undo and Enter to confirm.

Use **Weapons Free** or **Hold Fire** for eligible AI units. Hold Fire leaves evasion and countermeasures active. Set `AI.ImproveAIBombingAccuracy=false` to disable Horus corrections for conventional AI bomb release.

### Placement Tools

Open **Units → Details → Placement** to adjust the ghost preview, altitude, yaw, ground snapping, experimental surface alignment, grid spacing and rotation steps. The preview is local to the editor. **Spawn Ground Units Stationary** requests a hold for ground vehicles and ships.

**For ships, choose open water.** Horus sets the spawn height from sea level and placement offsets. The manual preview includes spacing adjustments and tests the final center for land. Unknown depth triggers a warning. Verify hull clearance and draft yourself, including at naval factory exits.

### Aircraft Loadouts, Liveries, and Hardpoints

Press **F9**, arm an aircraft in **AIR** and choose a faction. Expand **Units → Details → Aircraft loadout, skin & pilot**. The starting choices are **Faction random** and **Random standard**. Each new aircraft gets a separate draw. Repeats are possible.

**Skin** uses the model's built-in list. **Faction random** draws only from exact faction matches. **Faction first** uses the first match. **Specific** lets you pick any listed skin, including index 0. **Game default (0)** requests the original first skin. If no faction match exists, Horus reports the fallback and prefers an unassigned skin before the game default. The default can belong to a different faction.

Horus presets store mount keys only. Cargo inventories stay with the game. The **Loadout** menu offers these options.

- **Random standard** draws one complete enabled native preset with its fuel. Horus rechecks the model's advertised mounts, conflicts, mission and HQ limits. Automatic draws exclude nuclear weapons and loaded cargo. If no preset qualifies, Horus reports the fallback and tries a validated safe default, then empty weapon stations. It blocks spawning if a safe loadout cannot be built. A neutral aircraft without an HQ skips the preset draw.

- **Default** uses a fresh copy of the native default loadout.
- **Standard Preset** uses a preset exposed by `AircraftParameters.StandardLoadouts`.
- **Current Session** reads `GameManager.aircraftCustomization` when available. This selection lasts for the current session.
- **Horus Saved Preset** loads a named preset from `BepInEx/config/HorusMod/aircraft_loadouts.json`.
- **Copy Current Aircraft** starts from the selected aircraft's installed loadout.
- **Custom Hardpoints** lets you choose a compatible weapon for each native `HardpointSet`.

Selections are separate per model for the current mission. **Use skin and loadout in groups** and **Use skin and loadout in RTS factories** opt that model into your choices. Otherwise group members and factory aircraft use the two automatic modes. The unit HQ governs each spawn. Factory pilots retain their normal skill. These switches are independent of saved factories and named weapon presets.

Use **Orders → Selected Aircraft Loadout & Skin** to change an existing aircraft. Skin and loadout are separate actions. A failed automatic loadout leaves current equipment in place. Duplication and redo reuse the concrete skin and loadout instead of rolling again.

One hardpoint entry may represent a symmetric pair of pylons. Manual and saved choices use the mounts advertised by each `HardpointSet`. Horus checks exclusions, HQ and event restrictions, and nuclear escalation rules. Native presets and session data may include hidden mounts that appear as read-only choices. Compatible mod aircraft can use the editor even without standard presets.

Create, duplicate, rename, delete or apply named presets per aircraft `jsonKey`. For a batch change, select aircraft that share the same definition. Horus rejects mixed models.

Ground vehicles and ships have fixed weapon installations in the current game API. Horus can diagnose or use supported rearming behavior, but it does not present those units as having interchangeable aircraft-style loadouts.

### Expanded Catalog, Props, and Experimental Content

The catalog distinguishes spawn kind, placement surface, registration status and capabilities. It covers the native aircraft, vehicle, ship, building, scenery, missile and `otherUnits` collections plus requested lookup-only definitions. **Network Registered** indicates a local runtime `IndexLookup` entry. It says nothing about remote asset availability or replication.

- Use **Refresh Catalog** after enabling or loading another content mod if its definitions do not appear immediately.
- Unnamed definitions are shown as `??? · jsonKey` and carry status badges such as `Unlabeled`, `Experimental`, `Disabled`, `Event`, `Modded`, or `Lookup Only` when detectable.
- `WeaponMount` definitions are hardpoint choices and cannot be placed as independent props.
- **Force incompatible content** is disabled by default. Enabling it allows a confirmed per-session attempt to spawn lookup-only definitions, but cannot make an unregistered prefab network-safe. Such objects may fail, throw game errors, or desynchronize multiplayer clients.

#### Logistics and Naval Resupply

Horus identifies supply objects from prefab components.

- `Rearmer` reports ammunition support, linked unit, range, capacity and single-use behavior. Horus also reads surface-specific flags when available.
- `Refueler` reports fuel support.
- `UnitStorage` reports unit storage/deployment and is not classified as ammunition rearming.
- `WarheadStorage` reports warhead stock and is not classified as ordinary naval ammunition.

Catalog filters include **Logistics**, **Ammo**, **Naval Resupply**, **Fuel** and **Storage**. The ship resupply indicator reports component compatibility. **Spawn Naval Resupply** uses the selected ship's non-neutral HQ and faction, places supply within the detected rearming range and calls `RequestRearm()`.

Actual ammunition transfer and single-use consumption remain unverified, including for `NavalSupplyContainer1` and `NavalPallet1`.

#### Live Ordnance

Native `MissileDefinition` entries appear as **Live Ordnance**. They can be placed only as individual Sandbox spawns and are excluded from groups, repeat placement, RTS/factory queues, saved group presets, duplication, and undo/redo. This remains experimental, especially for lookup-only definitions and multiplayer.

- **World Point** drops the weapon above the clicked point.
- **Track Selected** requires one active unit and a weapon with a native seeker. Click the launch point. Horus aims with motion lead and the native seeker continues tracking.
- **Impact Selected** uses the selected unit's predicted position and the target-relative height. Click to confirm. Guided weapons may continue tracking. Unguided bombs and rockets receive initial lead and remain ballistic.

Horus does not parent live weapons to units or force an explosion inside their collider. Native physics, collision, fuze/arming, network behavior, and damage remain in control of the game.

### Groups & Formations
Open **Units → Details → Groups & formations** and turn on **Enable Group Spawning** in Sandbox. The unit count slider runs from 1 to 20. The spacing slider runs from 5 to 200 m. Native convoys use the faction's composition. Group orders on existing units are separate from purchasing a group.

To save a **Custom Group**, select a unit type and click **Add Selected Unit** for each member. Use **X** to remove a member. Enter a plain filename without a path, then click **Save Group**. Files are stored in `BepInEx/config/HorusMod/groups/`. Use `<` and `>` to browse and **Load Selected** to restore a group.

### Safe Delete
By default, Horus can delete only units it spawned in the current session. Terrain, roads and static map geometry remain protected. The **Safety** options `AllowDeletingNonHorusUnits` and `AllowDeletingOriginalMissionUnits` extend deletion to other gameplay units and built-in mission units respectively. Leave both off to protect mission content.

### RTS / Commander Mode

On the **Factories** tab, choose **Sandbox Mode** for free placement or **RTS Commander Mode** for paid placement. Sandbox pauses paid production and income. In solo play or as host, start [free reinforcements](docs/director-preview.md#reinforcements-without-an-economy) separately at each site. Entering RTS resets faction budgets. Switching modes within one mission keeps the live factories, production timers and tracked units.

If you restart the mission while RTS is selected, leave the mode unchanged. Horus initializes budgets automatically as the game registers factions. A late faction gets its own balance. Ordinary updates and temporary service interruptions preserve existing purchases. **Reset Match Economy** deliberately resets balances.

With no registered factions, RTS displays **No registered factions** and leaves saved sites untouched during automatic startup. A registered faction can have a budget without a headquarters. Its factories remain paused until it has an active HQ. A saved site whose faction name does not match its index also stays paused to avoid charging another team.

- **Manual placement** normally takes one click after selecting a unit. With `RequireDeploymentConfirmation=true`, the first click arms the purchase and the next click deploys it. This is separate from **Place factory on world or map**.
- **Group purchases** are disabled by default in RTS. Turn group spawning off to buy a single unit, or set `RTS / AllowGroupPurchasesInRtsMode=true` to allow groups. Horus checks the whole requested group and charges for successful spawns.
- **Prices and caps** come from `BepInEx/config/HorusMod/rts_economy.json`. A `jsonKey` override sets the price directly. Otherwise Horus uses `UnitDefinition.value` times `unitCostMultiplier`. Manual purchases check the faction budget and, when enabled, a positive faction unit cap.
- **Duplicate** creates fresh units without copying orders or damage. It skips live ordnance and bypasses the RTS purchase, budget and faction cap checks. Avoid it in budget-limited scenarios.

#### RTS Factories & Production

1. Select a playable faction with an active HQ. Open **Factories → Build** and choose a preset. Automatic registration of airbases and carriers is off by default.
2. Select **Place factory on world or map** and click in the world or on the map. Use **Attach to aimed unit** for an existing unit.
3. Open **Sites** to inspect the factory status, timer and queue. Add compatible catalog entries under **Queue & site controls**. In Sandbox, click **Start free reinforcements** to begin delivery. Use **Pick rally point** and click the destination on the map or in the world.

**Economy Outpost** generates income. The production presets cover ground, air, naval, defense and mixed queues. **Ground Vehicle Factory** starts with an LCV25 AA (`LightTruck1_AA`) on a 90-second RTS cycle. Sandbox orders have their own interval. For ships, face the factory toward open water and leave room ahead and to either side.

In RTS Commander, each factory checks its own live production limit. When both the global and per-factory budget options are enabled, insufficient funds pause the timer and a successful spawn deducts the cost. The balance display rounds to whole credits. For small charges, check the production cost and remaining balance in the Horus log. Produced units count toward the faction total, but production does not enforce the faction purchase cap and can exceed it.

#### Saving and restoring factories

In **Factories → Files**, **Save Factories** records global position, heading, building, faction, queue, elapsed production time, rally point and settings. Edits can also trigger autosave. The installation shares one saved list across maps. Back it up before changing scenarios.

After a restart in Sandbox, the list starts empty. Restarting a mission while RTS stays active automatically restores the saved sites once the mission and roster are ready. Use **Load Factories** to inspect saved sites immediately. If the list has not been loaded yet, Horus reads it on the first switch to RTS or before creating the first Sandbox factory. Loading a saved list can replace live edits. A legacy file containing only a version number has no sites to restore.

Horus recreates its own buildings at saved sites when possible. Look for **Horus building present** and use **Focus factory building** to inspect the result. An attached factory needs its original unit to be found again. A fresh mission starts with zero live produced units. The save excludes spawned vehicles and budget balances.

#### Recovering configuration files

Back up `BepInEx/config/HorusMod/` before repairs. Check the on-screen warning and `BepInEx/LogOutput.log`.

- Invalid or unsupported factory data pauses factory edits, saving and production. Repair or restore `rts_factories.json` (presets) and `rts_factory_instances.json` (sites) as needed. On the **Factories** tab, use **Reload Factory Config**, then **Load Factories**. This build reads version 1 factory files.
- If `rts_economy.json` fails to load, Horus keeps the last usable settings or defaults in memory and suspends saving cap changes. Repair the file and choose **Debug → Reload RTS Economy Config**. If the tab is hidden, enable **Settings → Show Debug tab**. Reenter RTS to apply starting budgets and caps. This resets current balances.

### Multiplayer permissions

Single player and the local host can place, order and delete eligible units. Remote clients have no remote Game Master interface. Direct driving, the aircraft seat, flight protection, automatic simulation pause and the extra factory map markers are solo features. In multiplayer, open Horus as a spectator with flight controls disabled. Remote clients, replication and dedicated servers remain unverified.

### Follow, drive and fly

Select one unit or a group and press **F**. Right-drag to orbit, scroll over the world for distance and press **F** or move to release. Free-camera flight can pass through terrain or water. Press **E** to climb or follow a visible unit to recover.

For direct control, select one eligible AI unit in a running solo mission and clear its tactical orders. Choose **Drive vehicle**, **Take helm** or **Enter cockpit**. **Guide via AI** uses the unit's existing AI to follow your directions. See [controls and restrictions](docs/director-preview.md#control-one-unit).

From your own aircraft, **F9** requests flight assistance when conditions permit. If the aircraft is parked, low or slow, or guidance fails, Horus tries to pause the solo simulation. **SIM PAUSED** stops the simulation clock, production timers and driving. The camera still moves. **F9** returns you to the aircraft.

### Map placement and factory outputs

Choose a unit, group or factory, open the map with **M** and click a location. Cancel placement or rally selection before picking a unit. In solo Director, brackets identify live factory outputs on the expanded map. Hover to see the name and faction. Click repeatedly to cycle units projected onto the same pixel. The overlay leaves native faction detection and combat targeting unchanged.

## Troubleshooting

- **F9 does nothing.** Check the startup marker, hotkey conflicts and any warning. If flying, return to your own camera and enable flight controls first.
- **Weapon or ammo panel missing.** Check that weapon information is enabled in the game HUD settings. Return to cockpit view, close the map and check whether the aircraft has a selected station. The [cockpit guide](docs/director-preview.md#control-one-unit) explains re-entry and the release log.
- **Placement or production stops.** Check the simulation clock, host permissions, faction HQ, site status, exits, budget and limits. A full site pauses production until a slot opens.
- **Scroll shortcuts do nothing.** Move the pointer outside Horus and exit text editing. Use `Placement / InvertScrollDirection` to reverse direction.
- **An aircraft has no presets.** Try **Custom Hardpoints**. Some aircraft expose incomplete weapon data.
- **A mod unit is missing.** Choose **Refresh Catalog** and read any lookup-only warning before enabling incompatible content.
- **Naval supply fails.** Check the ship resupply indicator and faction. Storage or decoration alone cannot supply ammunition.

## Building from source

Use the .NET 8 SDK, local game assemblies and BepInEx 5. Set `$game` to the game directory in PowerShell and run these commands from the repository root. The project targets .NET Framework 4.7.2. The flag skips automatic deployment.

```powershell
dotnet build HorusMod.csproj -c Release "-p:NuclearOptionDir=$game" -p:SkipPluginCopy=true
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
./tests/VerifyGameBindings.ps1 -GameDir $game -Plugin ./bin/Release/net472/HorusMod.dll
```

The binding check reads direct references. Gameplay, reflection-based controls and network behavior need separate checks. See [validation and limits](docs/validation-1.5.0-beta.1.md).

## Credits and license

Horus builds on the original Zeus Mod concept. Copyright © 2026 ReapeRAlan. Released under the [MIT License](LICENSE).
