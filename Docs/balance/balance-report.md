# Balance report

Generated 2026-12-24 16:24 UTC by `DotNet/BalanceSim` from 30,400 AI matches (Normal and Hard mixed) (25 per side, per arena, per pairing; 37 s).

Rules: each robot fights with its own base weapon; up to 2 add-ons (weapons or shields); damage depends on the zone hit (front, sides, rear) and a shield soaks part of the hits on its zone until it breaks.

Targets (workflow Phase 1 and gate G3): average fight 60–120 s; most fights end by knockout; robots of the same tier within 40–60% of each other; every add-on within 40–60% against the others on the same robot (no must-have).

## Summary

- Average fight length (base loadouts): **73 s**
- Fights ending by knockout: **100%**
- Winner's remaining health: **25%** on average (input to the economy model)
- Damage by zone (all matches): front **72 %**, sides **18 %**, rear **9 %**
- In matches with a shield fitted, shields soaked **24 %** of all hit damage
- Combos a minute, both robots together: **22.8** with two add-on weapons; counters **4.6** with a shield fitted; none with base weapons only

## Roster (base weapons, no add-ons)

| Robot | Tier | Base weapon | Win rate vs the roster |
| --- | --- | --- | --- |
| Riveter | Rare | Piston Ram | 53 % |
| Bulwark | Epic | Flip Wedge | 52 % |
| Bolt | Common | Shock Claws | 51 % |
| RoboRage | Rare | Buzz Saw | 51 % |
| Dart | Common | Spike Lance | 51 % |
| IronCrusher | Uncommon | Flip Wedge | 51 % |
| Yard Dog | Common | Lifter Forks | 47 % |
| Anvil | Uncommon | Sledge Hammer | 45 % |

Row's win rate against column:

| | Bolt | Riveter | Anvil | Bulwark | Dart | RoboRage | IronCrusher | Yard Dog |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| **Bolt** | – | 51 % | 70 % | 47 % | 58 % | 47 % | 39 % | 46 % |
| **Riveter** | 49 % | – | 66 % | 49 % | 58 % | 48 % | 49 % | 53 % |
| **Anvil** | 30 % | 34 % | – | 68 % | 32 % | 29 % | 56 % | 66 % |
| **Bulwark** | 54 % | 51 % | 33 % | – | 43 % | 59 % | 62 % | 64 % |
| **Dart** | 41 % | 41 % | 68 % | 57 % | – | 58 % | 40 % | 48 % |
| **RoboRage** | 54 % | 52 % | 71 % | 41 % | 42 % | – | 62 % | 34 % |
| **IronCrusher** | 61 % | 51 % | 45 % | 38 % | 60 % | 38 % | – | 63 % |
| **Yard Dog** | 55 % | 47 % | 34 % | 36 % | 52 % | 67 % | 37 % | – |

## Add-ons (same robot both sides, one add-on each)

| Add-on | Kind | Win rate vs the other add-ons | Matches | Within 40–60%? |
| --- | --- | --- | --- | --- |
| Chainsaw | Weapon | 60 % | 6600 | yes |
| Spinning Blade | Weapon | 58 % | 7400 | yes |
| Flamethrower | Weapon | 56 % | 8000 | yes |
| Electric Shocker | Weapon | 49 % | 7000 | yes |
| Front Shield | Shield | 45 % | 8000 | yes |
| Sledge Hammer | Weapon | 44 % | 4600 | yes |
| Wrap Armour | Shield | 37 % | 8000 | **no** |

Row's win rate against column:

| | Sledge Hammer | Flamethrower | Chainsaw | Electric Shocker | Spinning Blade | Front Shield | Wrap Armour |
| --- | --- | --- | --- | --- | --- | --- | --- |
| **Sledge Hammer** | – | 32 % | 29 % | 55 % | 34 % | 61 % | 55 % |
| **Flamethrower** | 68 % | – | 49 % | 53 % | 52 % | 53 % | 66 % |
| **Chainsaw** | 71 % | 51 % | – | 65 % | 51 % | 60 % | 65 % |
| **Electric Shocker** | 45 % | 47 % | 35 % | – | 33 % | 66 % | 61 % |
| **Spinning Blade** | 67 % | 48 % | 49 % | 68 % | – | 59 % | 64 % |
| **Front Shield** | 39 % | 47 % | 40 % | 34 % | 41 % | – | 61 % |
| **Wrap Armour** | 45 % | 34 % | 35 % | 39 % | 36 % | 39 % | – |
