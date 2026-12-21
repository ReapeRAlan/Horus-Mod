Horus Mod Starter v1.4.5 addresses [issue #2](https://github.com/ReapeRAlan/Horus-Mod/issues/2) on the stable 1.4.4 line for Nuclear Option 0.35.

## Aircraft customization

- **Faction random** picks a built-in skin for the aircraft's actual faction. **Faction first**, **Specific** and **Game default (0)** give you direct control.
- **Random standard** draws a complete compatible preset, including its fuel, for each aircraft. Automatic choices exclude nuclear weapons and loaded cargo. Repeats are possible.
- Open **F9 → Place → AIR → Aircraft loadout, skin & pilot**. Use **Standard preset** to pick a named loadout. Separate switches let groups and RTS factories use your per-model skin and loadout choices.
- Horus reports unavailable choices. With no matching skin it tries an unassigned skin, then the game default, which may have another faction's markings. With no eligible preset it tries a safe default, then empty stations, and blocks spawning if validation fails.
- Copies and redo retain concrete choices, including skin 0. Ground vehicles and ships keep their existing equipment.

## Validation and limits

The Release build passed 222 logic checks, 55 aircraft checks and 83 simulated RTS checks. In an isolated Free Flight – Heartland player, 24 aircraft checks passed across Primeva and Boscali. The T/A-30 Compass exercised the no-preset fallback. World, map and offline host placement passed five cases each.

The player reported game version 0.35.2, Steam build 27525286. The runtime reports 0.35. Tests inspected live aircraft data and called editor preparation directly in a hidden player. Physical clicks, rendered skins, a full RTS aircraft production cycle, remote clients, replication, dedicated servers, other maps and all model or weapon variants remain unverified. See `docs/validation-1.4.5.md` in the ZIP for the test matrix and retest procedure.

## Install or roll back

Close the game and back up plugins and configuration outside the installation. Use BepInEx 5 x64. Keep one Horus installation and move old Horus or Zeus DLLs outside the plugin tree. Extract the `BepInEx` folder from `Horus_Mod_Starter_v1.4.5.zip`. Check `HorusMod.dll` against its adjacent `SHA256SUMS.txt`. To revert, close the game and restore the previous Horus folder and checksum. The loader and game files are excluded.
