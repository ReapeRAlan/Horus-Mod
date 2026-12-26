# Horus Mod Starter

> [!IMPORTANT]
> **Director development preview** based on v1.4.5. See the [controls, reinforcement modes and test guide](docs/director-preview.md). These changes are pending in-game validation and are absent from the [stable download](https://github.com/ReapeRAlan/Horus-Mod/releases/latest).

A Game Master/Free Camera utility mod for Nuclear Option (formerly known as Zeus Mod). Horus allows the host or local player to spawn aircraft, vehicles, ships, and buildings in real time.

> [!NOTE]
> **Horus Starter 1.4.5** for Nuclear Option 0.35 adds automatic faction skins and compatible aircraft presets to the v1.4.4 stable line. Use **Place → Aircraft loadout, skin & pilot** to override the new defaults.

Check `BepInEx/LogOutput.log` for **Horus Mod v1.4.5**. See [validation and coverage limits](docs/validation-1.4.5.md) for test commands and manual checks.

Build with the .NET 8 SDK and BepInEx 5 installed in the game directory. Set `$game` to that directory. Run `dotnet build HorusMod.csproj -c Release "-p:NuclearOptionDir=$game" -p:SkipPluginCopy=true` to build without installing. The project targets .NET Framework 4.7.2 for the Unity 6 game references.

Run `./tests/VerifyGameBindings.ps1 -GameDir $game -Plugin ./bin/Release/net472/HorusMod.dll` after a game update to check binary compatibility without starting the game. The 0.35 port uses native aircraft mounts. Horus presets store mount keys only and do not carry cargo inventories.

## Features
- Toggle Horus Mode (Free Camera + UI) with **F9**.
- Use **F10** for a clean camera view with editor actions suspended.
- Search and filter the native unit catalog by category, role, favorites, and recent use. Click the star to toggle a favorite. Click the row to arm the unit. While typing, Horus pauses its movement keys and shortcuts. Press Enter or Esc or click outside the field to resume.
- Spawn selected units at the mouse cursor with **Left Click**.
- Select units with **Left Click**, add with **Shift + Left Click**, or drag a selection box.
- Issue formation-aware move orders with a quick **Right Click**. Drag more than 10 pixels with the right button held to rotate the camera.
- Open a contextual unit menu with **Right Click on a unit** (or **Alt + Right Click** anywhere) for orders, loadouts, skins/liveries, skill, duplication, focus, and deletion.
- Customize aircraft for the next spawn or after selection with independent state, native standard presets, named Horus presets, session loadouts, and per-hardpoint weapon choices.
- Save aircraft-specific Horus loadout presets in `BepInEx/config/HorusMod/aircraft_loadouts.json` using stable definition keys.
- Browse aircraft, vehicles, ships, buildings, scenery, containers and experimental live ordnance. Refresh the catalog when another mod registers content late.
- Inspect logistics capabilities such as ammunition rearming, naval resupply, refueling, storage, and warhead storage without treating decorative props as functional supply objects.
- Move ground units, ships and AI aircraft in formations. Aircraft orders use the native autopilot and exclude player-controlled aircraft.
- Issue Attack Target, Attack-Move, multi-waypoint Patrol, and Guard/Escort orders to compatible AI. Target orders only use contacts already known to the unit's native faction HQ.
- Set per-unit **Weapons Free** or **Hold Fire** rules from the contextual menu. Hold Fire does not disable evasion or countermeasures and never affects player-controlled aircraft.
- Adjust conventional AI bomb release for moving targets and weapon release delay. Set `AI.ImproveAIBombingAccuracy=false` to disable this correction.
- **Middle Click** deletes Horus-spawned units by default. See [Safe Delete](#safe-delete) for exceptions.
- **Ghost preview** shows a semi-transparent preview before placement.
- **Object yaw rotation before spawning** (slider, presets, and `Alt + Scroll`).
- **Altitude control** (slider, presets, custom input, and `Ctrl + Scroll`).
- **Larger placement steps** by adding Shift to Ctrl or Alt while scrolling.
- **Grid snapping** (1 m / 5 m / 10 m / 25 m / 50 m / 100 m) for aligned layouts.
- **Rotation snapping** (1° / 5° / 15° / 45° / 90°).
- **Snap to ground** for ground units and experimental **align to surface**.
- Place units on the expanded map or directly in the world.
- Reset buttons for altitude and yaw.
- Resizable, persistent themed editor with Place, Manage, RTS, Settings, and optional Debug tabs.
- Use **Groups & Formations** for columns, lines, grids, circles and V formations with adjustable spacing and ghost previews.
- Choose a native faction convoy or build and save mixed groups with the **Custom Group Editor**.
- **Spawn Ground Units Stationary** requests a hold for ground vehicles and ships on placement.
- **RTS Commander** adds faction budgets, paid purchases, factory income, production queues and rally points.
- Horus saves the previous camera, aircraft control and cursor state on entry and attempts to restore them on exit.

## Installation of the stable version
1. Close Nuclear Option and back up the existing plugins and configuration outside the game folder.
2. Use [BepInEx 5](https://github.com/BepInEx/BepInEx) for Windows x64. Keep one Horus DLL. Move previous Horus or Zeus versions outside the entire plugin tree.
3. Extract the `BepInEx` folder from `Horus_Mod_Starter_v1.4.5.zip` into the game folder. Check `BepInEx/plugins/HorusMod/HorusMod.dll` against its adjacent `SHA256SUMS.txt`.

## Controls
| Control | Action |
| --- | --- |
| **F9 / F10** | Enter or leave Horus / toggle camera-only view. Both keys are configurable. |
| **Left Click** | Select a unit or place the armed unit or group. Drag to box-select. |
| **Shift + Left Click** | Toggle a unit in the selection, or keep placement armed. For world selection, hold Shift through mouse release. Two quick clicks on the same unit type can select all visible matches. |
| **Middle Click** | Delete the unit under the cursor or its selection, subject to [Safe Delete](#safe-delete). |
| **Right Click** | Click terrain to move. Click a selected or neutral unit for the command menu. With a selection, click a known enemy to attack or a friendly unit to guard. |
| **Alt + Right Click** | Open the terrain menu for Move, Attack-Move and Patrol. |
| **Right-drag** | Rotate after more than 10 pixels of movement. A stationary hold still counts as a click. |
| **F / H / Delete / Esc** | Focus, hold position, delete or cancel. |
| **Ctrl+A / Ctrl+D** | Select all tracked Horus spawns or duplicate the selection. Press either Ctrl key first. Release the letter before pressing it again to strafe. W and S remain available. |
| **Ctrl+Z / Ctrl+Y** | Undo or redo supported actions. |
| **Ctrl+1–9 / 1–9** | Assign or recall a control group. |
| **W/A/S/D, Q/E** | Move and descend or climb. Choose world or camera up in Settings. Hold either Shift key to boost. |
| **Scroll over world** | Adjust camera speed. Settings offers height-based or fixed speed. |
| **Ctrl + Scroll / Alt + Scroll** | Adjust altitude or yaw. Add Shift for larger steps. |
| **M** | Toggle the map. |

**Manage → Tactical Orders** opens the command menu and offers Hold, Clear Orders, Weapons Free and Hold Fire. For group orders, select units, choose Move, Attack-Move, Patrol, Attack Target or Guard/Escort, then click a destination or target. Right-click or Esc cancels. In patrol planning, left-click to add a waypoint, Backspace to undo and Enter to confirm.

### Placement Tools

Open **Place → Placement** to adjust the ghost preview, altitude, yaw, ground snapping, experimental surface alignment, grid spacing and rotation steps. The preview is local to the editor.

**For ships, choose open water.** Horus sets the spawn height from sea level and placement offsets. The manual preview includes spacing adjustments and tests the final center for land. Unknown depth triggers a warning. Verify hull clearance and draft yourself, including at naval factory exits.

### Aircraft Loadouts, Liveries, and Hardpoints

Press **F9**, arm an aircraft in **AIR** and choose a faction. Expand **Place → Aircraft loadout, skin & pilot**. The starting choices are **Faction random** and **Random standard**. Each new aircraft gets a separate draw. Repeats are possible.

**Skin** uses the model's built-in list. **Faction random** draws only from exact faction matches. **Faction first** uses the first match. **Specific** lets you pick any listed skin, including index 0. **Game default (0)** requests the original first skin. If no faction match exists, Horus reports the fallback and prefers an unassigned skin before the game default. The default can belong to a different faction.

**Loadout** offers the following choices.

- **Random standard** draws one complete enabled native preset with its fuel. Horus rechecks the model's advertised mounts, conflicts, mission and HQ limits. Automatic draws exclude nuclear weapons and loaded cargo. If no preset qualifies, Horus reports the fallback and tries a validated safe default, then empty weapon stations. It blocks spawning if a safe loadout cannot be built. A neutral aircraft without an HQ skips the preset draw.

- **Default** uses a fresh copy of the native default loadout.
- **Standard Preset** uses a preset exposed by `AircraftParameters.StandardLoadouts`.
- **Current Session** reads `GameManager.aircraftCustomization` when available. This selection lasts for the current session.
- **Horus Saved Preset** loads a named preset from `BepInEx/config/HorusMod/aircraft_loadouts.json`.
- **Copy Current Aircraft** starts from the selected aircraft's installed loadout.
- **Custom Hardpoints** lets you choose a compatible weapon for each native `HardpointSet`.

Selections are separate per model for the current mission. **Use skin and loadout in groups** and **Use skin and loadout in RTS factories** opt that model into your choices. Otherwise group members and factory aircraft use the two automatic modes. The actual unit HQ governs each spawn. Factory pilots retain their normal skill. These switches are independent of saved factories and named weapon presets.

Use **Manage → Selected Aircraft Loadout & Skin** to change an existing aircraft. Skin and loadout are separate actions. A failed automatic loadout leaves current equipment in place. Duplication and redo reuse the concrete skin and loadout instead of rolling again.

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
Open **Place → Groups & Formations** and turn on **Enable Group Spawning** in Sandbox. The unit count slider runs from 1 to 20. The spacing slider runs from 5 to 200 m. Native convoys use the faction's composition. Group orders on existing units are separate from purchasing a group.

To save a **Custom Group**, select a unit type and click **Add Selected Unit** for each member. Use **X** to remove a member. Enter a plain filename without a path, then click **Save Group**. Files are stored in `BepInEx/config/HorusMod/groups/`. Use `<` and `>` to browse and **Load Selected** to restore a group.

### Safe Delete
By default, Horus can delete only units it spawned in the current session. Terrain, roads and static map geometry remain protected. The **Safety** options `AllowDeletingNonHorusUnits` and `AllowDeletingOriginalMissionUnits` extend deletion to other gameplay units and built-in mission units respectively. Leave both off to protect mission content.

### RTS / Commander Mode

On the **RTS** tab, choose **Sandbox Mode** for free placement or **RTS Commander Mode** for paid placement. Sandbox pauses paid production and income. The host can start [free reinforcements](docs/director-preview.md#reinforcements-without-an-economy) separately at each site. Entering RTS resets faction budgets. Switching modes within one mission keeps the live factories, production timers and tracked units.

If you restart the mission while RTS is selected, leave the mode unchanged. Horus initializes budgets automatically as the game registers factions. A late faction gets its own balance. Ordinary updates and temporary service interruptions preserve existing purchases. **Reset Match Economy** deliberately resets balances.

With no registered factions, RTS displays **No registered factions** and leaves saved sites untouched during automatic startup. A registered faction can have a budget without a headquarters. Its factories remain paused until it has an active HQ. A saved site whose faction name does not match its index also stays paused to avoid charging another team.

- **Manual placement** normally takes one click after selecting a unit. With `RequireDeploymentConfirmation=true`, the first click arms the purchase and the next click deploys it. This is separate from **Arm Factory Placement**.
- **Group purchases** are disabled by default in RTS. Turn group spawning off to buy a single unit, or set `RTS / AllowGroupPurchasesInRtsMode=true` to allow groups. Horus checks the whole requested group and charges for successful spawns.
- **Prices and caps** come from `BepInEx/config/HorusMod/rts_economy.json`. A `jsonKey` override sets the price directly. Otherwise Horus uses `UnitDefinition.value` times `unitCostMultiplier`. Manual purchases check the faction budget and, when enabled, a positive faction unit cap.
- **Duplicate** creates fresh units without copying orders or damage. It skips live ordnance and bypasses the RTS purchase, budget and faction cap checks. Avoid it in budget-limited scenarios.

#### RTS Factories & Production

1. Select a playable faction with an active HQ. Open **RTS → Factories & reinforcements** and choose a preset. Automatic registration of airbases and carriers is off by default.
2. Select **Arm Factory Placement** and click in the world or on the map. **Create Factory Here** uses the current placement point. **Create Factory From Aimed Unit** attaches the factory to an existing unit.
3. Select the factory to inspect its status, timer, income and queue. Add compatible catalog entries with **Add Selected Unit To Production Queue**. Use **Pick rally point** and click the destination on the map or in the world.

**Economy Outpost** generates income. The production presets cover ground, air, naval, defense and mixed queues. **Ground Vehicle Factory** starts with an LCV25 AA (`LightTruck1_AA`) on a 90-second cycle. For ships, face the factory toward open water and leave room ahead and to either side.

In RTS Commander, each factory checks its own live production limit. When both the global and per-factory budget options are enabled, insufficient funds pause the timer and a successful spawn deducts the cost. The balance display rounds to whole credits. For small charges, check the production cost and remaining balance in the Horus log. Produced units count toward the faction total, but production does not enforce the faction purchase cap and can exceed it.

#### Saving and restoring factories

**Save Factories** records global position, heading, building, faction, queue, elapsed production time, rally point and settings. Edits can also trigger autosave. The installation shares one saved list across maps. Back it up before changing scenarios.

After a restart in Sandbox, the list starts empty. Restarting a mission while RTS stays active automatically restores the saved sites once the mission and roster are ready. Use **Load Factories** to inspect saved sites immediately. If the list has not been loaded yet, Horus reads it on the first switch to RTS or before creating the first Sandbox factory. Loading a saved list can replace live edits. A legacy file containing only a version number has no sites to restore.

Horus recreates its own buildings at saved sites when possible. Look for **Horus building present** and use **Focus factory building** to inspect the result. An attached factory needs its original unit to be found again. A fresh mission starts with zero live produced units. The save excludes spawned vehicles and budget balances.

#### Recovering configuration files

Back up `BepInEx/config/HorusMod/` before repairs. Check the on-screen warning and `BepInEx/LogOutput.log`.

- Invalid or unsupported factory data pauses factory edits, saving and production. Repair or restore `rts_factories.json` (presets) and `rts_factory_instances.json` (sites) as needed. On the **RTS** tab, use **Reload Factory Config**, then **Load Factories**. This build reads version 1 factory files.
- If `rts_economy.json` fails to load, Horus keeps the last usable settings or defaults in memory and suspends saving cap changes. Repair the file and choose **Debug → Reload RTS Economy Config**. If the tab is hidden, enable **Settings → Show Debug tab**. Reenter RTS to apply starting budgets and caps. This resets current balances.

### Multiplayer Permissions

Horus Starter is intended for single player or the local host. The mod checks local game authority for spawning and deletion. A non-host client can open the UI, but the mod blocks these actions. Horus Starter provides no remote Game Master interface.

The host checks used an offline session with no listening socket or remote peers. Client behavior, network replication and dedicated servers remain untested.

### Focus and manual flight

Use **Manage → Focus** or **F** to center the selection. Horus keeps the heading, checks the destination and terrain sightline, and tries steeper downward views if necessary. If all attempts are blocked, turn the camera and try again.

Manual movement in Horus can pass through terrain and water. Horus replaces the game's normal free-camera movement and its minimum height checks. To recover, level the view and press **E**, or focus a visible unit. An optional terrain guard is a possible future addition. This build has no such setting.

### Map placement

Choose the unit or group in **Place**, open the map with **M** and left-click the desired location. For a factory, arm it on the **RTS** tab first. Ground snapping is on by default. Press **M** again to close the map.

## Troubleshooting

- **F9 does nothing.** Check BepInEx 5, the startup marker and hotkey conflicts. The toggle key is configurable.
- **Placement fails.** Check game authority, the faction and the current mode. In RTS, check the budget, cap and group setting.
- **Scroll shortcuts do nothing.** Move the pointer outside the Horus window and exit text editing. Use `Placement / InvertScrollDirection` to reverse the direction.
- **An aircraft has no presets.** Try **Custom Hardpoints**. Some aircraft expose incomplete weapon data.
- **A mod unit is missing.** Choose **Refresh Catalog** and review any lookup-only warning before enabling incompatible content.
- **Naval supply fails.** Check the ship resupply indicator and the faction. Storage or decorative containers alone cannot supply ammunition.

## Compatibility

Compatibility checks cover the [documented cases](docs/validation-1.4.5.md) on Free Flight – Heartland. We have not tested NOMM/NOMNOM installation, other maps or every unit, loadout, control mapping or factory preset.

## Credits
Original Zeus Mod concept. Re-branded and updated for GitHub release.
