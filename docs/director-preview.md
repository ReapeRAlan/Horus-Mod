# Horus Mod Director · Field guide

**v1.5.0-beta.1** for Nuclear Option 0.35.4 on Windows x64. See [installation and rollback](../README.md#install-or-roll-back), [release notes](release-notes-1.5.0-beta.1.md) and [validation limits](validation-1.5.0-beta.1.md).

> [!WARNING]
> This build still needs physical testing. Start as a spectator in a disposable solo mission. Back up settings and saved sites before experimenting. Direct control and cockpit protection are experimental. Remote clients and dedicated servers remain untested.

## Place a unit and follow it

1. Press **F9**. Choose a faction in **Units** and search for a vehicle. The star saves a favorite. The clock shows recent entries. **More** opens filters. When typing, press **Enter** or click outside the search box before using movement shortcuts.
2. Click the row to arm placement. Open the info button for **Details**. The bottom bar offers altitude, heading, formation and loadout shortcuts as appropriate. Use **Ctrl + wheel** for altitude or **Alt + wheel** for yaw. Hold **Shift** for larger steps.
3. Click in the world or press **M** and click the map. Hold **Shift** through the click to keep placing compatible units. For ships, choose open water and check hull clearance. The preview checks the center and nearby vessels. Unknown depth, shallow water at the bow or stern and draft still need attention.
4. Cancel an active tool before selecting. Click a unit, hold **Shift** to add another or drag a selection box. Press **F** to follow. Right-drag to orbit and use the wheel for distance. Multiple units share a frame. A blocked view can rise or release the lock. Press **F** again or move to resume free flight.
5. In the editor, **F10** hides the interface and suspends editing. It keeps camera movement and tracking available. **M** suspends tracking while the map is open. **F9** closes Director. The keys behave differently during direct control, as explained below.

### Camera and panel

Use **WASD** to move, **Q/E** to descend or climb, either **Shift** to boost, and right-drag to look around. Scroll over the world to change speed or over the panel to scroll its contents. Free movement can pass through hills or water. Climb with **E** or follow a visible unit to recover.

Adaptive speed ranges from 24 m/s at 10 m above the surface to 800 m/s at 1,000 m by default. The wheel changes the multiplier from 0.125× to 4×. Shift requests another 4×, up to 6,400 m/s. **Settings → Free camera** offers fixed speed, world or camera vertical movement and adjustable acceleration.

Use the gear for **Settings**. Choose **Compact**, **Standard** or **Wide**, toggle the bottom action bar, or use **Fit sidebar**. **Previous layout** recalls the saved layout. **Ctrl+F10** in the editor resets the window and scale. The compass and flight status appear when space permits.

## Give orders

Select units and open **Orders**. A quick right-click on terrain issues Move. A right-drag rotates the camera. **Alt + right-click** opens the terrain menu. Choose **Attack-Move**, **Attack Target**, **Guard/Escort** or **Patrol** for eligible units. Attack orders use contacts known to the unit's HQ. For patrols, left-click two or more points, use **Backspace** to undo a point and **Enter** to confirm. **Esc** cancels the draft.

Use **H** to hold, **Ctrl+1–9** to save a selection and **1–9** to recall it. **Ctrl+A** selects tracked Horus spawns. **Ctrl+D** duplicates eligible units. **Delete** and middle-click respect [deletion settings](../README.md#safe-delete). Duplication bypasses RTS purchase checks.

## Control one unit

In a running solo mission, close the map and select one active, locally simulated AI unit. Clear its tactical orders. Choose the direct action in **Orders** or the unit context menu. Check the reason shown if it is disabled.

| Action | Controls and limits |
| --- | --- |
| **Drive vehicle** | Hold **W** to drive and **A/D** to steer. **S** or **Space** brakes. Ground vehicles use native steering and obstacle handling. Release hold and move an anchored vehicle first. Locked, slung and immobile vehicles are ineligible. |
| **Take helm** | **W/S** apply forward or reverse thrust. **A/D** control the rudder. **Space** brakes. The ship needs active propulsion. |
| **Enter cockpit** | Use the game's normal flight and weapon bindings. Start as a spectator with no aircraft, pending spawn or dismounted pilot. If assigned to a faction, select its aircraft. The aircraft needs a working cockpit and AI crew. |
| **Guide via AI** | This separate option sends guidance to the AI. Use **A/D** for heading, **Q/E** for aircraft height, **W** to go and **S** to stop on the surface. |

**Surface controls.** Weapons stay automatic. **C** changes view. The cab view depends on the model. Use the wheel for external camera distance. Opening the map ends surface control and AI guidance.

**Aircraft controls.** Horus borrows pilot input without transferring aircraft ownership. Opening and closing **M**, pausing and resuming, or changing views on the same aircraft should keep the seat. In cockpit view, check the selected weapon and ammunition panel. The beta binds the current station on each entry and restores the flight HUD on return from an external view or map. Check that weapon information is enabled in the game's HUD settings. Unarmed aircraft may have no station to show.

**Return to AI.** With the map closed and play resumed, use **Esc** or **F9**. **F10** also returns control and leaves the Director panel visible. Press **F9** again from the editor to leave Director. Losing application focus, losing the unit or a real player taking over can end control. Look for the control release reason in `BepInEx/LogOutput.log` if this happens unexpectedly.

## Leaving the cockpit in solo play

When flying **your own aircraft**, use its camera and enable flight controls before pressing **F9**. Horus can refuse entry if it cannot identify your aircraft. In a borrowed cockpit, **F9** hands that aircraft back to the AI and returns to Director.

- **SIM PAUSED** means the solo simulation clock has stopped. Horus attempts this for parked, low, slow or steeply banked aircraft and when guidance becomes unavailable or critical. You can still move the free camera and use the editor. Factory timers, income and driving wait for simulation time. **F9** returns to your aircraft and restores the previous running speed when Horus owns the pause. Close a native pause menu separately.
- **AP / CRUISE** requests course guidance and at least 800 m clearance. **AP / HOVER** requests a hover at the original position with at least 120 m clearance. These indicators describe requests. Watch for actual altitude or speed loss and press **F9** to resume flying if needed.
- For a level fixed-wing aircraft the guidance check requires at least 150 m above ground and 65 m/s. Rotorcraft require 25 m. Descent adds six seconds of projected altitude loss to the entry margin. Weight, damage, terrain and available power can still lead to a crash.

The pause affects the whole solo mission. To keep production moving without piloting, start as a spectator. In multiplayer use spectator mode with flight controls disabled. Only the host can place or command units.

## Reinforcements without an economy

1. In solo play or as host, choose **Sandbox Mode** and a faction with an active HQ. Open **Factories → Build**, select **Ground Vehicle Factory** and choose **Place factory on world or map**. Click clear ground. **Economy Outpost** provides RTS income only.
2. Open **Sites**. Check the queue, building and site status. Use **Pick rally point** and click in the world or on the map. A stationary right-click or **Esc** cancels.
3. Choose the interval, maximum active count and production mode. Select **Start free reinforcements** on each site that should produce.

| Mode | Delivery behavior |
| --- | --- |
| One batch | Deliver the requested number of units. |
| Repeat | Deliver a set number of batches, one unit per interval. |
| Continuous | Keep delivering while there is space and the order is running. |
| Replenish | Wait at the active target and fill vacancies after losses. |

The lower positive limit between the order and the site applies. A full site freezes the timer. Blocked exits keep a delivery pending and retry after two simulation seconds. For example, set one batch of three with a 30-second interval and two active slots. After two deliveries, remove one unit to let the third cycle run.

### Find the factory's units

With Director visible in **solo** play, cancel placement and rally tools, then open **M**. Brackets mark live outputs tracked by the factory. Hover for the name and faction. A click selects a contact. Repeat the click to cycle contacts that share a screen pixel. Zoom in to separate them. Close the map and press **F** to follow the selected unit.

These extra markers can include other factions in the solo editor. They leave the combat HUD and native detection unchanged. A saved site starts a new mission without its old produced units. If no new marker appears, check the live count, active cap, simulation clock, faction HQ, building and exit clearance.

### Switch modes and save

Production continues with the panel hidden or Director closed while simulation time advances. Entering **RTS Commander Mode** resets faction budgets and pauses free orders. Returning to Sandbox requires an explicit resume. Cancel a pending free order before changing its queue. Free orders last only for the session.

Use **Factories → Files → Save Factories** to record sites and queues. Edits can autosave. The installation shares one saved list across maps. Loading sites can replace live edits and starts free production off. Read [factory persistence](../README.md#saving-and-restoring-factories) before changing scenarios.

## Suggested first retest

Use a disposable solo mission. Try one ground delivery and one aircraft delivery, select each on the map and follow it. Drive or steer an eligible unit and return control. Enter a C-75 with a known loadout, cycle weapons, change view, open and close the map, then leave and re-enter the same aircraft. Check weapon selection, ammunition and the HUD after each step. Separately test **F9** from your own parked aircraft and from stable flight with room to recover.

Record the exact game and mod versions, map, model, loadout, inputs and release reason. Share only a relevant log excerpt with personal information removed. See [validation and limits](validation-1.5.0-beta.1.md) for test scope.
