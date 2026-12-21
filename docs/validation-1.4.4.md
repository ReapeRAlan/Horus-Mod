# Horus Mod Starter 1.4.4 validation

Starter v1.4.4 is based on v1.4.3. The packaged DLL is byte-identical to the local.3 retest build. The plugin displays **1.4.4**. Check **Horus Mod v1.4.4 (local.3)** at startup or look for DLL product version `1.4.4+local.3`. The plugin was built against Steam build 27525286 for Windows x64 with Unity 6000.3.28f1 and BepInEx 5.4.23.5. The player reported Nuclear Option 0.35.2. The runtime reports 0.35. The exact versions used by the original issue reporter remain unknown.

## Physical retest on local.3

The player restarted Free Flight – Heartland without exiting the game, resetting the economy or switching modes. The results below distinguish the player's observations from the production record and the subsequent calculation.

| Evidence | Result |
| --- | --- |
| Player, after Restart Mission | RTS remained selected. Primeva and Boscali each showed 10,000 credits. One Boscali Ground Vehicle Factory was ON with its building present. The timer fell from 77.4 to 65 seconds. |
| Player, first production cycle | The timer reached zero and returned to about 90 seconds. Live units produced this mission reached one. Boscali showed 1/30. Selecting the icon identified an LCV25 AA. |
| Player, budget display | Near the end of the cycle and just after production, the display appeared to show 10,213. It subsequently showed 10,226. |
| Production record | Horus reported a charge of 0.44 credits for the LCV25 AA and a remaining balance of 10,212.98. |
| Player, cleanup | The player removed only the test factory, saved an empty list and exited normally. |

**Why the charge was hard to see.** The transaction implies a pre-charge balance of approximately 10,213.42. Both that value and 10,212.98 round to 10,213 in the whole-credit display. In this session the faction received 5 credits every five seconds. The factory earned 100 per minute, about 8.33 per five seconds. Adding one of each to 10,212.98 gives about 10,226.31, displayed as 10,226. The two income clocks are independent. The exact timing of each deposit was not logged. The 20-credit test vehicle used below is a synthetic value.

## Automated regression on local.3

The physical local.2 retest found an in-process restart failure. RTS remained selected. The game entered SinglePlayer with zero registered factions. Horus marked the economy initialized without any balances, restored an enabled building and then read zero available funds. The timer stayed at 81.5 seconds remaining. The previous automatic restoration check entered RTS only after the game was ready.

Local.3 waits for a running mission, spawner, encyclopedia and named factions. It retries while the roster is empty and preserves existing balances during temporary interruptions. A new faction receives its own balance. Only a new mission, an intentional switch back from Sandbox or an explicit reset grants starting funds again. Factory startup runs once per match.

The following checks ran without launching the game.

- Release build with warnings treated as errors. The binding check resolved 168 types and 559 members against copied references.
- 222 logic checks with `dotnet run --project tests/HorusLogicTests/HorusLogicTests.csproj -c Release`.
- 83 simulation checks with `./tests/RtsSimulation/Run.ps1` and .NET 8. The script compiles the economy and relevant sections of the factory manager with a synthetic clock, registry, units and spawning functions. The tests use temporary files and require no game directory.
- Reproduced the original stall against local.2 in the offline fixture. On local.3, both empty and partial startup rosters recovered. A saved Boscali site resumed with 81.5 seconds left. Exactly one simulated LCV25 AA was tracked and charged 20. The test also checked a simulated shortage at 19/20, recovery at 20/20, two consecutive restarts, income after a purchase, repeated initialization, Sandbox pause, manual reset and malformed file protection.
- Compiled the optional `-probeAnchorEarly` player test. It requires an isolated save from `-probeAnchorSave`. It simulates the unload with RTS already active before starting Heartland. It was not run on local.3.

### Missions without headquarters

The 0.35 runtime can signal a running mission before registering any headquarters. Static inspection did not establish a supported playable stock mission designed to have zero HQs. The editor expects factions and the normal registration path uses HQ objects. These cases were simulated separately.

