# IRON CLASH technical design

Status: Phase 1 draft. Describes what is built and the plan for what is not.

## 1. Architecture

| Part | Technology | Status |
| --- | --- | --- |
| Shared game logic (`Core/`) | Plain C# 9, no engine references. Combat simulation, AI, rules, economy, social | Built, 81 tests |
| Unity client (`IronClash/`) | Unity 6.3 LTS, URP, Input System | Practice mode playable |
| Game server | .NET console app hosting the same simulation, LiteNetLib over UDP, Docker on Edgegap | Phase 5 |
| Backend | Unity Gaming Services: Authentication, Friends, Cloud Code (C#), Cloud Save, Economy, Remote Config | Interfaces and local stand-ins built; live in Phase 5 |
| Tools (`DotNet/`) | Balance simulator, economy simulator, test runner | Built |

The same `Core` source compiles into the client (as the Unity package `com.ironclash.core`), the server and the tools, so there is one copy of every rule.

## 2. Authority model

| Decided by the server | Predicted on the phone |
| --- | --- |
| Positions, damage, hazards, knockouts, match result, Final Blow rating | The player's own robot movement and weapon start-up, so controls feel instant |
| Robot loadout and condition (loaded from the backend, never from the phone) | Effects and sounds from predicted events |
| Coins, items, repairs, upgrades (Cloud Code only) | Nothing in the economy |

Phones send only input: joystick X and Y plus a button byte, 50 times a second.

## 3. Netcode plan (Phase 5)

1. The server runs `Simulation.Step` at 50 Hz with both players' latest inputs.
2. It sends snapshots at 20-25 Hz: tick, robot positions, velocities, headings, health, energy, timers, and events since the last snapshot.
3. The phone keeps its own sent inputs. On each snapshot it takes the server state for its own robot, replays its unacknowledged inputs with `Simulation.Step` (rollback and replay; `MatchState.Clone` exists for this, tested by `Cloned_state_replays_identically`), and blends any correction over about 100 ms.
4. The opponent is drawn about 100 ms in the past, interpolated between snapshots.
5. Hits are decided on the server's state. Lag compensation for melee reach is limited to 150 ms rewind.

The simulation uses floats, not fixed-point. That is acceptable because the server is the authority and phones only predict their own robot, then correct.

## 4. Match lifecycle and results

1. Matchmaker pairs tickets (or a bot) and allocates a server in the closest region.
2. Server loads both loadouts and conditions from Cloud Save.
3. Match runs; the server records inputs for replay and dispute checks.
4. Server signs the result (match id, winner, reason, damage, Final Blow rating) and posts it to Cloud Code.
5. Cloud Code applies condition loss, coins and XP as transactions keyed by match id, so a retry can never pay twice.

Reconnection: 15 s to rejoin while the robot stands still. Leaving counts as a loss with full damage. Repeat leavers get lower queue priority.

## 5. Threats and defences

| Threat | Defence |
| --- | --- |
| Modified app sends fake positions or damage | The server ignores everything except input; impossible input (stick outside the unit circle, button spam above tick rate) is clamped |
| Fake robot or upgrades | Loadouts come from Cloud Save, never from the phone |
| Replayed or duplicated results | Results are signed by the server and applied once per match id |
| Changing the phone clock to finish repairs | Repair timers use server time only |
| Purchase fraud | Receipts validated by Cloud Code with the Google Play Developer API; refunds reversed from the voided-purchases list |
| Modified clients in general | Play Integrity verdict checked at sign-in and before purchases |

## 6. Save data (per player, Cloud Save)

```
profile:    { playerId, tag, level, xp, requestPolicy, linkedProviders[] }
robots:     [ { instanceId, defId, level, condition, primaryWeaponId, secondaryWeaponId, paint{...}, locked, isStarter } ]
weapons:    [ { instanceId, defId, level, locked } ]
workshop:   { slots, jobs: [ { robotInstanceId, startUnix, durationSeconds, skippedSeconds, isStarter } ] }
wallet:     UGS Economy balances (coins, special cash, materials) + transaction log
stats:      { matches, wins, damageDealt, finalBlows{...}, friendlyRewardedToday, lastDailyClaimUnix }
```

## 7. Content data

Robots, weapons and arenas are defined in `Core/Runtime/Data/GameData.cs` and `Core/Runtime/Combat/Arena.cs` for the MVP. Before Phase 6 they move to JSON files that both the client and Cloud Code load, with a test that checks the two copies match. Remote Config can then override balance numbers without an app update.

## 8. Performance plan

- Robot models arrive with one material per paint zone. Before Phase 9 they move to one material and one 1024 px texture set per robot (paint zones in a mask texture), for draw calls within budget.
- Effects use the Particle System (not VFX Graph, which needs compute shaders) and share one live-particle budget of 300.
- The `-autoplay` mode on the Windows and Android builds plays AI matches unattended, logs results and frame rate, and takes screenshots. It is the base for soak tests on phones.
