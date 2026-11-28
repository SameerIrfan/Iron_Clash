# IRON CLASH MVP system specs

Status: Phase 1 draft for owner sign-off (gate G1). Numbers are the tuned values in `Core/Runtime` as of 25 Nov 2026. Each section ends with how it is verified. Items marked **Decision** need the owner's call.

## 1. Match flow

| Rule | Value |
| --- | --- |
| Simulation rate | 50 ticks per second, server-authoritative |
| Countdown | 3 s |
| Fight timer | 180 s |
| Win by | Knockout (health reaches 0), or points when the timer ends, or the opponent leaves |
| Timeout points | 50% remaining health share + 35% share of damage dealt + 15% share of time spent pressing the opponent |
| Final Blow window | 3 s after a knockout; taps in the first 0.3 s are ignored |

The result is fixed at the knockout. The Final Blow only rates the finish (Missed, Good, Excellent, Perfect) and adds a bonus.
Verified by `SimulationTests` (countdown, timeout formula, draw, forfeit, Final Blow cannot change the winner, loser cannot trigger it).

## 2. Movement

Tank steering: the joystick sets a direction; the robot turns toward it and drives forward. Robots do not reverse.

- Turn rate = 2.2 + 0.12 x acceleration (radians per second).
- Speed scales with how closely the robot faces the joystick direction (35% minimum).
- Grip removes sideways slide: wheels 6, treads 9, hover 3.
- Boost: forward burst of 1.6 x top speed, costs 20 energy, 4 s cooldown.
- Knockback is a separate velocity that fades at 4 per second, so hits read as impacts.

## 3. Robots (MVP)

