## Horus Mod Director · Beta 1

Take a seat in an AI aircraft, steer a ship or direct a mission from the free camera. This opt-in beta targets **Nuclear Option 0.35.4 on Windows x64 with BepInEx 5**. Start with a disposable solo mission.

[Download the mod ZIP](https://github.com/ReapeRAlan/Horus-Mod/releases/download/v1.5.0-beta.1/Horus_Mod_Director_v1.5.0-beta.1.zip) · [Watch the animated trailer](https://github.com/ReapeRAlan/Horus-Mod/releases/download/v1.5.0-beta.1/Horus-Director-1.5-Trailer.mp4) · [Field guide](https://github.com/ReapeRAlan/Horus-Mod/blob/v1.5.0-beta.1/docs/director-preview.md)

### What changed

- **Open Director from your aircraft.** Press **F9** while parked, low or slow. Horus can pause the solo simulation and keep the camera moving. In stable flight it can request cruise or hover assistance. If guidance loses its safety margin, Horus tries to pause. Check the status badge and use **F9** to return.
- **Borrow an AI cockpit.** Start as a spectator, select one eligible aircraft and choose **Orders → Enter cockpit**. The weapon and ammunition display now rebinds each time you take the seat. Map, pause and camera changes on the same aircraft should keep your seat. The brief return hint stays clear of the top HUD.
- **Return control deliberately.** With the map closed and play resumed, use **Esc**, **F9** or **F10**. The panel reopens. Horus logs why control ended, including focus loss and pilot or camera changes.
- **Drive, steer and track.** Use **WASD** to drive or take the helm. Weapons stay automatic on the surface. Follow units with **F**, manage reinforcements from **Factories**, and find live factory deliveries on the expanded solo map.
- **Work from one sidebar.** Switch between Units, Orders and Factories, resize or collapse the panel, and use the bottom bar for placement options.

### Before flying

Close the game, back up plugins, configuration and saves, and move older Horus or Zeus plugins outside the plugin tree. Extract the ZIP's `BepInEx` folder into the game directory. Keep one copy of `HorusMod.dll`. The log identifies **Horus Mod Director v1.5.0-beta.1**. BepInEx displays **1.5.0**.

**SIM PAUSED** also stops production and income. Native flight assistance cannot guarantee collision avoidance. Direct control, the factory map overlay and cockpit protection are solo features. Losing application focus can return a unit to AI.

**Validation** — 1,292 automated checks passed across seven suites. The plugin compiled against local 0.35.4 assemblies, with all checked direct bindings resolved. In-game testing of this exact beta, the C-75 weapon display on repeated entry, remote clients, dedicated servers and full model coverage remain pending. The trailer is an animated feature preview. [Test scope and retest steps](https://github.com/ReapeRAlan/Horus-Mod/blob/v1.5.0-beta.1/docs/validation-1.5.0-beta.1.md)

Prefer the stable channel? [Horus Mod Starter v1.4.5](https://github.com/ReapeRAlan/Horus-Mod/releases/tag/v1.4.5) remains available.
