# Horus Mod Starter v1.4.5 walkthrough

See the [validation matrix](docs/validation-1.4.5.md) for test coverage and known limits.

## Aircraft

1. In Free Flight – Heartland, open Horus with `F9`. Pick a faction and an aircraft from **AIR**.
2. Expand **Place → Aircraft loadout, skin & pilot**. Check the matching skin count and eligible preset count. **Faction random** and **Random standard** are selected initially.
3. Place several aircraft at altitude. Inspect the skin in the world. Select one and use **Manage → Copy current aircraft** to inspect the installed mounts.
4. To choose exactly, use **Specific** and **Standard preset** in **Place**. Pick a row in each list. Choose **Game default (0)** and **Default** for the old starting behavior.
5. Enable the separate group or RTS factory switch if that model should use the same choices there. Each new aircraft uses its own HQ. Repeat for other models.

## RTS Commander Mode

1. Start a mission as Single Player or Multiplayer Host.
2. Press `F9` to enable Horus Mode.
3. In the Horus window, switch from `Sandbox Mode` to `RTS Commander Mode`.
4. Open `RTS Factories & Production`.

Starter targets single player and the local host. The host test ran offline. Remote clients, replication and dedicated servers are unverified.

## Factory Creation

1. Select a preset: `Economy Outpost`, `Ground Vehicle Factory`, `Airbase Production`, `Naval Yard`, `Defense Battery`, or `Mixed Production`.
2. Use `Create Factory Here` to place a virtual factory at the current Horus placement point.
3. Use `Create Factory From Aimed Unit` to attach a factory to the unit under the crosshair without spawning an extra visual building.
4. Use `Save Factories` to persist placed factories.

Virtual factories spawn visible buildings. Defaults are:

- Economy Outpost: `Storage Tank`
- Ground Vehicle Factory: `Large Factory`
- Airbase Production: `Medium Aircraft Hangar`
- Naval Yard: `Large Factory`
- Defense Battery: `Radar Station`
- Mixed Production: `Large Factory`

Older names such as `Solar Array`, `Vehicle Factory`, `Hangar`, and `Warehouse` resolve through alias/fallback mapping.

## Income And Production

- Factory income ticks only in RTS Commander Mode and only on Single Player or Host.
- Disabled factories and factories with destroyed anchors do not generate income.
- Factory production advances only when RTS Mode is active, the factory is enabled, production is enabled, the queue has a valid compatible unit, the active produced-unit cap is not reached, and the faction can afford the unit if paid production is enabled.
- Queue entries loop by default.
- Budget is deducted only after a successful spawn.

Spawn paths are type-specific:

- Ground factories spawn ground units in front of the factory exit/door area and sample terrain height while ignoring unit colliders, so they do not appear on top of the visual building.
- Air factories spawn aircraft at safe altitude near the factory using terrain height as the base.
- Naval factories place ships at ocean level. Leave room on open water. Placement does not validate every shoreline.
- Defense factories spawn stationary-compatible defense units and buildings in validated ground positions near the factory. Defaults include `23mm AAA Emplacement`, `IRM-S1 Emplacement`, `AT-145 Emplacement`, `Guard Tower`, `Pillbox`, and `Radar Station`.
- Mixed factories choose the correct path per queued unit type.

## Rally Points

1. Select a factory.
2. Aim at the desired rally point.
3. Click `Set Rally Point From Aim`.
4. Produced units face the rally point. If movement orders are unavailable, the unit is only oriented toward the rally point.
5. Click `Clear Rally Point` to return to default orientation.

## Persistence Files

- `BepInEx/config/HorusMod/rts_factories.json`: factory presets and default production settings.
- `BepInEx/config/HorusMod/rts_factory_instances.json`: placed factories, queues, timers, rally points, anchor state, and visual building metadata.
- `BepInEx/config/HorusMod/rts_economy.json`: starting budgets, passive income, unit caps and cost overrides.

Use `Load Factories` to replace the current runtime list from disk. Repeated loads do not duplicate the list.

## Safety Defaults

- Both modes share the factory list. Sandbox pauses production. Entering RTS resets budgets.
- RTS group purchases are disabled by default.
- Choose open water for ships.
- Local authority checks guard placement and factory actions. Live client behavior remains unverified.