Each robot has a **base weapon** built into its chassis (as drawn in the owner's robot art) and **2 add-on slots**.
The roster follows the owner's expansion art pack.

| Robot | Archetype | Tier | Drive | Base weapon | Health | Speed (m/s) | Armour | Strength | Stability | Add-on capacity |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Bolt | Brawler | Common | Wheels | Shock Claws | 2,600 | 6.0 | 45 | 100 | 100 | Heavy |
| Dart | Striker | Common | Wheels | Spike Lance | 2,300 | 7.6 | 40 | 95 | 70 | Medium |
| Yard Dog | Trickster | Common | Wheels | Lifter Forks | 2,650 | 6.2 | 46 | 130 | 120 | Medium |
| Anvil | Juggernaut | Uncommon | Treads | Sledge Hammer | 2,850 | 4.4 | 50 | 150 | 180 | Heavy |
| IronCrusher | Vanguard | Uncommon | Wheels | Flip Wedge | 2,750 | 5.6 | 50 | 150 | 150 | Heavy |
| Riveter | Brawler | Rare | Treads | Piston Ram | 3,000 | 5.6 | 52 | 120 | 120 | Heavy |
| RoboRage | Ripper | Rare | Wheels | Buzz Saw | 2,700 | 6.4 | 48 | 110 | 110 | Medium |
| Bulwark | Juggernaut | Epic | Treads | Flip Wedge | 3,150 | 4.5 | 60 | 160 | 210 | Heavy |

Damage taken = raw damage x zone multiplier (section 4b), less any shield's share, then x 100 / (100 + armour).
Upgrades add 4% health, armour and strength per level (speed 1.5%, acceleration 2%, stability and energy 3%).
The base weapon is at the robot's own tier and levels with the robot.

## 4. Weapons

### Base weapons (Primary button; Common-tier numbers, +12% damage per tier)

| Weapon | Robot | Damage | Rhythm | Reach (m) | Arc | Effect |
| --- | --- | --- | --- | --- | --- | --- |
| Shock Claws | Bolt | 90 per hit | 0.15 s wind-up, 1.4 s cycle, 14 energy | 1.2 | 60° | Stun 0.5 s |
| Spike Lance | Dart | 84 per hit | 0.12 s wind-up, 1.2 s cycle | 1.4 | 30° | Ignores 35% of armour |
| Lifter Forks | Yard Dog | 76 per hit | 0.2 s wind-up, 1.5 s cycle | 1.2 | 45° | Lift: stun 0.5 s, knockback 8 |
| Sledge Hammer | Anvil | 100 per hit | 0.45 s wind-up, 1.8 s cycle | 1.6 | 70° | Knockback 7 |
| Flip Wedge | IronCrusher, Bulwark | 50 per hit | 0.1 s wind-up, 1.6 s cycle | 0.6 | 90° | Flip: stun 0.3 s, knockback 9 |
| Piston Ram | Riveter | 98 per hit | 0.2 s wind-up, 1.6 s cycle | 1.1 | 40° | Knockback 8 |
| Buzz Saw | RoboRage | 72 per second | Continuous, no energy | 0.9 | 60° | Slows 20% |

### Add-on weapons (Secondary button)

An add-on weapon is a smaller, auxiliary version: **42% of the weapon's damage and effect strength**, and it costs
top speed by weight (Light 2%, Medium 4%, Heavy 6%). With two add-on weapons fitted, Secondary fires both.

| Weapon | Class | Full damage | Rhythm | Reach (m) | Arc | Effect (full) |
| --- | --- | --- | --- | --- | --- | --- |
| Sledge Hammer | Heavy | 100 per hit | 0.45 s wind-up, 1.8 s cycle | 1.6 | 70° | Knockback 7 |
| Flamethrower | Medium | 58 per second | 18 energy/s (regen 15/s) | 1.7 | 40° | Burn 10/s for 2 s; ignores 20% of armour |
| Chainsaw | Medium | 72 per second | No energy | 1.3 | 50° | Slows 30% |
| Electric Shocker | Light | 78 per hit | 0.15 s wind-up, 2.0 s cycle, 25 energy | 1.4 | 60° | Stun 1.0 s |
| Spinning Blade | Medium | 67 per second | No energy | 0.6 | 360° | Repeated small knockback |

**Stuns:** after a stun ends the robot is immune to stuns for 1 s, so no weapon can stun-lock.

## 4b. Hit zones, shields and add-ons

**Hit zones.** Every hit is judged from the target's heading: **front** within 50° of its nose, **rear** within 40° of
straight behind, **sides** in between (ramming counts too). Damage taken by zone:

| Zone | Standard robots | Wedge robots (IronCrusher, Bulwark) |
| --- | --- | --- |
| Front | x1.0 | x0.9 |
| Sides | x1.2 | x1.2 |
| Rear | x1.5 | x1.5 |

Burn and arena hazards have no direction and ignore shields.

**Shields** (add-ons). A shield soaks its share of every hit on the zones it covers, until the damage it has soaked
reaches its health; then it breaks and falls off for the rest of the match.

| Shield | Class | Covers | Soaks | Breaks after | Speed |
| --- | --- | --- | --- | --- | --- |
| Front Shield | Medium | Front | 65% | 1,300 | -4% |
| Wrap Armour | Medium | Both sides and rear | 85% | 2,200 | -1% |

So a robot with a Front Shield hit from behind takes x1.5 damage with nothing soaked, while the same hit on its
shielded front does x1.0 with 65% soaked: about four times less.

**Add-on rules** (`GameData.ValidateAddOns`, checked by the server): at most 2; each within the robot's add-on capacity
(Light < Medium < Heavy); no add-on twice. Any mix is allowed: two weapons, two shields, or one of each.

**AI:** Normal and Hard bots sometimes go round to the target's side or rear (more often when it has a Front Shield).

Balance targets and results (`Docs/balance/balance-report.md`, 7,120 AI fights, Normal and Hard AI in an even rotation):
- Every add-on wins 47-55% against the others on the same robot (target 40-60%; no must-have).
- Average fight lasts 67 s (target 60-120 s); every fight ends by knockout.
- Roster win rates rise with tier: Common 31-47%, Uncommon 39-45%, Rare 54-64%, Epic 77%.
- Damage lands 70% on fronts, 26% on sides and 4% on rears in AI play; human players should flank more.

**Known limits:** AI fights are close to damage races, so small number changes swing single matchups. Bolt (the
starter) is the weakest Common robot at 31%. Human playtests in Phase 2 decide final numbers.

## 5. Arenas and hazards

| Arena | Hazards | Cycle (idle / warning / active) | Damage |
| --- | --- | --- | --- |
| Scrap Yard | Edge spikes all round (1.2 m band) | 4 s / 1 s / 1.5 s | 120 per second, pushes toward the centre |
| | Two floor-blade strips | 5 s / 1 s / 2 s, offset | 160 per second |
| Furnace Pit | Edge spikes | 4 s / 1 s / 1.5 s | 120 per second |
| | Four flame vents firing in turn | 5 s / 1 s / 2 s | 140 per second plus burn |

Hazard state depends only on fight time, so phone and server always agree. Every hazard warns for at least 1 s (`Hazards_always_warn_for_at_least_one_second`).

**Look (from the owner's arena pictures).** Each arena is assembled in game from the arena kit around this exact hazard layout, so the art always matches the rules:

| Arena | Based on | Perimeter and props | Light |
| --- | --- | --- | --- |
| Scrap Yard | Freight Night | Chain-link barriers with a red top rail and blue LED strip, stacked shipping containers, floodlight towers | Cool night light with blue fill |
| Furnace Pit | Foundry | Yellow-and-black hazard walls with red post lights, two glowing furnaces, floodlight towers | Warm light with orange furnace glow |

Both share a worn steel floor (5 m tiles), the logo painted at the centre and stands with the crowd from the pictures.
Hazards read the same everywhere: the striped floor flashes yellow during the 1 s warning and glows red while active.
Edge spikes rise from a ring of spike blocks, floor blades are saws that rise out of three pits per strip and spin, and
flame vents are grates that glow and pour fire. Championship Cage (the third picture) is a possible later arena.

## 6. Persistent damage and repair

| Condition | State | Effect |
| --- | --- | --- |
| 75% and above | Operational | |
| 50-74% | Damaged | |
| 25-49% | Heavily Damaged | |
| Below 25% | Critical | Cannot enter competitive matches |

A robot starts each competitive match at its current condition. Repair time follows the GDD bands (minor 1-3 min, moderate 5-10, severe 15-30, critical 30-60), timed by the server's clock. Cost = health missing x tier rate (Common 0.07 coins per health point, up to Mythic 0.40). Speed-ups: Special Cash (1 per 5 minutes left), or a rewarded ad (removes 15 minutes or a third of the time). One paid workshop slot at the start; the starter robot has its own free bay.

**Decision 1: how much fight damage persists.** In balanced fights the winner keeps only about 22% health and the loser is knocked out. If all of it persists (GDD as written), nearly every match sends a robot to the workshop as Critical. The economy model (`Docs/economy/IronClash-Economy-Model.xlsx`) shows:

| Design | Waiting per day | Matches on the free starter (of 15) | Income spent on repairs |
| --- | --- | --- | --- |
| 100% persists, starter free in 2 min (GDD) | 8 min | 11 | 48% |
| 100% persists, starter free in up to 10 min | 32 min | 11 | 50% |
| **50% persists, starter free in up to 10 min (recommended)** | **0 min** | **7** | **47%** |

Recommended: 50% of fight damage stays on the robot, and the starter's free repair takes up to 10 minutes. Robots still wear down over a session and need the workshop, but players are never stuck, and their collection matters.

## 7. Upgrades

| Tier | Max level | Level 1 cost (coins) | Cost to max (coins) | Time to max for an engaged player |
| --- | --- | --- | --- | --- |
| Common | 5 | 400 | about 3,300 | about 5 days |
| Uncommon | 8 | 700 | about 13,900 | about 3 weeks |
| Rare | 12 | 1,200 | about 65,000 | about 3 months |
| Epic | 16 | 2,000 | about 276,000 | long-term goal |

Each level costs 25% more than the last. Upper half of each track also needs Gear Components; all levels need Metal Scraps.

## 8. Rewards and economy

| Source | Coins |
| --- | --- |
| Quick Match win / loss | 120 / 40 |
| Final Blow bonus | Good 10, Excellent 25, Perfect 50 |
| Bot backfill match | 60% of the above |
| Friendly Match | 20, first 5 per day only |
| Practice | 0 |
| Daily login, average | 100 |
| Daily free spin, average | 80 |

An engaged player (3 sessions of 5 matches) earns about 1,560 coins a day, spends about half on repairs and saves about 740 for upgrades. Every transaction has a unique id, and applying the same id twice does nothing (`Same_transaction_never_pays_twice`).

## 9. Fusion (MVP)

Deterministic: two identical items plus materials give one item of the next tier. The confirm screen lists exactly what is consumed and produced. Equipped or locked items cannot be consumed. Chance-based fusion is post-launch and switchable by region.

## 10. Matchmaking

- Power rating from robot stats, condition, armour and weapon damage per second (a damaged robot rates lower).
- Skill rating: Elo (K = 32) for now; Glicko-2 before Ranked mode.
- Allowed gaps widen with waiting: skill 100 + 25 per second, power 10% + 2% per second.
- Same region first; any region after 12 s.
- Bot backfill after 20 s, built to the player's power. Labelled as a bot match: 60% rewards, no rank change.

## 11. Social

| Rule | Value |
| --- | --- |
| Player tag | Name#1234; name 3-16 letters, digits or underscores; not case-sensitive |
| Friend limit | 200; up to 50 pending outgoing requests |
| Request privacy | Everyone / Friends of friends (Facebook and Play Games links also count) / Nobody |
| Blocking | Ends friendship and pending requests both ways; blocked players see only "not allowed" |
| Account links | Google Play Games and Facebook; the last remaining sign-in cannot be unlinked |
| Link conflict | Player chooses which account's progress to keep; the other account keeps its other sign-ins |
| Room code | 6 characters with no I, O, 0 or 1; invites expire after 60 s |
| Friendly Match | No rank change, no persistent damage, 20 coins for the first 5 a day |

Verified by `SocialTests` (tags, room codes, friend graph, account linking, the Facebook import flow).

## 12. Decisions for the owner

1. ~~Persistent damage~~: decided on 26 Nov 2026: 50% of fight damage persists (`Persistence.Share` in Core). The starter's free repair stays capped at the GDD's 2 minutes (`Repair.StarterMaxSeconds`), also the owner's choice on 26 Nov 2026 over the 10-minute cap the economy model suggested.
2. ~~Art direction~~: decided on 25 Nov 2026: Industrial Street (realistic industrial machinery with street-art branding). See `Docs/ArtBible.md`.
3. **Condition in battle:** a robot starts at its current condition (GDD intent). The alternative is full health in battle, with condition only limiting availability.
4. ~~Loadouts~~: decided on 25 Nov 2026: each robot has a base weapon and up to 2 add-ons (weapon or shield); damage depends on where the robot is hit (section 4b).
5. **Base weapons per robot:** section 4 maps each robot's drawn weapon to a base weapon (for example Bolt's glowing claws are Shock Claws, IronCrusher's ramp is a Flip Wedge). Confirm or change.