- No registered factions for 100 seconds. No funding, automatic site restore or production occurred. RTS explicitly reports the missing factions and can start when they register.
- Registered factions without HQs for more than 90 seconds. Budgets were available. A saved site kept its elapsed time, ownership and enabled flag. There was no premature visual spawn or production. A different faction gaining an HQ did not unblock the site. The correct HQ resumed production without a refund.
- An unrelated team at the saved index could neither take over the site nor pay for its production. The site stayed paused.

## Earlier automated checks on local.2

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

- **1.4.4 local.2**. The player verified a 20-credit purchase after two income ticks, 9990 remaining and 1/30 live. Factory save and load left one building. The restart failure is described above. A one-HLT custom group survived Save Group, Clear Group and Load Selected. Focus, Ctrl+D and Ctrl+A worked without visible drift. Holding Shift added a second HLT.

- **1.4.4 local.1**. The player placed and focused a Boscali HLT by map. Holding Ctrl before A, holding the chord for a second and duplicating with Ctrl+D produced no visible drift. A and W moved the camera normally. Search received W/S without moving the view. Ctrl+A and Delete removed both trucks. Focus recovered the camera after manual flight through a hill.
- **1.4.3.1 retest.2**. Focus worked on map and world placements. The player verified the context menu, duplication and Shift held through the selection click. After a restart, two Sandbox loads kept one paused factory and one building at the saved site. Its remaining timer completed in RTS and a nearby LCV25 AA appeared.
- **1.4.3.1 retest.1**. The HLT star toggled independently of its row. Search isolated W/S. A Boscali Ground Vehicle Factory produced one unit and paused in Sandbox. Move, Delete, Tusk inspection and Debug contrast were checked.
- **Earlier 1.4.3.1**. A ship moved after an order and the player inspected an Alkyon with SEAD and then Tusk. A Sandbox platoon reported four units. Only one was visually confirmed. The RTS group request was rejected under the default setting.

## How to repeat the restart test

1. Back up the profile and use a disposable Heartland mission. Check the startup marker with the game running.
2. Open F9 and select Boscali. In RTS Commander Mode, use an existing saved Ground Vehicle Factory or arm that preset and place one. Confirm a single entry with its building present. Save with time remaining.
3. Choose Restart Mission without quitting the process. Leave RTS selected. Do not reset, manually reload factories or switch modes. Check both balances, the building and the countdown.
4. At the end of the cycle, check the live count and identify the produced unit on the map. For a paid queue, compare the production cost and remaining balance with the displayed amount. Account for rounding and passive income.
5. Remove only the test site and save the intended list. Keep malformed file tests in a disposable profile.

The regression suite runs with `dotnet run --project tests/HorusLogicTests/HorusLogicTests.csproj -c Release`. The repository includes optional Focus, shortcut and anchor probes in `tests/Offline`. Use their build script with .NET 8 and local game references. They require an isolated RetestLocal copy with a separate HorusTests profile. Test plugins are excluded from the distribution.

## Limits and review findings

- **Network.** No remote client, replication, client permission enforcement over a live network or dedicated server was tested. The only host coverage was an offline host on local.2. The separate 2.0 RC line was outside this review.
- **Factories.** The physical restart covered one Horus-generated Boscali ground factory in Heartland. Attached sites resolve units by name. A late or ambiguous match can leave the site without an anchor. Optional airbase and carrier detection can miss units registered after the initial scan. A Sandbox-only mission exit without the usual scene unload remains unverified.
- **Mission scope.** Restart Mission in the same process was physically tested once on local.3. Repeated restarts, partial rosters and absent HQs were simulated. Other maps, map changes and every factory or faction variant remain unverified. Saved sites share one file across maps. Live produced units are mission-scoped.
- **Controls and vehicles.** An upward initial Focus pitch was covered by instrumentation only. Manual flight can still cross terrain. The tests did not cover all bindings, controllers, third-party models, aircraft loadouts, cargo, combat or saved aircraft preset persistence.
