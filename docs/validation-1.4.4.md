# Horus Mod Starter 1.4.4 validation

The candidate is based on v1.4.3. The plugin displays **1.4.4**. Check **Horus Mod v1.4.4 (local.2)** at startup or look for DLL product version `1.4.4+local.2`. The plugin was built against Steam build 27525286 for Windows x64 with Unity 6000.3.28f1 and BepInEx 5.4.23.5. The player reported Nuclear Option 0.35.2. The runtime reports 0.35. The exact versions used by the original issue reporter remain unknown.

## Automated checks on local.2

| Scope | Result |
| --- | --- |
| Release build with warnings treated as errors | Clean. Game reference check resolved 168 types and 558 members. |
| .NET 8 logic tests | 206 checks passed. Includes invalid records, first creation, version checks, stale writes, budget recovery, group paths, input, stars and Focus. |
| Free Flight – Heartland, synthetic keyboard and Rewired samples | 72/72. Selection and duplication kept their shortcuts without lateral drift. Normal movement resumed. |
| HLT Radar Truck Focus by map and world | 6/6. The three initial camera pitches were −30°, 0° and 29°. The target stayed in sight above terrain. |
| Local world, local map and offline host world placement | 5/5 per path. Checked registered vehicle, aircraft, ship, building and a two-vehicle column at 45 m spacing. |
| Invalid files followed by repair in an isolated player | Budget fallback, blocked saves, unchanged bytes, recovery and one live building passed. |
| Factory restart | Saved one Boscali site at 4.8 seconds elapsed. Two Sandbox loads after restart retained one building. RTS produced one tracked LCV25 AA after 85.202 seconds. A separate automatic load on entering RTS produced one after 85.201 seconds. |

The placement samples were `LightTruck1_AA`, `COIN`, `LandingCraft1` and `pillbox`. The offline host had server authority with no listener and no remote peers. These tests called the placement paths in the player. They do not exercise physical pointer input or network replication.

The keyboard probe ran 36 cases per input path. It covered both Ctrl keys, release order, held keys, axis decay, simultaneous movement, Shift and simulated text focus. Two commands created exactly two additional registered trucks. The same sequence had previously passed only 52/72 cases on 1.4.3.1 retest.2.

On local.1, a synthetic null budget entry or a missing faction name caused a lookup exception. A future factory file could be reserialized as version 1, dropping unknown fields. On local.2, synthetic budget, preset and site files stayed byte-identical after blocked actions. The test repeated with no extra fields and with a version 2 site list alone. It then loaded a valid budget of 3456 and a custom preset income of 123, persisted a cap change from 27 to 29 and reloaded a factory with the same ID, anchor and queue. An external edit blocked deletion. A stale selection could not delete the building after reload.

## Physical checks on earlier builds

- **1.4.4 local.1**. The player placed and focused a Boscali HLT by map. Holding Ctrl before A, holding the chord for a second and duplicating with Ctrl+D produced no visible drift. A and W moved the camera normally. Search received W/S without moving the view. Ctrl+A and Delete removed both trucks. Focus recovered the camera after manual flight through a hill.
- **1.4.3.1 retest.2**. Focus worked on map and world placements. The player verified the context menu, duplication and Shift held through the selection click. After a restart, two Sandbox loads kept one paused factory and one building at the saved site. Its remaining timer completed in RTS and a nearby LCV25 AA appeared.
- **1.4.3.1 retest.1**. The HLT star toggled independently of its row. Search isolated W/S. A Boscali Ground Vehicle Factory produced one unit and paused in Sandbox. Move, Delete, Tusk inspection and Debug contrast were checked.
- **Earlier 1.4.3.1**. A ship moved after an order and the player inspected an Alkyon with SEAD and then Tusk. A Sandbox platoon reported four units. Only one was visually confirmed. The RTS group request was rejected under the default setting.

## Repeat on local.2

1. Back up the profile. Check the startup marker. Use a disposable mission and an empty test list. Keep real saves intact.
2. Open Horus with F9. Use the HLT favorite star, filter and search. Hold W/S in search and check that the view remains still. Clear search and click outside it.
3. Place HLTs by map and world. Focus each. Check Ctrl+A, Ctrl+D, both release orders, ordinary movement and Delete. Manual flight can still cross terrain. Focus protects the destination only.
4. Check the RTS and Debug panels for recovery warnings. Place a Boscali Ground Vehicle Factory and save. Restart on the same map, load twice in Sandbox, verify one paused entry and one building and resume in RTS. Verify one LCV25 AA after the remaining time.
5. Remove only the test site and save the intended list. Keep malformed file tests in a disposable profile.

The regression suite runs with `dotnet run --project tests/HorusLogicTests/HorusLogicTests.csproj -c Release`. The repository includes optional Focus, shortcut and anchor probes in `tests/Offline`. Use their build script with .NET 8 and local game references. They require an isolated RetestLocal copy with a separate HorusTests profile. Test plugins are excluded from the distribution.

## Limits

Physical input on local.2 is pending. Remote clients, replication, dedicated servers, other maps, back-to-back mission transitions, all control bindings, third-party models, all factory queues, all loadouts, combat and saved aircraft preset persistence were not validated. An upward initial Focus pitch was tested only by instrumentation. Factory sites share a file across maps. An attached unit is resolved by name and can be ambiguous. Live produced units are mission-scoped. Back up saves before switching maps or versions.
